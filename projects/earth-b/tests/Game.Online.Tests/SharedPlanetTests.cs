using EarthB.Online;
using EarthB.Session;

namespace EarthB.Tests;

public sealed partial class RoomTests
{
    private const int Korea = 18 * Biosphere.Width + 109;

    [Fact]
    public async Task InvalidInvitationDoesNotRetryOrQueueCommands()
    {
        await using var client = new PlanetClient(endpoint, Guid.NewGuid().ToString("N"));
        client.Start();
        while (client.State == LinkState.Connecting) await Task.Delay(10, deadline.Token);
        Assert.Equal(LinkState.Denied, client.State);
        Assert.Equal(0, client.Send(RoomAction.Presence, Korea));
        Assert.False(client.TryRead(out _));
    }

    [Fact]
    public async Task TwoObserversSeeTheSameLandWeatherAndGuidanceWithoutCreatingPeople()
    {
        await using var first = Join();
        var alone = await Receive(first, update => update.Packet.Players.Length == 1);
        var host = alone.Packet.Self;
        Assert.Equal(host, alone.Packet.Host);
        Assert.Equal(0, alone.World.Population);
        var paused = await Act(first, RoomAction.Pause, 1);
        Assert.True(paused.Packet.Paused);

        await using var second = Join();
        var guest = (await Receive(second, update => update.Packet.Players.Length == 2)).Packet.Self;
        Assert.NotEqual(guest, host);
        var location = await Act(second, RoomAction.Presence, Korea);
        var view = await Receive(first, update => update.Packet.Players.Contains(new Peer(guest, Korea)));
        Assert.Contains(new Peer(host, -1), view.Packet.Players);
        Assert.Equal(host, location.Packet.Host);
        Assert.Equal(guest, location.Packet.Self);

        var expected = Wire.Restore(paused.Packet.Snapshot);
        var target = Enumerable.Range(0, Biosphere.Width * Biosphere.Height)
            .First(i => expected.CanApply(Blessing.Forest, i) && expected.Forest[i] == 0);
        var planted = await Act(first, RoomAction.Forest, target);
        Assert.True(expected.Apply(Blessing.Forest, target));
        Assert.Equal(Bytes(expected), Bytes(planted.World));
        var rain = await Act(second, RoomAction.Rain, Korea);
        Assert.True(expected.Apply(Blessing.Rain, Korea));
        Assert.Equal(Bytes(expected), Bytes(rain.World));
        var guided = await Act(second, RoomAction.Village, Korea);
        Assert.True(expected.Apply(Blessing.Village, Korea));
        var seen = await Receive(first, update => update.Packet.Actions.Any(
            action => action.PlayerId == guest && action.Action == RoomAction.Village));
        Assert.Equal(Bytes(expected), Bytes(guided.World));
        Assert.Equal(Bytes(expected), Bytes(seen.World));
        Assert.Equal(0, seen.World.Population);
        Assert.Equal(0, seen.World.Villages);
        Assert.Equal(Korea, seen.World.PreferredSite);
        Assert.Equal(100, seen.World.Forest[target]);
        Assert.Equal(seen.World.Tick + 16, seen.World.BlessedUntil[Korea]);
        Assert.True(seen.Packet.Saved);

        var invalid = await Act(second, RoomAction.Rain, 0, Refusal.Invalid);
        Assert.Equal(Bytes(expected), Bytes(invalid.World));
        await using var newcomer = Join();
        var arrived = await Receive(newcomer, update => update.Packet.Players.Length == 3);
        Assert.True(arrived.Packet.Paused);
        Assert.Equal(Bytes(expected), Bytes(arrived.World));
        Assert.Contains(new Peer(guest, Korea), arrived.Packet.Players);
        await Act(second, RoomAction.Presence, -1);
        await Receive(newcomer, update => update.Packet.Players.Contains(new Peer(guest, -1)));
    }

