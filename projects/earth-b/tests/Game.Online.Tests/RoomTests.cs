using System.Net;
using System.Net.WebSockets;
using EarthB.Online;
using EarthB.Server;
using Microsoft.AspNetCore.Builder;

namespace EarthB.Tests;

// Exercise the real socket boundary with a new Kestrel listener, save and invite for every test.
public sealed partial class RoomTests : IAsyncLifetime
{
    private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("earth-b-room-test-");
    private readonly CancellationTokenSource deadline = new(TimeSpan.FromSeconds(30));
    private readonly string invite = Guid.NewGuid().ToString("N");
    private readonly TaskCompletionSource<Action> abortFirstSocket = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private WebApplication? server;
    private Uri endpoint = null!;
    private string SavePath => Path.Combine(directory.FullName, "planet.eb");

    public Task InitializeAsync() => StartAsync(0);

    private async Task StartAsync(int port)
    {
        server = EarthServer.Build(["--urls", $"http://127.0.0.1:{port}", "--world", SavePath, "--seed", "7"], invite);
        // Allow a single transport failure while the other clients and the real room keep running.
        server.Use((context, next) =>
        {
            if (context.WebSockets.IsWebSocketRequest) abortFirstSocket.TrySetResult(context.Abort);
            return next(context);
        });
        await server.StartAsync(deadline.Token);
        endpoint = new UriBuilder(Assert.Single(server.Urls)) { Scheme = "ws", Path = "/earth" }.Uri;
    }

    private async Task StopAsync()
    {
        if (server == null) return;
        var current = server;
        server = null;
        using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(6));
        try { await current.StopAsync(stop.Token); }
        finally { await current.DisposeAsync(); }
    }

    public async Task DisposeAsync()
    {
        try { await StopAsync(); }
        finally
        {
            deadline.Dispose();
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task ReadinessDoesNotNeedAnInviteButJoiningAlwaysDoes()
    {
        using var http = new HttpClient();
        var health = new UriBuilder(endpoint) { Scheme = "http", Path = "/health" }.Uri;
        var body = await http.GetStringAsync(health, deadline.Token);
        Assert.DoesNotContain(invite, body);
        Assert.DoesNotContain(SavePath, body);
        await ExpectRejected(null, HttpStatusCode.Unauthorized);
        await ExpectRejected(Guid.NewGuid().ToString("N"), HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task OversizedFragmentedCommandDisconnectsOnlyItsSender()
    {
        await using var host = Join();
        await Receive(host, update => update.Packet.Players.Length == 1);
        var paused = await Act(host, RoomAction.Pause, 1);
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Authorization", "Bearer " + invite);
        await socket.ConnectAsync(endpoint, deadline.Token);
        await Receive(host, update => update.Packet.Players.Length == 2);

        var request = Wire.Encode(new Request(1, RoomAction.Rain, Korea));
        var spaces = Enumerable.Repeat((byte)' ', Wire.RequestLimit + 1 - request.Length).ToArray();
        await socket.SendAsync(request, WebSocketMessageType.Binary, false, deadline.Token);
        await socket.SendAsync(spaces, WebSocketMessageType.Binary, true, deadline.Token);
        var after = await Receive(host, update => update.Packet.Players.Length == 1);
        Assert.Equal(Bytes(paused.World), Bytes(after.World));
        Assert.Equal(4, (await Act(host, RoomAction.Speed, 4)).Packet.Speed);
    }

    [Fact]
    public async Task AnotherRoomCannotWriteTheSamePlanet()
    {
        await using var duplicate = EarthServer.Build(["--urls", "http://127.0.0.1:0", "--world", SavePath, "--seed", "7"], invite);
        await Assert.ThrowsAnyAsync<IOException>(() => duplicate.StartAsync(deadline.Token));
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Authorization", "Bearer " + invite);
        await socket.ConnectAsync(endpoint, deadline.Token);
        Assert.Equal(WebSocketState.Open, socket.State);
    }

    [Fact]
    public async Task TheNinthPlayerCannotEnterAnEightPlayerRoom()
    {
        var sockets = Enumerable.Range(0, 8).Select(_ => new ClientWebSocket()).ToArray();
        try
        {
            foreach (var socket in sockets)
            {
                socket.Options.SetRequestHeader("Authorization", "Bearer " + invite);
                await socket.ConnectAsync(endpoint, deadline.Token);
            }
            await ExpectRejected(invite, HttpStatusCode.Conflict);
        }
        finally
        {
            foreach (var socket in sockets) socket.Dispose();
        }
    }

    private async Task ExpectRejected(string? key, HttpStatusCode status)
    {
        using var socket = new ClientWebSocket();
        socket.Options.CollectHttpResponseDetails = true;
        if (key != null) socket.Options.SetRequestHeader("Authorization", "Bearer " + key);
        await Assert.ThrowsAsync<WebSocketException>(() => socket.ConnectAsync(endpoint, deadline.Token));
        Assert.Equal(status, socket.HttpStatusCode);
    }
}
