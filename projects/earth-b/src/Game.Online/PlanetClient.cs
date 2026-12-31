using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using System.Threading.Channels;
using EarthB.Session;

namespace EarthB.Online;

public enum LinkState { Connecting, Online, Reconnecting, Denied, Offline }
public sealed record Update(ServerPacket Packet, Biosphere World);

// The network worker never touches game nodes. Every connection owns its own outbox.
// Neither microphone frames nor commands are replayed after a socket failure.
public sealed class PlanetClient : IDisposable, IAsyncDisposable
{
    private const int BacklogLimit = 32;
    private const int MicrophoneFrames = 4, PlaybackFrames = 32;
    private readonly record struct BufferedVoice(VoiceFrame Frame, long Timestamp);

    // A single wake-up is enough. The socket sender drains both queues, checking for
    // commands before every voice frame so speech can never fill the command backlog.
    private sealed class Outbox
    {
        public readonly Queue<Request> Commands = new();
        public readonly Queue<BufferedVoice> Microphone = new();
        public readonly Channel<bool> Ready = Channel.CreateBounded<bool>(1);
        public int VoiceSequence;
    }

    private readonly Uri address;
    private readonly string roomKey;
    private readonly object gate = new();
    private readonly Queue<Update> updates = new();
    private readonly HashSet<int> pending = new();
    private readonly CancellationTokenSource stop = new();
    private Task? worker;
    private readonly Queue<BufferedVoice> playback = new();
    private Outbox? outbound;
    private LinkState state = LinkState.Offline;
    private bool disposed;
    private int sequence, unconfirmed;

    public PlanetClient(Uri endpoint, string roomKey)
    {
        address = ServerAddress(endpoint);
        if (string.IsNullOrWhiteSpace(roomKey) || roomKey.Length is < 16 or > 256 ||
            roomKey.Any(c => c is < '!' or > '~'))
            throw new ArgumentException("Invalid room invitation.", nameof(roomKey));
        this.roomKey = roomKey;
    }

    public LinkState State { get { lock (gate) return state; } }

