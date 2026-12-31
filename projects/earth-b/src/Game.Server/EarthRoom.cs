using System.Diagnostics;
using System.Net.WebSockets;
using Outcome = EarthB.Online.Outcome;
using System.Threading.Channels;
using EarthB.Online;
using EarthB.Presentation;
using EarthB.Session;

namespace EarthB.Server;

// One clock and one owner for all mutable game state. Network I/O never holds the simulation lock.
internal sealed class EarthRoom : BackgroundService
{
    private readonly object gate = new();
    private readonly SemaphoreSlim capacity = new(8, 8);
    private readonly List<Participant> players = new();
    private readonly FileStream lease;
    private readonly PlanetRun game;
    private int nextId;
    private long revision;
    private long lastTick, lastBroadcast;
    private bool stopped;

    public EarthRoom(string path, int seed)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        lease = new FileStream(path + ".server.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        try
        {
            game = new PlanetRun(path, new Metrics(), seed);
            game.Flush();
            if (game.Storage != PlanetStorage.Ready)
                throw new IOException("Unable to load or save the server planet.");
        }
        catch
        {
            lease.Dispose();
            throw;
        }
    }

    public bool Ready { get { lock (gate) return !stopped && game.Storage == PlanetStorage.Ready; } }
    public bool TryReserve() => capacity.Wait(0);
    public void Release() => capacity.Release();

