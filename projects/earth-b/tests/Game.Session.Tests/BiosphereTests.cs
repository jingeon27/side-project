using EarthB.Session;

namespace EarthB.Tests;

public sealed class BiosphereTests
{
    private static readonly int[] Cells = Enumerable.Range(0, Biosphere.Width * Biosphere.Height).ToArray();

    [Theory]
    [InlineData(7)]
    [InlineData(17)]
    [InlineData(-12)]
    [InlineData(1024)]
    public void AWorldWithoutHumansSupportsAForagingBandBeforeAnyoneFarmsOrBuilds(int seed)
    {
        var world = new Biosphere(seed);
        var forest = world.Forest.ToArray();
        Assert.True(world.Trees > 0);
        Assert.Equal(Settlement.Wilderness, world.Epoch);
        Assert.Equal(-1, world.FocusSite);
        Assert.Equal(0, world.Population);
        Assert.Equal(0, world.Villages);
        Assert.DoesNotContain(true, world.Farms);
        Assert.All(world.Residents, count => Assert.Equal(0, count));
        Advance(world, 64);
        Assert.Equal(0, world.Population);
        Assert.NotEqual(forest, world.Forest);
        Assert.InRange(world.WildProgress, 1, 99);
        Assert.Contains(Cells, i => world.RainUntil[i] > world.Tick && world.BlessedUntil[i] == 0);
        Verify(world);

        Until(world, Settlement.Camp);
        Assert.InRange(world.Camp % Biosphere.Width, 74, 79);
        Assert.InRange(world.Camp / Biosphere.Width, 27, 35);
        Assert.Equal(Biosphere.Pioneers, world.Population);
        Assert.Equal(0, world.Villages);
        Assert.DoesNotContain(true, world.Farms);
        Verify(world);
        Advance(world, 3 * Biosphere.TicksPerDay);
        Assert.InRange(world.CampProgress, 1, 99);
        var restored = Load(Save(world));
        Assert.Equal(world.Camp, restored.Camp);
        Assert.Equal(world.CampProgress, restored.CampProgress);
        Until(world, Settlement.Hamlet);
        Until(restored, Settlement.Hamlet);
        Assert.Equal(Save(world), Save(restored));
        Assert.Equal(-1, world.Camp);
        Assert.Equal(Biosphere.Pioneers, world.Population);
        Assert.Equal(1, world.Villages);
        Assert.DoesNotContain(true, world.Farms);
        Assert.Equal(world.FirstVillage, world.FocusSite);
        Assert.Null(world.LastMigration);
        Verify(world);

        Until(world, Settlement.Farming);
        Advance(world, Biosphere.TicksPerDay);
        Assert.Contains(true, world.Farms);
        Until(world, Settlement.Village);
        Assert.True(world.Population > Biosphere.Pioneers);
        Advance(world, 1800);
        Assert.True(world.Villages > 1);
        Assert.Contains(Cells, i => forest[i] == 0 && world.Forest[i] >= 35);
        Verify(world);
    }

    private static void Until(Biosphere world, Settlement stage)
    {
        for (var i = 0; i < 1500 && world.Epoch != stage; i++) world.Step();
        Assert.Equal(stage, world.Epoch);
    }

    [Fact]
    public void MigrationLinksAnExistingCommunityToAnAutonomousSettlementOnlyForTheCurrentVisit()
    {
        var world = new Biosphere();
        Assert.Null(world.LastMigration);
        for (var i = 0; i < 2400 && world.LastMigration == null; i++) world.Step();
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
        var site = Cells.First(i => world.CanApply(Blessing.Village, i));
        Assert.True(world.Apply(Blessing.Village, site));
        Assert.Equal(0, world.Villages);
        Assert.Equal(0, world.Population);
        Assert.Equal(site, world.PreferredSite);
        Assert.False(world.Apply(Blessing.Village, site));
        Advance(world, 16);
        Assert.True(world.BlessedUntil[target] <= world.Tick);
        Verify(world);
    }

    [Fact]
    public void GuidanceChoosesACampWithoutMakingPeopleOrPrematureFields()
    {
        const int korea = 18 * Biosphere.Width + 109;
        var world = new Biosphere();
        Assert.True(world.Apply(Blessing.Village, korea));
        Assert.Equal(korea, Load(Save(world)).PreferredSite);
        Until(world, Settlement.Camp);
        Assert.Equal(korea, world.Camp);
        Assert.False(world.Apply(Blessing.Village, korea));
        Until(world, Settlement.Hamlet);
        Assert.Equal(korea, world.FirstVillage);
        Assert.False(world.CanApply(Blessing.Village, korea));
        Assert.False(world.CanApply(Blessing.Forest, korea));
        Assert.DoesNotContain(Cells, i => world.CanApply(Blessing.Village, i));
        Until(world, Settlement.Village);
        var site = Cells.First(i => world.CanApply(Blessing.Village, i));
        var before = world.Population;
        var towns = world.Villages;
        Assert.True(world.Apply(Blessing.Village, site));
        Assert.Equal(towns + 1, world.Villages);
        Assert.Equal(before, world.Population);
        Assert.Equal(Biosphere.Migrants, world.Residents[site]);
        Assert.Equal(Settlement.Hamlet, world.CultureAt(site));
        Assert.Equal(Save(world), Save(Load(Save(world))));
        Verify(world);
    }

