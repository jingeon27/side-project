using EarthB.Online;
using EarthB.Session;

namespace EarthB.Tests;

public sealed partial class RoomTests
{
    [Fact]
    public async Task DisconnectedHostReturnsAsAGuestWithoutReplayingUnreadCommands()
    {
        await using var original = Join();
        var before = await Receive(original, update => update.Packet.Players.Length == 1);
        await Act(original, RoomAction.Pause, 1);
        await using var other = Join();
        var joined = await Receive(other, update => update.Packet.Players.Length == 2);

        // The other player sees both commands commit, but the sender never consumes the replies.
        var rain = original.Send(RoomAction.Rain, Korea);
        var cursor = original.Send(RoomAction.Presence, Korea);
        Assert.True(rain > 0 && cursor > rain);
        var applied = await Receive(other, update => update.Packet.Actions.Contains(
            new Outcome(before.Packet.Self, rain, RoomAction.Rain, Korea, Refusal.None)));
        await Receive(other, update => update.Packet.Players.Contains(new Peer(before.Packet.Self, Korea)));
        Assert.Equal(applied.World.Tick + 16, applied.World.BlessedUntil[Korea]);
        var abort = await abortFirstSocket.Task.WaitAsync(deadline.Token);
        abort();

        var promoted = await Receive(other, update => update.Packet.Players.Length == 1);
        Assert.Equal(joined.Packet.Self, promoted.Packet.Host);
        var reunited = await Receive(other, update => update.Packet.Players.Length == 2);
        Assert.Equal(promoted.Packet.Self, reunited.Packet.Host);
        Assert.DoesNotContain(reunited.Packet.Players, peer => peer.Id == before.Packet.Self);
        Assert.Equal(1, original.TakeUnconfirmed()); // A cursor update does not count as an intervention.
        Assert.Equal(0, original.TakeUnconfirmed());
        var returned = await Receive(original, _ => true);
        Assert.Equal(reunited.Packet.Revision, returned.Packet.Revision);
        Assert.NotEqual(before.Packet.Self, returned.Packet.Self);
        Assert.Contains(new Peer(returned.Packet.Self, -1), reunited.Packet.Players);
        Assert.Equal(Bytes(applied.World), Bytes(returned.World));

        await Act(other, RoomAction.Speed, 4);
        var denied = await Act(original, RoomAction.Speed, 16, Refusal.NotHost);
        Assert.Equal(4, denied.Packet.Speed);
        // The new command is an ordering barrier. An automatic replay would arrive before it.
        await Receive(other, update =>
        {
            Assert.DoesNotContain(update.Packet.Actions, action =>
                action.Action is RoomAction.Rain or RoomAction.Presence);
            return update.Packet.Revision == denied.Packet.Revision;
        });
        var guided = await Act(original, RoomAction.Village, Korea);
        var shared = await Receive(other, update => update.Packet.Revision == guided.Packet.Revision);
        Assert.Equal(Korea, shared.World.PreferredSite);
        Assert.Equal(Bytes(guided.World), Bytes(shared.World));
    }

    [Fact]
    public async Task BothClientsAutomaticallyRejoinThePersistedPlanetWithoutReplayingOfflineActions()
    {
        await using var first = Join();
        await Receive(first, update => update.Packet.Players.Length == 1);
        await Act(first, RoomAction.Pause, 1);
        await using var second = Join();
        await Receive(second, update => update.Packet.Players.Length == 2);
        var guided = await Act(second, RoomAction.Village, Korea);
        await Receive(first, update => update.Packet.Revision == guided.Packet.Revision);

        var port = endpoint.Port;
        await StopAsync();
        foreach (var client in new[] { first, second })
        {
            while (client.State == LinkState.Online) await Task.Delay(10, deadline.Token);
            Assert.Equal(LinkState.Reconnecting, client.State);
            Assert.Equal(0, client.Send(RoomAction.Rain, Korea));
            Assert.Equal(0, client.TakeUnconfirmed());
            Assert.False(client.TryRead(out _));
        }
        Assert.Equal(Bytes(guided.World), Bytes(new PlanetSlot(SavePath).Open()));

        // Either connection may win the race to be the new host. Compare the same revision.
        await StartAsync(port);
        var restored = await Task.WhenAll(
            Receive(first, update => update.Packet.Players.Length == 2),
            Receive(second, update => update.Packet.Players.Length == 2));
        var left = restored[0];
        var right = restored[1];
        Assert.Equal(left.Packet.Revision, right.Packet.Revision);
        Assert.Equal(left.Packet.Host, right.Packet.Host);
        Assert.NotEqual(left.Packet.Self, right.Packet.Self);
        Assert.Equal(Bytes(left.World), Bytes(right.World));
        Assert.False(left.Packet.Paused);
        Assert.Equal(1, left.Packet.Speed);
        Assert.Equal(Korea, left.World.PreferredSite);
        Assert.Equal(0, left.World.BlessedUntil[Korea]);

        var (host, guest) = left.Packet.Self == left.Packet.Host ? (first, second) : (second, first);
        var paused = await Act(host, RoomAction.Pause, 1);
        var denied = await Act(guest, RoomAction.Pause, 0, Refusal.NotHost);
        Assert.True(denied.Packet.Paused);
        Assert.Equal(0, denied.World.BlessedUntil[Korea]);
        Assert.Equal(Bytes(paused.World), Bytes(denied.World));
        var resumed = await Act(guest, RoomAction.Rain, Korea);
        var seen = await Receive(host, update => update.Packet.Revision == resumed.Packet.Revision);
        Assert.Equal(seen.World.Tick + 16, seen.World.BlessedUntil[Korea]);
        Assert.Equal(Bytes(resumed.World), Bytes(seen.World));
    }
}
