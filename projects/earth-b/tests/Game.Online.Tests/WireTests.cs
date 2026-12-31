using EarthB.Online;
using EarthB.Session;

namespace EarthB.Tests;

public sealed class WireTests
{
    [Fact]
    public void LiveSnapshotsPreserveAutonomousMigrationAndItsDestination()
    {
        var world = new Biosphere();
        for (var i = 0; i < 2400 && world.LastMigration == null; i++) world.Step();
        Assert.NotNull(world.LastMigration);
        var copy = Wire.Restore(Wire.Snapshot(world));
        Assert.Equal(world.LastMigration, copy.LastMigration);
        Assert.Equal(world.Tick, copy.Tick);
        Assert.Equal(world.Residents, copy.Residents);
        Assert.True(copy.Residents[world.LastMigration.Value.Destination] > 0);
    }

    [Fact]
    public void LateJoinSeesTheSameWinterAndThaw()
    {
        var world = new Biosphere();
        for (var i = 0; i < 308; i++) world.Step();
        Assert.True(world.WeatherAt(2413).SnowPack > .15f);
        var copy = Wire.Restore(Wire.Snapshot(world));
        for (var i = 0; i < Biosphere.Width * Biosphere.Height; ++i)
        {
            Assert.Equal(world.WeatherAt(i), copy.WeatherAt(i));
            Assert.Equal(world.EcologyAt(i), copy.EcologyAt(i));
        }
        for (var i = 0; i < 52; i++)
        {
            world.Step();
            copy.Step();
        }
        Assert.Equal(0, copy.WeatherAt(2413).SnowPack);
        Assert.Equal(Wire.Snapshot(world), Wire.Snapshot(copy));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void RejectPreEcologyPeersBeforeAcceptingInputsOrSharedState(byte version)
    {
        var request = Wire.Encode(new Request(1, RoomAction.Rain, 123));
        var packet = Wire.Encode(new ServerPacket(1, 1, 1, false, 1, true,
            [new Peer(1, -1)], [], Wire.Snapshot(new Biosphere())));
        request[0] = packet[0] = version;
        Assert.Throws<InvalidDataException>(() => Wire.ReadRequest(request));
        Assert.Throws<InvalidDataException>(() => Wire.ReadPacket(packet));
    }

    [Fact]
    public void IncompleteOrExcessiveSnapshotsCannotBeRestored()
    {
        var bytes = Wire.Snapshot(new Biosphere());
        Assert.Throws<InvalidDataException>(() => Wire.Restore(bytes[..(bytes.Length / 2)]));
        Assert.Throws<InvalidDataException>(() => Wire.Restore(Pad(bytes, Wire.PacketLimit + 1)));
    }

    [Fact]
    public void IncompleteOrExcessiveFramesAreRejectedBeforeUse()
    {
        var request = Wire.Encode(new Request(1, RoomAction.Rain, 123));
        var packet = Wire.Encode(new ServerPacket(1, 1, 1, false, 1, true,
            [new Peer(1, -1)], [], Wire.Snapshot(new Biosphere())));
        Assert.Throws<InvalidDataException>(() => Wire.ReadRequest(request[..^1]));
        Assert.Throws<InvalidDataException>(() => Wire.ReadRequest(Pad(request, Wire.RequestLimit + 1)));
        Assert.Throws<InvalidDataException>(() => Wire.ReadPacket(packet[..^1]));
        Assert.Throws<InvalidDataException>(() => Wire.ReadPacket(Pad(packet, Wire.PacketLimit + 1)));
    }

    // Whitespace leaves the JSON valid, so the size limit itself must reject the frame.
    private static byte[] Pad(byte[] source, int length)
    {
        var bytes = new byte[length];
        source.CopyTo(bytes, 0);
        bytes.AsSpan(source.Length).Fill((byte)' ');
        return bytes;
    }
}