    public void Start()
    {
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (worker != null) return;
            state = LinkState.Connecting;
            worker = Task.Run(() => RunAsync(stop.Token));
        }
    }

    // Zero means no command was admitted. A positive id is not a server acknowledgement.
    public int Send(RoomAction action, int value)
    {
        lock (gate)
        {
            if (state != LinkState.Online || outbound == null || pending.Count >= BacklogLimit ||
                outbound.Commands.Count >= BacklogLimit) return 0;
            sequence = sequence == int.MaxValue ? 1 : sequence + 1;
            outbound.Commands.Enqueue(new Request(sequence, action, value));
            outbound.Ready.Writer.TryWrite(true);
            if (action != RoomAction.Presence) pending.Add(sequence);
            return sequence;
        }
    }

    public bool SendVoice(byte[] samples)
    {
        if (samples is not { Length: Wire.VoiceSamples }) return false;
        lock (gate)
        {
            if (state != LinkState.Online || outbound == null) return false;
            var id = outbound.VoiceSequence == int.MaxValue ? 1 : outbound.VoiceSequence + 1;
            outbound.VoiceSequence = id;
            // The capture callback may immediately reuse its sample buffer.
            var frame = new VoiceFrame(0, id, samples.ToArray());
            BufferVoice(outbound.Microphone, MicrophoneFrames, frame);
            outbound.Ready.Writer.TryWrite(true);
            return true;
        }
    }

    public bool TryReadVoice(out VoiceFrame frame)
    {
        lock (gate) return TakeFresh(playback, 250, out frame);
    }

    private static void BufferVoice(Queue<BufferedVoice> queue, int limit, VoiceFrame frame)
    {
        if (queue.Count >= limit) queue.Dequeue();
        queue.Enqueue(new BufferedVoice(frame, Stopwatch.GetTimestamp()));
    }

    // Keep the latency bounded even when speech stopped during a long terrain load.
    private static bool TakeFresh(Queue<BufferedVoice> queue, int maxAgeMs, out VoiceFrame frame)
    {
        while (queue.TryDequeue(out var next))
        {
            if (Stopwatch.GetElapsedTime(next.Timestamp).TotalMilliseconds > maxAgeMs) continue;
            frame = next.Frame;
            return true;
        }
        frame = null!;
        return false;
    }

    public bool TryRead(out Update update)
    {
        lock (gate)
        {
            if (!updates.TryDequeue(out update!)) return false;
            foreach (var result in update.Packet.Actions)
                if (result.PlayerId == update.Packet.Self) pending.Remove(result.RequestId);
            return true;
        }
    }

    public int TakeUnconfirmed()
    {
        lock (gate)
        {
            var count = unconfirmed;
            unconfirmed = 0;
            return count;
        }
    }

    private void Disconnect(LinkState next)
    {
        lock (gate)
        {
            outbound?.Ready.Writer.TryComplete();
            outbound = null;
            playback.Clear();
            updates.Clear();
            unconfirmed += pending.Count;
            pending.Clear();
            state = disposed ? LinkState.Offline : next;
        }
    }

    private async Task RunAsync(CancellationToken cancellation)
    {
        // Never allow a redirect to send a room invitation to a different origin.
        using var http = new HttpMessageInvoker(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = address.Scheme == "wss",
            UseCookies = false
        });
        var failures = 0;
        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                using var socket = CreateSocket(roomKey);
                var next = LinkState.Reconnecting;
                try
                {
                    using (var connecting = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
                    {
                        connecting.CancelAfter(TimeSpan.FromSeconds(6));
                        await socket.ConnectAsync(address, http, connecting.Token);
                    }
                    await ExchangeAsync(socket, cancellation);
                }
                catch (Exception e) when (e is InvalidDataException or NotSupportedException or System.Text.Json.JsonException)
                {
                    // A malformed snapshot or incompatible protocol will not heal on retry.
                    next = LinkState.Offline;
                }
                catch (Exception e) when (e is WebSocketException or HttpRequestException or IOException or OperationCanceledException)
                {
                    if (socket.HttpStatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.Conflict)
                        next = LinkState.Denied;
                    else if ((int)socket.HttpStatusCode is >= 300 and < 500 && socket.HttpStatusCode != HttpStatusCode.TooManyRequests)
                        next = LinkState.Offline;
                }
                if (State == LinkState.Online) failures = 0;
                if (failures >= 8 && next == LinkState.Reconnecting) next = LinkState.Offline;
                Disconnect(next);
                if (next != LinkState.Reconnecting) return;
                await Task.Delay(Math.Min(500 << failures++, 5000), cancellation);
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
        finally
        {
            if (State != LinkState.Denied) Disconnect(LinkState.Offline);
        }
    }

    private async Task ExchangeAsync(ClientWebSocket socket, CancellationToken cancellation)
    {
        var queue = new Outbox();
        using var active = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        var receive = ReceiveAsync(socket, queue, active.Token);
        var send = SendAsync(socket, queue, active.Token);
        await Task.WhenAny(receive, send);
        active.Cancel();
        await Task.WhenAll(receive, send);
    }

    private async Task ReceiveAsync(WebSocket socket, Outbox queue, CancellationToken cancellation)
    {
        Update? previous = null;
        // Only a complete Earth update renews the deadline. Speech and fragments do not.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(8));
        while (!timeout.IsCancellationRequested)
        {
            var bytes = await Wire.ReceiveAsync(socket, Wire.PacketLimit, timeout.Token);
            if (bytes == null) return;
            if (Wire.IsVoice(bytes))
            {
                var frame = Wire.ReadVoice(bytes);
                if (previous == null || frame.PlayerId == previous.Packet.Self ||
                    !previous.Packet.Players.Any(p => p.Id == frame.PlayerId)) continue;
                lock (gate)
                {
                    if (disposed || timeout.IsCancellationRequested) return;
                    BufferVoice(playback, PlaybackFrames, frame);
                }
                continue;
            }
            var packet = Wire.ReadPacket(bytes);
            if (previous != null && (packet.Revision <= previous.Packet.Revision || packet.Self != previous.Packet.Self))
                throw new InvalidDataException("Unexpected room update order.");
            // Heartbeats and other players' cursors often share the same read-only world.
            var world = previous != null && packet.Snapshot.AsSpan().SequenceEqual(previous.Packet.Snapshot)
                ? previous.World : Wire.Restore(packet.Snapshot);
            previous = new Update(packet, world);
            lock (gate)
            {
                if (disposed || timeout.IsCancellationRequested) return;
                // Never grow unbounded while a client is suspended or rendering a new terrain.
                if (updates.Count >= BacklogLimit) throw new IOException("Game client fell behind.");
                updates.Enqueue(previous);
                outbound = queue;
                state = LinkState.Online;
            }
            timeout.CancelAfter(TimeSpan.FromSeconds(16));
        }
    }

    private async Task SendAsync(WebSocket socket, Outbox queue, CancellationToken cancellation)
    {
        await foreach (var _ in queue.Ready.Reader.ReadAllAsync(cancellation))
        {
            while (!cancellation.IsCancellationRequested)
            {
                Request? request;
                VoiceFrame? voice = null;
                lock (gate)
                {
                    if (queue != outbound) return;
                    if (!queue.Commands.TryDequeue(out request) && !TakeFresh(queue.Microphone, 120, out voice)) break;
                }
                var bytes = request != null ? Wire.Encode(request) : Wire.Encode(voice!);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                timeout.CancelAfter(TimeSpan.FromSeconds(5));
                await Wire.SendAsync(socket, bytes, timeout.Token);
            }
        }
    }

    private static ClientWebSocket CreateSocket(string roomKey)
    {
        var socket = new ClientWebSocket();
        socket.Options.CollectHttpResponseDetails = true;
        socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(5);
        socket.Options.KeepAliveTimeout = TimeSpan.FromSeconds(5);
        socket.Options.SetRequestHeader("Authorization", "Bearer " + roomKey);
        return socket;
    }

    private static Uri ServerAddress(Uri address)
    {
        if (!address.IsAbsoluteUri || address.Scheme is not ("ws" or "wss") || address.Host.Length == 0 ||
            address.UserInfo.Length != 0 || address.Query.Length != 0 || address.Fragment.Length != 0 ||
            address.AbsolutePath is not ("/" or "/earth" or "/earth/"))
            throw new ArgumentException("Expected a WebSocket server address without credentials.", nameof(address));
        return new Uri(address, Wire.Path);
    }

    public void Dispose()
    {
        Task? current;
        lock (gate)
        {
            if (disposed) return;
            disposed = true;
            current = worker;
            Disconnect(LinkState.Offline);
        }
        stop.Cancel();
        // A synchronous Godot exit must not wait for DNS or a socket timeout.
        if (current == null) stop.Dispose();
        else _ = current.ContinueWith(_ => stop.Dispose(), TaskScheduler.Default);
    }

    public async ValueTask DisposeAsync()
    {
        Dispose();
        if (worker != null) await worker.ConfigureAwait(false);
    }
}