    [Fact]
    public async Task ConflictingInterventionsAreDecidedOnceByTheServer()
    {
        await using var first = Join();
        await Receive(first, update => update.Packet.Players.Length == 1);
        var paused = await Act(first, RoomAction.Pause, 1);
        await using var second = Join();
        await Receive(second, update => update.Packet.Players.Length == 2);
        var cell = Enumerable.Range(0, Biosphere.Width * Biosphere.Height)
            .First(i => paused.World.CanApply(Blessing.Forest, i));
        var left = first.Send(RoomAction.Forest, cell);
        var right = second.Send(RoomAction.Forest, cell);
        var outcomes = await Task.WhenAll(Answer(first, left), Answer(second, right));
        var errors = outcomes.Select(pair => pair.Result.Error).OrderBy(error => error).ToArray();
        Assert.Equal(new[] { Refusal.None, Refusal.Invalid }, errors);
        Assert.Equal(Bytes(outcomes[0].State.World), Bytes(outcomes[1].State.World));
        Assert.Equal(100, outcomes[0].State.World.Forest[cell]);
    }

    [Fact]
    public async Task OnlyTheHostControlsTimeAndTheNextPlayerTakesOverWhenTheyLeave()
    {
        await using var guest = new PlanetClient(endpoint, invite);
        await using (var host = Join())
        {
            await Receive(host, update => update.Packet.Players.Length == 1);
            var paused = await Act(host, RoomAction.Pause, 1);
            guest.Start();
            await Receive(guest, update => update.Packet.Players.Length == 2);
            var still = await Act(guest, RoomAction.Pause, 0, Refusal.NotHost);
            Assert.True(still.Packet.Paused);
            Assert.Equal(paused.World.Tick, still.World.Tick);
            var denied = await Act(guest, RoomAction.Speed, 16, Refusal.NotHost);
            Assert.Equal(1, denied.Packet.Speed);
            var invalid = await Act(host, RoomAction.Speed, 2, Refusal.Invalid);
            Assert.Equal(1, invalid.Packet.Speed);
            Assert.Equal(4, (await Act(host, RoomAction.Speed, 4)).Packet.Speed);
        }
        var promoted = await Receive(guest, update => update.Packet.Players.Length == 1 &&
            update.Packet.Host == update.Packet.Self);
        Assert.Equal(16, (await Act(guest, RoomAction.Speed, 16)).Packet.Speed);
        if (promoted.Packet.Paused) await Act(guest, RoomAction.Pause, 0);
        var growing = await Receive(guest, update => update.World.Tick > promoted.World.Tick + 8);
        Assert.Equal(16, growing.Packet.Speed);
        Assert.True(growing.Packet.Revision > promoted.Packet.Revision);
    }

    private PlanetClient Join()
    {
        var client = new PlanetClient(endpoint, invite);
        client.Start();
        return client;
    }

    private async Task<Update> Act(PlanetClient client, RoomAction action, int value, Refusal expected = Refusal.None)
    {
        var (state, result) = await Answer(client, client.Send(action, value));
        Assert.Equal((action, value, expected), (result.Action, result.Value, result.Error));
        return state;
    }

    private async Task<(Update State, Outcome Result)> Answer(PlanetClient client, int id)
    {
        Assert.True(id > 0, $"Command not queued, connection {client.State}.");
        var state = await Receive(client, update => update.Packet.Actions.Any(
            action => action.PlayerId == update.Packet.Self && action.RequestId == id));
        return (state, Assert.Single(state.Packet.Actions,
            action => action.PlayerId == state.Packet.Self && action.RequestId == id));
    }

    private async Task<Update> Receive(PlanetClient client, Func<Update, bool> matches)
    {
        while (!deadline.IsCancellationRequested)
        {
            while (client.TryRead(out var state))
                if (matches(state)) return state;
            Assert.NotEqual(LinkState.Denied, client.State);
            Assert.NotEqual(LinkState.Offline, client.State);
            await Task.Delay(10, deadline.Token);
        }
        throw new TimeoutException($"Timed out waiting for a server update, connection {client.State}.");
    }

    private static byte[] Bytes(Biosphere world)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        world.Write(writer);
        writer.Flush();
        return stream.ToArray();
    }
}
