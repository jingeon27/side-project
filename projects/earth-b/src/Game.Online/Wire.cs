using System.IO.Compression;
using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Serialization;
using EarthB.Session;

namespace EarthB.Online;

public enum RoomAction { Rain, Forest, Village, Pause, Speed, Presence }
public enum Refusal { None, Invalid, NotHost, RateLimit, Storage }
public sealed record Request(int Id, RoomAction Action, int Value);
public sealed record Outcome(int PlayerId, int RequestId, RoomAction Action, int Value, Refusal Error);
public sealed record Peer(int Id, int Cell);
public sealed record ServerPacket(long Revision, int Self, int Host, bool Paused, int Speed, bool Saved,
    Peer[] Players, Outcome[] Actions, byte[] Snapshot);

// The prefix keeps incompatible clients out of the simulation. Each message is self-contained.
// Compressing the shared snapshot once also keeps a late join independent of any prior frames.
public static partial class Wire
{
    public const int RequestLimit = 512, PacketLimit = 262144;
    public const string Path = "/earth";
    // Version 2 requires the snowpack-aware live snapshot on both peers.
    private const byte Version = 2;
    private const int CellCount = Biosphere.Width * Biosphere.Height;
    private static readonly JsonSerializerOptions Format = new()
    {
        MaxDepth = 6,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true
    };

    public static byte[] Encode(Request request) => EncodeMessage(request, RequestLimit);
    public static byte[] Encode(ServerPacket packet) => EncodeMessage(packet, PacketLimit);

    private static byte[] EncodeMessage<T>(T message, int limit)
    {
        using var stream = new MemoryStream();
        stream.WriteByte(Version);
        JsonSerializer.Serialize(stream, message, Format);
        if (stream.Length > limit) throw new InvalidDataException("Message too large.");
        return stream.ToArray();
    }

    private static T Decode<T>(byte[] bytes, int limit) where T : class
    {
        if (bytes.Length < 2 || bytes.Length > limit || bytes[0] != Version)
            throw new InvalidDataException("Incompatible multiplayer message.");
        try
        {
            return JsonSerializer.Deserialize<T>(bytes.AsSpan(1), Format)
                ?? throw new InvalidDataException("Empty multiplayer message.");
        }
        catch (JsonException ex) { throw new InvalidDataException("Invalid multiplayer message.", ex); }
    }

    public static Request ReadRequest(byte[] data) => Decode<Request>(data, RequestLimit);

    public static ServerPacket ReadPacket(byte[] data)
    {
        var frame = Decode<ServerPacket>(data, PacketLimit);
        if (frame.Revision < 0 || frame.Self < 1 || frame.Host < 1 || frame.Speed is not (1 or 4 or 16) ||
            frame.Snapshot is not { Length: > 0 } || frame.Players is not { Length: >= 1 and <= 8 } ||
            frame.Players.Any(p => p == null || p.Id <= 0 || p.Cell < -1 || p.Cell >= CellCount) ||
            !frame.Players.Any(p => p.Id == frame.Self) || !frame.Players.Any(p => p.Id == frame.Host) ||
            frame.Players.Select(p => p.Id).Distinct().Count() != frame.Players.Length ||
            frame.Actions == null || frame.Actions.Any(a => a == null || !Enum.IsDefined(a.Action) ||
                !Enum.IsDefined(a.Error) || a.PlayerId <= 0 || a.RequestId <= 0 ||
                a.Error == Refusal.None && a.Action is RoomAction.Rain or RoomAction.Forest or RoomAction.Village &&
                (uint)a.Value >= CellCount))
            throw new InvalidDataException("Invalid Earth update.");
        return frame;
    }

    public static byte[] Snapshot(Biosphere world)
    {
        using var raw = new MemoryStream(140_000);
        using var writer = new BinaryWriter(raw);
        world.WriteLive(writer);
        writer.Flush();
        using var compressed = new MemoryStream();
        using (var stream = new BrotliStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
            stream.Write(raw.GetBuffer(), 0, checked((int)raw.Length));
        return compressed.ToArray();
    }

    public static Biosphere Restore(byte[] snapshot)
    {
        if (snapshot.Length > PacketLimit) throw new InvalidDataException("Oversized snapshot.");
        using var source = new MemoryStream(snapshot, writable: false);
        using var stream = new BrotliStream(source, CompressionMode.Decompress);
        using var buffer = new BufferedStream(stream, 16384);
        using var reader = new BinaryReader(buffer);
        // ReadLive consumes a fixed-size grid and at most one settlement date per cell.
        try
        {
            var world = Biosphere.ReadLive(reader);
            if (buffer.ReadByte() != -1) throw new InvalidDataException("Trailing snapshot data.");
            return world;
        }
        catch (Exception ex) when (ex is EndOfStreamException or InvalidOperationException or NotSupportedException)
        {
            throw new InvalidDataException("Invalid Earth snapshot.", ex);
        }
    }

    public static async Task<byte[]?> ReceiveAsync(WebSocket socket, int limit, CancellationToken cancellation)
    {
        if (limit is <= 0 or > PacketLimit) throw new ArgumentOutOfRangeException(nameof(limit));
        using var result = new MemoryStream();
        var buffer = new byte[Math.Min(512, limit)];
        for (var part = 0; part < 128; part++)
        {
            var read = await socket.ReceiveAsync(buffer.AsMemory(), cancellation).ConfigureAwait(false);
            if (read.MessageType == WebSocketMessageType.Close) return null;
            if (read.MessageType != WebSocketMessageType.Binary || result.Length + read.Count > limit)
                throw new InvalidDataException("Expected a bounded binary frame.");
            result.Write(buffer, 0, read.Count);
            if (read.EndOfMessage) return result.ToArray();
            if (part == 0 && limit > 512) buffer = new byte[Math.Min(16384, limit)];
        }
        throw new InvalidDataException("Too many fragments.");
    }

    public static Task SendAsync(WebSocket socket, byte[] data, CancellationToken cancellation) =>
        socket.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Binary, true, cancellation);
}
