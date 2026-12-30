using System.Security.Cryptography;
using EarthB.Session;

namespace EarthB.Tests;

public sealed class PlanetSlotTests : IDisposable
{
    private readonly string directory = Directory.CreateTempSubdirectory("earth-b-planet-").FullName;
    private string Pathname => Path.Combine(directory, "planet.eb");

    [Fact]
    public void OnlyTheOpenedPlanetCanSaveAndResumeItsExactState()
    {
        var otherSlot = Path.Combine(directory, "world.eb");
        File.WriteAllBytes(otherSlot, [1, 2, 3]);
        var slot = new PlanetSlot(Pathname);
        Assert.False(slot.Save(new Biosphere(9)));
        var world = slot.Open(19);
        Assert.False(slot.Save(new Biosphere(19)));
        Assert.False(File.Exists(Pathname));
        for (var i = 0; i < 128; i++) world.Step();
        Assert.True(slot.Save(world));
        var loaded = slot.Open(7);
        Assert.False(slot.Recovered);
        Assert.False(slot.Save(world));
        Assert.Equal(19, loaded.Seed);
        Assert.Equal(128, loaded.Tick);
        loaded.Step();
        world.Step();
        Assert.Equal(Snapshot(world), Snapshot(loaded));
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(otherSlot));
        Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SimultaneousWritersCannotBothClaimAnEmptyOrExistingSlot(bool existing)
    {
        if (existing)
        {
            var first = new PlanetSlot(Pathname);
            Assert.True(first.Save(first.Open()));
        }
        var sessions = new[] { new PlanetSlot(Pathname), new PlanetSlot(Pathname) };
        var planets = sessions.Select((slot, i) => slot.Open(i + 10)).ToArray();
        planets[0].Step();
        using var start = new Barrier(2);
        var writes = sessions.Select((slot, i) => Task.Run(() =>
        {
            start.SignalAndWait(TimeSpan.FromSeconds(5));
            return slot.Save(planets[i]);
        })).ToArray();
        var results = await Task.WhenAll(writes);
        Assert.Single(results, saved => saved);
        var winner = Array.IndexOf(results, true);
        Assert.Equal(Snapshot(planets[winner]), Snapshot(new PlanetSlot(Pathname).Open()));
        Assert.False(sessions[1 - winner].Save(planets[1 - winner]));
        Assert.Empty(Directory.GetFiles(directory, "*.tmp"));
    }

    [Fact]
    public void EvenAnIdenticalRewriteByAnotherWindowInvalidatesTheFirstWriter()
    {
        var slot = new PlanetSlot(Pathname);
        var world = slot.Open();
        Assert.True(slot.Save(world));
        var other = new PlanetSlot(Pathname);
        Assert.True(other.Save(other.Open()));
        world.Step();
        Assert.False(slot.Save(world));
        Assert.Equal(0, new PlanetSlot(Pathname).Open().Tick);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecoveringDoesNotRotateDamagedBytesOverTheOnlyGoodBackup(bool missing)
    {
        var slot = new PlanetSlot(Pathname);
        var world = slot.Open(14);
        world.Step();
        Assert.True(slot.Save(world));
        var good = File.ReadAllBytes(Pathname);
        world.Step();
        Assert.True(slot.Save(world));
        var damaged = File.ReadAllBytes(Pathname)[..^7];
        if (missing) File.Delete(Pathname);
        else File.WriteAllBytes(Pathname, damaged);
        var recovered = slot.Open();
        Assert.True(slot.Recovered);
        Assert.Equal(1, recovered.Tick);
        recovered.Step();
        recovered.Step();
        Assert.True(slot.Save(recovered));
        Assert.Equal(good, File.ReadAllBytes(Pathname + ".bak"));
        Assert.Equal(3, new PlanetSlot(Pathname).Open().Tick);
        if (!missing)
            Assert.Contains(Directory.GetFiles(directory), file => File.ReadAllBytes(file).SequenceEqual(damaged));
    }

    [Fact]
    public void OpeningAnUnsupportedVersionDisablesThePreviousWriteClaimEvenWithABackup()
    {
        var slot = new PlanetSlot(Pathname);
        var world = slot.Open();
        Assert.True(slot.Save(world));
        Assert.True(slot.Save(world));
        var bytes = File.ReadAllBytes(Pathname);
        BitConverter.GetBytes(999).CopyTo(bytes, 4);
        SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32)).CopyTo(bytes, bytes.Length - 32);
        File.WriteAllBytes(Pathname, bytes);
        Assert.Throws<InvalidDataException>(() => slot.Open());
        Assert.False(slot.Save(world));
        Assert.Equal(bytes, File.ReadAllBytes(Pathname));
    }

    [Fact]
    public void CorruptionWithNoBackupCannotBeOverwrittenByAnEarlierOrFailedOpen()
    {
        var slot = new PlanetSlot(Pathname);
        var world = slot.Open();
        Assert.True(slot.Save(world));
        var bytes = File.ReadAllBytes(Pathname);
        bytes[bytes.Length / 2] ^= 0x40;
        File.WriteAllBytes(Pathname, bytes);
        Assert.False(slot.Save(world));
        Assert.Throws<InvalidDataException>(() => slot.Open());
        Assert.False(slot.Save(world));
        Assert.Equal(bytes, File.ReadAllBytes(Pathname));
    }

    private static byte[] Snapshot(Biosphere planet)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        planet.Write(writer);
        return stream.ToArray();
    }

    public void Dispose() => Directory.Delete(directory, recursive: true);
}
