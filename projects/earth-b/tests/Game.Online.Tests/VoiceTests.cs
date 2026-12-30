using System.Net.WebSockets;
using EarthB.Online;
using EarthB.Session;

namespace EarthB.Tests;

public sealed class VoiceWireTests
{
    [Fact]
    public void MuLawKeepsSilenceAndTracksTheFullAmplitudeRange()
    {
        Assert.Equal(0xff, VoiceSample.Compress(0f));
        Assert.Equal(0f, VoiceSample.Expand(0xff));
        Assert.Equal(0f, VoiceSample.Expand(0x7f));
        var previous = -1f;
        for (var level = -1024; level <= 1024; level++)
        {
            var input = level / 1024f;
            var restored = VoiceSample.Expand(VoiceSample.Compress(input));
            Assert.InRange(restored, previous, 1f);
            Assert.InRange(MathF.Abs(input - restored), 0f, .02f);
            previous = restored;
        }
    }

    [Fact]
    public void VoiceFramesHaveOneFixedSizeAndCannotBeReadAsGameMessages()
    {
        Assert.Equal(320, Wire.VoiceSamples);
        var samples = new byte[320];
        new Random(23).NextBytes(samples);
        var data = Wire.Encode(new VoiceFrame(0, 1, samples));
        Assert.Equal(Wire.VoiceLimit, data.Length);
        Assert.True(Wire.IsVoice(data));
        var decoded = Wire.ReadVoice(data);
        Assert.Equal(0, decoded.PlayerId);
        Assert.Equal(1, decoded.Sequence);
        Assert.Equal(samples, decoded.Samples);
        Assert.Throws<InvalidDataException>(() => Wire.ReadVoice(data[..^1]));
        Assert.Throws<InvalidDataException>(() => Wire.ReadVoice([.. data, 0]));
        Assert.Throws<InvalidDataException>(() => Wire.ReadPacket(data));
        Assert.Throws<InvalidDataException>(() => Wire.ReadRequest(data));
        var command = Wire.Encode(new Request(1, RoomAction.Rain, 2300));
        Assert.False(Wire.IsVoice(command));
        Assert.Throws<InvalidDataException>(() => Wire.ReadVoice(command));
    }

    [Theory]
    [InlineData(0, 1, 319)]
    [InlineData(0, 1, 321)]
    [InlineData(-1, 1, 320)]
    [InlineData(0, 0, 320)]
    [InlineData(0, -1, 320)]
    public void InvalidIdentitiesSequencesAndSampleCountsAreRejected(int playerId, int sequence, int size)
    {
        var frame = new VoiceFrame(playerId, sequence, new byte[size]);
        Assert.Throws<InvalidDataException>(() => Wire.Encode(frame));
    }
}

public sealed partial class RoomTests
{
    [Fact]
    public async Task ThreePlayersHearBothOtherSpeakersAndNeverTheirOwnVoice()
    {
        await using var first = Join();
        var host = await Receive(first, state => state.Packet.Players.Length == 1);
        await using var second = Join();
        var guest = await Receive(second, state => state.Packet.Players.Length == 2);
        await using var third = Join();
        var observer = await Receive(third, state => state.Packet.Players.Length == 3);
        await Receive(first, state => state.Packet.Players.Length == 3);
        await Receive(second, state => state.Packet.Players.Length == 3);

        foreach (var (speaker, id, left, right) in new[]
        {
            (first, host.Packet.Self, second, third),
            (second, guest.Packet.Self, third, first),
            (third, observer.Packet.Self, first, second)
        })
        {
            var samples = AudioBlock(id);
            Assert.True(speaker.SendVoice(samples));
            Array.Clear(samples); // The capture device can reuse its buffer immediately.
            var heard = await Task.WhenAll(NextVoice(left), NextVoice(right));
            Assert.Equal(heard[0].Sequence, heard[1].Sequence);
            Assert.All(heard, frame =>
            {
                Assert.Equal(id, frame.PlayerId);
                Assert.True(frame.Sequence > 0);
                Assert.Equal(AudioBlock(id), frame.Samples);
            });
        }

        var marked = await Act(first, RoomAction.Presence, Korea);
        await Receive(second, state => state.Packet.Revision == marked.Packet.Revision);
        await Receive(third, state => state.Packet.Revision == marked.Packet.Revision);
        Assert.False(first.TryReadVoice(out _));
        Assert.False(second.TryReadVoice(out _));
        Assert.False(third.TryReadVoice(out _));
    }

    [Fact]
    public async Task SpeakingDoesNotConsumeTheGameCommandBudgetOrStopTheClock()
    {
        await using var speaker = new PlanetClient(endpoint, invite);
        Assert.False(speaker.SendVoice(AudioBlock(1)));
        speaker.Start();
        await Receive(speaker, state => state.Packet.Players.Length == 1);
        var start = await Act(speaker, RoomAction.Speed, 4);
        await using var listener = Join();
        await Receive(listener, state => state.Packet.Players.Length == 2);
        Assert.False(speaker.SendVoice(new byte[319]));
        Assert.False(speaker.SendVoice(new byte[321]));

        var sequence = 0;
        for (var i = 0; i < 15; i++)
        {
            var block = AudioBlock(i);
            Assert.True(speaker.SendVoice(block));
            var frame = await NextVoice(listener);
            Assert.Equal(block, frame.Samples);
            Assert.True(frame.Sequence > sequence);
            sequence = frame.Sequence;
            await Task.Delay(20, deadline.Token);
        }
        var rain = await Act(speaker, RoomAction.Rain, Korea);
        var shared = await Receive(listener, state => state.Packet.Revision == rain.Packet.Revision);
        Assert.True(shared.World.Tick > start.World.Tick);
        Assert.Equal(shared.World.Tick + 16, shared.World.BlessedUntil[Korea]);
        Assert.Equal(Bytes(rain.World), Bytes(shared.World));
    }