    [Theory]
    [InlineData(5115)] // No habitable neighbours.
    [InlineData(4077)] // Only one possible field.
    public void AnIsolatedFirstCampRelocatesAndExpandsWithoutFurtherIntervention(int island)
    {
        var world = new Biosphere(7);
        Assert.True(world.Apply(Blessing.Village, island));
        Until(world, Settlement.Camp);
        Assert.Equal(island, world.Camp);
        Advance(world, 6 * Biosphere.TicksPerDay);
        Assert.Equal(island, world.Camp);
        Assert.True(world.CampProgress > 0);
        var restored = Load(Save(world));
        Advance(world, Biosphere.TicksPerDay);
        Advance(restored, Biosphere.TicksPerDay);
        Assert.Equal(Settlement.Camp, world.Epoch);
        Assert.NotEqual(island, world.Camp);
        Assert.Equal(Biosphere.Pioneers, world.Population);
        Assert.Equal(Save(world), Save(restored));

        for (var i = 0; i < 2400 && world.LastMigration == null; i++)
        {
            world.Step();
            restored.Step();
        }
        Assert.NotEqual(island, world.FirstVillage);
        Assert.NotNull(world.LastMigration);
        Assert.True(world.Villages > 1);
        Assert.Equal(world.LastMigration, restored.LastMigration);
        Assert.Equal(Save(world), Save(restored));
        Verify(world);
    }

    [Fact]
    public void RainAtADryProposedCampKeepsForagersFromMovingOn()
    {
        var dry = new Biosphere();
        var wet = new Biosphere();
        // Select a hot, dry site. A freezing camp now receives snow instead of liquid water.
        var site = Cells.Where(i => dry.CanApply(Blessing.Village, i) && dry.WeatherAt(i).Temperature > 24)
            .OrderBy(i => dry.Terrain.Fertility(i)).First();
        foreach (var world in new[] { dry, wet })
        {
            Assert.True(world.Apply(Blessing.Village, site));
            Until(world, Settlement.Camp);
            Assert.Equal(site, world.Camp);
        }
        Advance(dry, 6 * Biosphere.TicksPerDay);
        for (var day = 0; day < 6; day++)
        {
            Assert.True(wet.WeatherAt(site).Temperature > 0);
            Assert.True(wet.Apply(Blessing.Rain, site));
            Advance(wet, Biosphere.TicksPerDay);
        }
        Assert.True(wet.Moisture[site] > dry.Moisture[site]);
        Assert.NotEqual(site, dry.Camp);
        Assert.Equal(site, wet.Camp);
        Assert.True(wet.CampProgress > 0);
    }

    [Fact]
    public void VersionOneKeepsItsSettledWorldAndFutureStateCannotSpawnASecondBand()
    {
        var original = new Biosphere();
        Until(original, Settlement.Village);
        var bytes = Save(original);
        const int oldLength = 12 + 16 * Biosphere.Width * Biosphere.Height;
        var old = bytes[..oldLength];
        old[0] = 1;
        var restored = Load(old);
        Assert.Equal(Settlement.Village, restored.Epoch);
        Assert.Equal(original.Population, restored.Population);
        Assert.Equal(original.Town, restored.Town);
        Assert.Equal(original.Farms, restored.Farms);
        Advance(restored, 128);
        Assert.Equal(-1, restored.Camp);
        Assert.Equal(Save(restored), Save(Load(Save(restored))));
        BitConverter.GetBytes(original.FirstVillage).CopyTo(bytes, oldLength + 12);
        Assert.Throws<InvalidDataException>(() => Load(bytes));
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
            if (power == Blessing.Village && !Cells.Any(c => original.CanApply(power, c))) power = Blessing.Rain;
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
        Until(world, Settlement.Hamlet);
        var bytes = Save(world);
        Assert.Throws<EndOfStreamException>(() => Load(bytes[..^1]));
        const int header = 12, cellSize = 16;
        var town = Cells.First(i => world.Town[i] != 0);
        var start = header + town * cellSize;
        foreach (var (offset, value) in new[] { (header, 101), (start, 36), (start + 1, 0),
            (start + 3, 255), (start + 10, 1), (start + 15, 1) })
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
        Assert.Equal(world.Residents.Sum() + (world.Camp >= 0 ? Biosphere.Pioneers : 0), world.Population);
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
