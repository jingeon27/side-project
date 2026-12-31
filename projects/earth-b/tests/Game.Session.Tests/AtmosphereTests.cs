using EarthB.Session;

namespace EarthB.Tests;

public sealed class AtmosphereTests
{
    private const int Korea = 18 * Biosphere.Width + 109;
    private const int Cells = Biosphere.Width * Biosphere.Height;
    private const int Year = Biosphere.TicksPerDay * 72;

    [Fact]
    public void HemispheresReverseTheirSeasonsWhileTheEquatorStaysWarm()
    {
        const int south = 45 * Biosphere.Width + 109;
        const int equator = 32 * Biosphere.Width + 12;
        var earth = new Biosphere();
        var summer = earth.WeatherAt(Korea);
        var winter = earth.WeatherAt(south);
        Assert.Equal(SkyKind.Clear, summer.Kind);
        Assert.InRange(summer.Temperature, 20, 34);
        Assert.True(earth.WeatherAt(equator).Temperature > 20);
        AdvanceTo(earth, Year / 2);
        Assert.True(earth.WeatherAt(Korea).Temperature < summer.Temperature - 15);
        Assert.True(earth.WeatherAt(south).Temperature > winter.Temperature + 8);
        Assert.True(earth.WeatherAt(equator).Temperature > 20);
        AdvanceTo(earth, Year);
        Assert.InRange(earth.WeatherAt(Korea).Temperature, summer.Temperature - 4, summer.Temperature + 4);
        Assert.Throws<ArgumentOutOfRangeException>(() => earth.WeatherAt(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => earth.WeatherAt(Cells));
    }

    [Fact]
    public void PressureFrontMovesEastAcrossTheDateLineAtMidLatitudes()
    {
        var earth = new Biosphere();
        const int width = Biosphere.Width;
        const int row = 18 * width;
        var previous = Enumerable.Range(row, width).Select(i => earth.WeatherAt(i).Pressure).ToArray();
        AdvanceTo(earth, 4);
        var east = 0f;
        var west = 0f;
        for (var x = 0; x < width; ++x)
        {
            east += Math.Abs(previous[x] - earth.WeatherAt(row + (x + 1) % width).Pressure);
            west += Math.Abs(previous[x] - earth.WeatherAt(row + (x + width - 1) % width).Pressure);
        }
        Assert.True(east < west);
    }

    [Fact]
    public void OceanAndLandHaveTheSameObservationContractAndDifferentSeedsMoveTheFronts()
    {
        var world = new Biosphere();
        Assert.NotEqual(world.WeatherAt(Korea).Pressure, new Biosphere(45).WeatherAt(Korea).Pressure);
        var kinds = new HashSet<SkyKind>();
        for (var i = 0; i < Cells; ++i)
        {
            var sky = world.WeatherAt(i);
            kinds.Add(sky.Kind);
            Assert.InRange(sky.Cover, 0, 1);
            Assert.InRange(sky.Fog, 0, 1);
            Assert.InRange(sky.SnowPack, 0, 1);
            Assert.InRange(sky.Precipitation, 0, 1);
            Assert.InRange(sky.Pressure, 970, 1050);
            Assert.True(float.IsFinite(sky.WindX) && float.IsFinite(sky.WindZ));
            if (world.Terrain.HeightAt(i) <= 0)
            {
                Assert.NotEqual(SkyKind.Dust, sky.Kind);
                Assert.Equal(0, sky.SnowPack);
            }
            Assert.Equal(sky.Kind is SkyKind.Rain or SkyKind.Storm or SkyKind.Snow or SkyKind.Blizzard,
                sky.Precipitation > 0);
        }
        Assert.True(kinds.SetEquals(Enum.GetValues<SkyKind>()));
    }

    [Fact]
    public void BlessedWaterFallsAsRainOrSnowAndThePackFeedsTheSpringThaw()
    {
        var earth = new Biosphere();
        Assert.True(earth.Apply(Blessing.Rain, Korea));
        Assert.Equal(1, earth.WeatherAt(Korea).Precipitation);
        Assert.Equal(SkyKind.Rain, earth.WeatherAt(Korea).Kind);
        var cold = Enumerable.Range(Cells / 2, Cells / 2).First(i => earth.Terrain.Habitable(i) &&
            earth.WeatherAt(i).Temperature is > -15 and < -8);
        var before = earth.WeatherAt(cold).SnowPack;
        var frozenSoil = earth.Moisture[cold];
        Assert.True(earth.Apply(Blessing.Rain, cold));
        Assert.Equal(1, earth.WeatherAt(cold).Precipitation);
        Assert.Equal(frozenSoil, earth.Moisture[cold]);
        Assert.True(earth.WeatherAt(cold).Kind is SkyKind.Snow or SkyKind.Blizzard);
        AdvanceTo(earth, 8);
        Assert.True(earth.WeatherAt(cold).SnowPack > before);
        var stored = earth.WeatherAt(cold).SnowPack;
        var wateredByMelt = false;
        while (earth.Tick < Year / 2)
        {
            var packed = earth.WeatherAt(cold).SnowPack;
            var moisture = earth.Moisture[cold];
            earth.Step();
            var sky = earth.WeatherAt(cold);
            // Without melt or precipitation, soil water changes by at most three points.
            if (sky.SnowPack < packed && sky.Precipitation == 0 && earth.Moisture[cold] > moisture + 3)
                wateredByMelt = true;
        }
        Assert.True(wateredByMelt);
        Assert.True(earth.WeatherAt(cold).SnowPack < stored);
    }

    [Fact]
    public void VersionTwoRebuildsClimateAndVersionThreePreservesThePhysicalSnowPack()
    {
        var earth = new Biosphere();
        AdvanceTo(earth, 554);
        var bytes = Save(earth);
        Assert.Equal(4, BitConverter.ToInt32(bytes));
        var copy = Read(bytes);
        Assert.Equal(bytes, Save(copy));
        for (var i = 0; i < Cells; ++i) Assert.Equal(earth.WeatherAt(i), copy.WeatherAt(i));
        AdvanceTo(earth, 820);
        AdvanceTo(copy, 820);
        Assert.Equal(Save(earth), Save(copy));

        const int baseLength = 12 + 16 * Cells + 24;
        var settled = Read(bytes);
        var v2 = bytes[..(baseLength + sizeof(int) * settled.Villages)];
        v2[0] = 2;
        var earlier = Read(v2);
        Assert.Equal(settled.Population, earlier.Population);
        Assert.Equal(settled.Moisture, earlier.Moisture);
        Assert.Equal(settled.Town, earlier.Town);
        Assert.Equal(settled.WeatherAt(Korea).Temperature, earlier.WeatherAt(Korea).Temperature);
        Assert.Equal(Save(earlier), Save(Read(Save(earlier))));
        var v3 = bytes[..(v2.Length + Enumerable.Range(0, Cells).Count(i => settled.Terrain.HeightAt(i) > 0))];
        v3[0] = 3;
        var withSnow = Read(v3);
        Assert.Equal(settled.Population, withSnow.Population);
        Assert.Equal(settled.WeatherAt(Korea), withSnow.WeatherAt(Korea));
        Assert.True(withSnow.EcologyAt(Korea).Oxygen > 0);
        v3[^1] = 101;
        Assert.Throws<InvalidDataException>(() => Read(v3));
        bytes[^1] = 101;
        Assert.Throws<InvalidDataException>(() => Read(bytes));
    }

    [Fact]
    public void FirstAutonomousBandUsesFreshwaterAndCanStillSendFamiliesToNewLand()
    {
        var earth = new Biosphere();
        AdvanceTo(earth, 88);
        Assert.Equal(Settlement.Camp, earth.Epoch);
        var site = earth.Camp;
        Assert.True(Hydrography.Freshwater(site) > 0);
        AdvanceTo(earth, 152);
        Assert.Equal(Settlement.Hamlet, earth.CultureAt(site));
        AdvanceTo(earth, 250);
        Assert.Equal(Settlement.Farming, earth.CultureAt(site));
        AdvanceTo(earth, 472);
        Assert.Equal(Settlement.Village, earth.CultureAt(site));
        AdvanceTo(earth, 554);
        Assert.NotNull(earth.LastMigration);
        Assert.Equal(site, earth.LastMigration.Value.Origin);
        Assert.Equal(2, earth.Villages);
    }

    private static void AdvanceTo(Biosphere earth, int tick)
    {
        while (earth.Tick < tick) earth.Step();
    }

    private static byte[] Save(Biosphere earth)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        earth.Write(writer);
        return stream.ToArray();
    }

    private static Biosphere Read(byte[] bytes)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes));
        return Biosphere.Read(reader);
    }
}
