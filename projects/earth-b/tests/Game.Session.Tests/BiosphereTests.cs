using EarthB.Session;

namespace EarthB.Tests;

public sealed class BiosphereTests
{
    private static readonly int[] Cells = Enumerable.Range(0, Biosphere.Width * Biosphere.Height).ToArray();

    [Fact]
    public void APopulatedPlanetKeepsChangingWithoutIntervention()
    {
        var world = new Biosphere();
        var land = Cells.Where(world.Terrain.Habitable).ToArray();
        Assert.Equal(7, world.Seed);
        Assert.InRange(world.Villages, 30, 70);
        var eastAsia = land.Where(i => Math.Abs(i % Biosphere.Width - 109) <= 10 &&
            Math.Abs(i / Biosphere.Width - 19) <= 8).ToArray();
        Assert.Contains(eastAsia, i => world.Town[i] > 0);
        Assert.Contains(eastAsia, i => world.Forest[i] >= 35);
        Assert.Contains(eastAsia, i => world.Forest[i] == 0 && world.CanApply(Blessing.Forest, i));
        Assert.InRange(world.Trees, land.Length / 6, land.Length * 2 / 3);
        Assert.Contains(true, world.Farms);
        Assert.True(world.Town.Distinct().Count() >= 4);
        Verify(world);

        var population = world.Population;
        var villages = world.Villages;
        var forests = world.Forest.ToArray();
        var fields = world.Farms.ToArray();
        Advance(world, 8);
        Assert.True(world.Population > population);
        Assert.Contains(Cells, i => world.RainUntil[i] > world.Tick && world.BlessedUntil[i] == 0);
        Assert.NotEqual(fields, world.Farms);
        Advance(world, 120);
        Assert.Contains(land, i => forests[i] == 0 && world.Forest[i] >= 35);
        Assert.True(world.Villages > villages);
        Assert.Contains((byte)4, world.Town);
        Verify(world);

        Advance(world, 1600);
        var later = (world.Trees, world.Population);
        Advance(world, 96);
        Assert.NotEqual(later, (world.Trees, world.Population));
        Verify(world);
    }

    [Fact]
    public void MigrationLinksAnExistingCommunityToAnAutonomousSettlementOnlyForTheCurrentVisit()
    {
        var world = new Biosphere();
        Assert.Null(world.LastMigration);
        for (var i = 0; i < 128 && world.LastMigration == null; i++) world.Step();
        Assert.NotNull(world.LastMigration);
        var trip = world.LastMigration.Value;
        Assert.Equal(world.Tick, trip.Tick);
        Assert.NotEqual(trip.Origin, trip.Destination);
        Assert.True(world.Town[trip.Origin] > 0);
        Assert.True(world.Town[trip.Destination] > 0);
        var copy = Load(Save(world));
        Assert.Null(copy.LastMigration);
        Assert.Equal(world.Residents[trip.Destination], copy.Residents[trip.Destination]);
        Assert.True(copy.Apply(Blessing.Village, Cells.First(i => copy.CanApply(Blessing.Village, i))));
        Assert.Null(copy.LastMigration);
    }

    [Fact]
    public void CommandsTargetHabitableGroundAndCanBeRepeatedOnTheSamePlanet()
    {
        var world = new Biosphere(97);
        var invalid = new[] { -1, Cells.Length, Cells.First(i => world.Terrain.HeightAt(i) < 0),
            Cells.First(i => world.Terrain.HeightAt(i) > .63f) };
        var before = Save(world);
        foreach (var power in Enum.GetValues<Blessing>())
            foreach (var cell in invalid)
            {
                Assert.False(world.CanApply(power, cell));
                Assert.False(world.Apply(power, cell));
            }
        Assert.False(world.Apply((Blessing)99, Cells.First(world.Terrain.Habitable)));
        Assert.Equal(before, Save(world));

        var target = Cells.First(i => world.Terrain.Habitable(i) && !world.Farms[i] &&
            world.Forest[i] == 0 && world.Town[i] == 0 && world.Moisture[i] < 70);
        var trees = world.Trees;
        Assert.True(world.Apply(Blessing.Forest, target));
        Assert.True(world.Trees > trees);
        Assert.Equal(100, world.Forest[target]);
        Assert.True(world.Apply(Blessing.Rain, target));
        Assert.Equal(16, world.BlessedUntil[target]);
        Assert.True(world.Moisture[target] > 70);
        Assert.All(Cells.Where(i => world.BlessedUntil[i] > 0), i =>
        {
            var dx = Math.Abs(i % Biosphere.Width - target % Biosphere.Width);
            dx = Math.Min(dx, Biosphere.Width - dx);
            var dy = i / Biosphere.Width - target / Biosphere.Width;
            Assert.True(dx * dx + dy * dy <= 9);
        });
        Advance(world, 8);
        Assert.True(world.Apply(Blessing.Rain, target));
        Assert.Equal(24, world.RainUntil[target]);
        Assert.Equal(24, world.BlessedUntil[target]);
        var town = Cells.First(i => world.CanApply(Blessing.Village, i));
        var count = world.Villages;
        Assert.True(world.Apply(Blessing.Village, town));
        Assert.Equal(count + 1, world.Villages);
        Assert.True(world.Residents[town] > 0);
        Assert.False(world.Apply(Blessing.Village, town));
        Assert.False(world.Apply(Blessing.Forest, town));
        Assert.True(world.Apply(Blessing.Village, Cells.First(i => world.CanApply(Blessing.Village, i))));
        Advance(world, 16);
        Assert.True(world.BlessedUntil[target] <= world.Tick);
        Verify(world);
    }