    public async Task PlayAsync(WebSocket socket, CancellationTokenSource lifetime)
    {
        Participant player;
        lock (gate)
        {
            if (!Ready) return;
            if (players.Count == 0)
            {
                // A room only ages while someone is there, even after a long server uptime.
                if (game.Paused) game.TogglePause();
                game.SetSpeed(1);
                lastTick = Stopwatch.GetTimestamp();
            }
            player = new Participant(++nextId, lifetime);
            players.Add(player);
            Publish();
        }

        var receiver = ReceiveAsync(socket, player, lifetime.Token);
        var sender = player.SendAsync(socket, lifetime.Token);
        try
        {
            var first = await Task.WhenAny(receiver, sender);
            if (first == receiver && receiver.IsCompletedSuccessfully && socket.State == WebSocketState.CloseReceived)
            {
                player.Complete();
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                await sender.WaitAsync(timeout.Token);
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, timeout.Token);
            }
        }
        catch (Exception e) when (IsDisconnect(e)) { }
        finally
        {
            lock (gate)
            {
                players.Remove(player);
                if (!stopped)
                {
                    if (players.Count == 0) game.Flush();
                    else Publish();
                }
            }
            lifetime.Cancel();
            try { await Task.WhenAll(sender, receiver); }
            catch (Exception e) when (IsDisconnect(e)) { }
        }
    }

    private static bool IsDisconnect(Exception e) =>
        e is OperationCanceledException or WebSocketException or IOException or InvalidDataException or ObjectDisposedException;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            lock (gate)
            {
                if (stopped) return;
                var restoring = game.Storage == PlanetStorage.Retry;
                if (restoring) game.Flush();
                if (players.Count == 0) continue;
                if (!Ready || restoring)
                {
                    lastTick = Stopwatch.GetTimestamp();
                    if (Ready || Stopwatch.GetElapsedTime(lastBroadcast).TotalSeconds >= 3) Publish();
                    continue;
                }
                var before = game.World.Tick;
                Advance();
                if (before != game.World.Tick || Stopwatch.GetElapsedTime(lastBroadcast).TotalSeconds >= 3)
                    Publish();
            }
        }
    }

    private void Advance()
    {
        var now = Stopwatch.GetTimestamp();
        game.Advance(Math.Min(.5, Stopwatch.GetElapsedTime(lastTick, now).TotalSeconds));
        lastTick = now;
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        Shutdown();
        await base.StopAsync(cancellationToken);
    }

    public override void Dispose()
    {
        Shutdown();
        base.Dispose();
    }

    private void Shutdown()
    {
        lock (gate)
        {
            if (stopped) return;
            stopped = true;
            foreach (var player in players) player.Disconnect();
            try { game.Flush(); }
            finally { lease.Dispose(); }
        }
    }

    private async Task ReceiveAsync(WebSocket socket, Participant player, CancellationToken cancellation)
    {
        var limit = Math.Max(Wire.RequestLimit, Wire.VoiceLimit);
        while (await Wire.ReceiveAsync(socket, limit, cancellation) is { } bytes)
        {
            if (Wire.IsVoice(bytes))
            {
                var now = Stopwatch.GetTimestamp();
                var frame = Wire.ReadVoice(bytes);
                if (frame.PlayerId != 0) throw new InvalidDataException("Invalid speaker.");
                if (!player.AllowVoice(frame.Sequence, now)) continue;

                // A clip never enters the simulation, save, analytics or the speaker's own queue.
                var clip = new Clip(Wire.Encode(frame with { PlayerId = player.Id }), now, cancellation);
                lock (gate)
                {
                    if (stopped || cancellation.IsCancellationRequested) return;
                    foreach (var listener in players)
                        if (listener != player) listener.Relay(clip);
                }
                continue;
            }

            var request = Wire.ReadRequest(bytes);
            if (request.Id <= 0 || !Enum.IsDefined(request.Action)) throw new InvalidDataException("Invalid request.");
            // Retransmitting a command cannot create a second migration or apply a blessing twice.
            if (request.Id <= player.LastId) throw new InvalidDataException("Out-of-order command.");
            player.LastId = request.Id;
            var allowed = player.Allow();
            lock (gate)
            {
                if (stopped || cancellation.IsCancellationRequested) return;
                if (Ready) Advance();
                var refusal = !allowed ? Refusal.RateLimit : !Ready ? Refusal.Storage : Apply(player, request);
                Publish(new Outcome(player.Id, request.Id, request.Action, request.Value, refusal));
            }
        }
    }

    private Refusal Apply(Participant player, Request request)
    {
        var value = request.Value;
        switch (request.Action)
        {
            case RoomAction.Presence:
                if (value is < -1 or >= Biosphere.Width * Biosphere.Height) return Refusal.Invalid;
                player.Cell = value;
                return Refusal.None;
            case RoomAction.Pause:
                if (players[0] != player) return Refusal.NotHost;
                if (value is not (0 or 1)) return Refusal.Invalid;
                if (game.Paused != (value == 1)) game.TogglePause();
                return Refusal.None;
            case RoomAction.Speed:
                if (players[0] != player) return Refusal.NotHost;
                if (value is not (1 or 4 or 16)) return Refusal.Invalid;
                game.SetSpeed(value);
                return Refusal.None;
        }
        var blessing = request.Action switch
        {
            RoomAction.Rain => Blessing.Rain,
            RoomAction.Forest => Blessing.Forest,
            RoomAction.Village => Blessing.Village,
            _ => throw new InvalidDataException("Unknown action.")
        };
        if (!game.World.CanApply(blessing, value)) return Refusal.Invalid;
        game.Select(blessing);
        if (!game.Apply(value)) return Refusal.Invalid;
        return Ready ? Refusal.None : Refusal.Storage;
    }

    private void Publish(Outcome? action = null)
    {
        // All participants see exactly the same immutable snapshot for a revision.
        var snapshot = Wire.Snapshot(game.World);
        var roster = players.Select(player => new Peer(player.Id, player.Cell)).ToArray();
        Outcome[] outcomes = action is null ? [] : [action];
        var packet = new ServerPacket(++revision, 0, players[0].Id, game.Paused, game.Speed,
            Ready, roster, outcomes, snapshot);
        lastBroadcast = Stopwatch.GetTimestamp();
        foreach (var player in players)
        {
            // Do not silently drop acknowledgements for a client that has fallen behind.
            player.Update(packet with { Self = player.Id });
        }
    }

    private readonly record struct Clip(byte[] Bytes, long Arrival, CancellationToken Speaker);

    private sealed class Participant(int id, CancellationTokenSource lifetime)
    {
        private long window = Stopwatch.GetTimestamp();
        private int count;
        private readonly Queue<long> arrivals = new();
        private int lastSequence = -1;
        public int Id => id;
        public int Cell { get; set; } = -1;
        public int LastId { get; set; }
        private readonly Channel<ServerPacket> updates = Channel.CreateBounded<ServerPacket>(
            new BoundedChannelOptions(32) { SingleReader = true });
        // Five 20 ms frames for each of up to seven speakers. Only voice is disposable.
        private readonly Channel<Clip> voice = Channel.CreateBounded<Clip>(
            new BoundedChannelOptions(35) { SingleReader = true, FullMode = BoundedChannelFullMode.DropOldest });
        // Coalesce notifications. Only one task may write to a WebSocket.
        private readonly Channel<bool> wake = Channel.CreateBounded<bool>(1);

        public bool Allow()
        {
            if (Stopwatch.GetElapsedTime(window).TotalSeconds >= 1)
            {
                count = 0;
                window = Stopwatch.GetTimestamp();
            }
            if (++count > 20) throw new InvalidDataException("Too many commands.");
            return count <= 12;
        }

        public bool AllowVoice(int sequence, long now)
        {
            // A sliding window includes duplicates and bursts across second boundaries.
            while (arrivals.TryPeek(out var first) && Stopwatch.GetElapsedTime(first, now).TotalSeconds >= 1)
                arrivals.Dequeue();
            if (arrivals.Count >= 130) throw new InvalidDataException("Too many voice frames.");
            arrivals.Enqueue(now);
            if (sequence <= lastSequence) return false;
            lastSequence = sequence;
            return arrivals.Count <= 65;
        }

        public void Update(ServerPacket packet)
        {
            if (!updates.Writer.TryWrite(packet)) Disconnect();
            else wake.Writer.TryWrite(true);
        }

        public void Relay(Clip clip)
        {
            voice.Writer.TryWrite(clip);
            wake.Writer.TryWrite(true);
        }

        public void Complete() => wake.Writer.TryComplete();
        public void Disconnect() => _ = lifetime.CancelAsync();

        public async Task SendAsync(WebSocket socket, CancellationToken cancellation)
        {
            await foreach (var _ in wake.Reader.ReadAllAsync(cancellation))
            {
                while (socket.State == WebSocketState.Open)
                {
                    byte[] data;
                    if (updates.Reader.TryRead(out var packet)) data = Wire.Encode(packet);
                    else if (voice.Reader.TryRead(out var clip))
                    {
                        if (clip.Speaker.IsCancellationRequested ||
                            Stopwatch.GetElapsedTime(clip.Arrival).TotalMilliseconds > 100) continue;
                        data = clip.Bytes;
                    }
                    else break;

                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
                    timeout.CancelAfter(TimeSpan.FromSeconds(5));
                    await Wire.SendAsync(socket, data, timeout.Token);
                }
            }
        }
    }
}