    [Fact]
    public async Task ServerSkipsRepeatedAndOlderVoiceFramesAndNeverRelaysBackToTheirSource()
    {
        await using var listener = Join();
        var first = await Receive(listener, state => state.Packet.Players.Length == 1);
        await Act(listener, RoomAction.Pause, 1);
        using var sender = new ClientWebSocket();
        sender.Options.SetRequestHeader("Authorization", "Bearer " + invite);
        await sender.ConnectAsync(endpoint, deadline.Token);
        await Receive(listener, state => state.Packet.Players.Length == 2);

        foreach (var sequence in new[] { 5, 5, 4, 6 })
        {
            var encoded = Wire.Encode(new VoiceFrame(0, sequence, AudioBlock(sequence)));
            await Wire.SendAsync(sender, encoded, deadline.Token);
        }
        Assert.Equal(5, (await NextVoice(listener)).Sequence);
        Assert.Equal(6, (await NextVoice(listener)).Sequence);

        // Read the actual socket so that client-side filtering cannot hide a server echo.
        Assert.True(listener.SendVoice(AudioBlock(7)));
        byte[]? packet;
        do
        {
            packet = await Wire.ReceiveAsync(sender, Wire.PacketLimit, deadline.Token);
            Assert.NotNull(packet);
        } while (!Wire.IsVoice(packet));
        var heard = Wire.ReadVoice(packet);
        Assert.Equal(first.Packet.Self, heard.PlayerId);
        Assert.Equal(AudioBlock(7), heard.Samples);
    }

    [Fact]
    public async Task AClientCannotSpeakUsingAnotherPlayersIdentity()
    {
        await using var host = Join();
        var first = await Receive(host, state => state.Packet.Players.Length == 1);
        await using var listener = Join();
        await Receive(listener, state => state.Packet.Players.Length == 2);
        using var sender = new ClientWebSocket();
        sender.Options.SetRequestHeader("Authorization", "Bearer " + invite);
        await sender.ConnectAsync(endpoint, deadline.Token);
        await Receive(listener, state => state.Packet.Players.Length == 3);
        var claimed = new VoiceFrame(first.Packet.Self, 1, AudioBlock(5));
        await Wire.SendAsync(sender, Wire.Encode(claimed), deadline.Token);
        await Receive(listener, state => state.Packet.Players.Length == 2);
        Assert.False(listener.TryReadVoice(out _));
        Assert.True(host.SendVoice(AudioBlock(6)));
        var actual = await NextVoice(listener);
        Assert.Equal(first.Packet.Self, actual.PlayerId);
        Assert.Equal(AudioBlock(6), actual.Samples);
    }

    [Fact]
    public async Task VoiceIsAbsentFromSnapshotsAndSavesAndIsNotReplayedAfterRestart()
    {
        var samples = AudioBlock(42);
        await using (var speaker = Join())
        {
            await Receive(speaker, state => state.Packet.Players.Length == 1);
            await Act(speaker, RoomAction.Pause, 1);
            await using var listener = Join();
            await Receive(listener, state => state.Packet.Players.Length == 2);
            var saved = await Act(speaker, RoomAction.Village, Korea);
            var originalFile = await File.ReadAllBytesAsync(SavePath, deadline.Token);
            Assert.True(speaker.SendVoice(samples));
            Assert.Equal(samples, (await NextVoice(listener)).Samples);
            var after = await Act(listener, RoomAction.Presence, Korea);
            Assert.Equal(saved.Packet.Snapshot, after.Packet.Snapshot);
            await StopAsync();
            Assert.Equal(originalFile, await File.ReadAllBytesAsync(SavePath, deadline.Token));
            Assert.Equal(Bytes(saved.World), Bytes(new PlanetSlot(SavePath).Open()));
        }
        await StartAsync(0);
        await using var returned = Join();
        var restored = await Receive(returned, state => state.Packet.Players.Length == 1);
        Assert.Equal(Korea, restored.World.PreferredSite);
        await using var newcomer = Join();
        await Receive(newcomer, state => state.Packet.Players.Length == 2);
        Assert.True(newcomer.SendVoice(AudioBlock(43)));
        Assert.Equal(AudioBlock(43), (await NextVoice(returned)).Samples);
        Assert.False(newcomer.TryReadVoice(out _));
    }

    private async Task<VoiceFrame> NextVoice(PlanetClient listener)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(deadline.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        while (true)
        {
            if (listener.TryReadVoice(out var frame)) return frame;
            Assert.Equal(LinkState.Online, listener.State);
            await Task.Delay(2, timeout.Token);
        }
    }

    // Synthetic encoded samples keep these transport tests independent of microphones and speakers.
    private static byte[] AudioBlock(int seed)
    {
        var samples = new byte[Wire.VoiceSamples];
        new Random(seed).NextBytes(samples);
        return samples;
    }
}