    [Fact]
    public void RainImprovesWaterSupplyAndPopulationAtADrySettlement()
    {
        var dry = new Biosphere();
        var wet = new Biosphere();
        var site = Cells.Where(i => dry.CanApply(Blessing.Village, i))
            .OrderBy(i => dry.Moisture[i]).First();
        Assert.True(dry.Apply(Blessing.Village, site));
        Assert.True(wet.Apply(Blessing.Village, site));
        Assert.Equal(dry.Residents[site], wet.Residents[site]);

        for (var day = 0; day < 8; day++)
        {
            Assert.True(wet.Apply(Blessing.Rain, site));
            Advance(wet, Biosphere.TicksPerDay);
            Advance(dry, Biosphere.TicksPerDay);
        }

        Assert.True(wet.Moisture[site] > dry.Moisture[site]);
        Assert.True(wet.Residents[site] > dry.Residents[site]);
        Assert.Contains(Cells, i => wet.Farms[i] && wet.BlessedUntil[i] > wet.Tick &&
            (!dry.Farms[i] || wet.Moisture[i] > dry.Moisture[i]));
    }

    [Fact]
    public void RestoringMidStormReproducesWeatherSettlementsAndFurtherCommands()
    {
        var original = new Biosphere(-12);
        Advance(original, 77);
        Assert.True(original.Apply(Blessing.Rain, Cells.First(original.Terrain.Habitable)));
        var bytes = Save(original);
        var restored = Load(bytes);
        Assert.Equal(bytes, Save(restored));
        for (var day = 0; day < 60; day++)
        {
            var power = (Blessing)(day % 3);
            var target = Cells.Last(i => original.CanApply(power, i));
            Assert.True(original.Apply(power, target));
            Assert.True(restored.Apply(power, target));
            Advance(original, 8);
            Advance(restored, 8);
            Assert.Equal(Save(original), Save(restored));
        }
        Verify(restored);
    }

    [Fact]
    public void TruncatedIncompatibleAndImpossibleSnapshotsAreRejected()
    {
        var world = new Biosphere();
        var bytes = Save(world);
        Assert.Throws<EndOfStreamException>(() => Load(bytes[..^1]));
        const int header = 12, cellSize = 16;
        var town = Cells.First(i => world.Town[i] != 0);
        var start = header + town * cellSize;
        foreach (var (offset, value) in new[] { (header, 101), (start, 36), (start + 1, 0),
            (start + 3, 17), (start + 7, 1), (start + 15, 1) })
        {
            var invalid = bytes.ToArray();
            invalid[offset] = (byte)value;
            Assert.Throws<InvalidDataException>(() => Load(invalid));
        }
        bytes[0]++;
        Assert.Throws<NotSupportedException>(() => Load(bytes));
    }

    private static void Verify(Biosphere world)
    {
        Assert.Equal(world.Forest.Count(v => v >= 35), world.Trees);
        Assert.Equal(world.Residents.Sum(), world.Population);
        Assert.Equal(world.Town.Count(v => v > 0), world.Villages);
        foreach (var i in Cells)
        {
            Assert.InRange((int)world.Forest[i], 0, 100);
            Assert.InRange((int)world.Moisture[i], 0, 100);
            Assert.InRange((int)world.Town[i], 0, 4);
            Assert.Equal(world.Town[i] > 0, world.Residents[i] > 0);
            if (world.Town[i] > 0 || world.Farms[i]) Assert.Equal(0, world.Forest[i]);
            if (world.Farms[i]) Assert.Equal(0, world.Town[i]);
            if (!world.Terrain.Habitable(i))
            {
                Assert.False(world.Farms[i]);
                Assert.Equal(0, world.Town[i] + world.Forest[i] + world.Moisture[i] + world.RainUntil[i]);
            }
        }
    }

    private static void Advance(Biosphere world, int ticks)
    {
        for (var i = 0; i < ticks; i++) world.Step();
    }

    private static byte[] Save(Biosphere world)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        world.Write(writer);
        return stream.ToArray();
    }

    private static Biosphere Load(byte[] bytes)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes));
        return Biosphere.Read(reader);
    }
}
