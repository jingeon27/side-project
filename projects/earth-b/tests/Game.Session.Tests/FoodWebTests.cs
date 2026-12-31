using EarthB.Session;

namespace EarthB.Tests;

public sealed class FoodWebTests
{
    private static FoodWeb Patch(int flowers = 40, int insects = 30, int grazers = 32, int hunters = 18,
        int litter = 40, int microbes = 30, int minerals = 35, int algae = 35, int plankton = 40, int fish = 35,
        int oxygen = 65) => new(53, flowers, insects, grazers, hunters, litter, microbes, minerals, algae, plankton, fish, oxygen);

    private static FoodWeb Day(FoodWeb patch) => patch.Next(false, 52, 75, 83, 16, 0, 5, 0, 3);

    [Fact]
    public void GrazingPredationAndPollinationPushBackOnOneAnother()
    {
        Assert.True(Day(Patch(grazers: 80)).Grass < Day(Patch(grazers: 0)).Grass);
        Assert.True(Day(Patch(hunters: 80)).Grazers < Day(Patch(hunters: 0)).Grazers);
        Assert.True(Day(Patch(grazers: 80)).Predators > Day(Patch(grazers: 0)).Predators);
        Assert.True(Day(Patch(flowers: 55)).Pollinators > Day(Patch(flowers: 0)).Pollinators);
        Assert.True(Day(Patch(insects: 70)).Flowers > Day(Patch(insects: 0)).Flowers);
    }

    [Fact]
    public void DecomposersRecycleLitterButAlsoDrawDownOxygen()
    {
        Assert.True(Day(Patch(litter: 75)).Bacteria > Day(Patch(litter: 3)).Bacteria);
        var low = Day(Patch(microbes: 5));
        var high = Day(Patch(microbes: 85));
        Assert.True(high.Litter < low.Litter);
        Assert.True(high.Nutrients > low.Nutrients);
        Assert.True(high.Oxygen < low.Oxygen);
        Assert.True(Day(Patch(oxygen: 10)).Fish < Day(Patch(oxygen: 80)).Fish);
    }

    [Fact]
    public void PlanktonFeedFishAndCanBeDepletedByThem()
    {
        Assert.True(Day(Patch(minerals: 80)).Algae > Day(Patch(minerals: 0)).Algae);
        Assert.True(Day(Patch(algae: 70)).Plankton > Day(Patch(algae: 5)).Plankton);
        Assert.True(Day(Patch(plankton: 75)).Algae < Day(Patch(plankton: 0)).Algae);
        Assert.True(Day(Patch(plankton: 75)).Fish > Day(Patch(plankton: 0)).Fish);
        Assert.True(Day(Patch(fish: 90)).Plankton < Day(Patch(fish: 5)).Plankton);
    }

    [Fact]
    public void RotAndFishLossFeedBackIntoTheNextDay()
    {
        var patch = Patch();
        var autumn = patch.Next(false, 52, 75, 83, 16, 0, 5, 0, 3, leafFall: 7);
        Assert.Equal(Day(patch).Litter + 7, autumn.Litter);
        Assert.True(Day(autumn).Bacteria > Day(Day(patch)).Bacteria);
        Assert.True(Day(Patch(oxygen: 12)).Litter > Day(Patch(oxygen: 80)).Litter);
    }

    [Fact]
    public void RiverOutletsTransferLitterIntoTheOceanWithoutFlowingUphill()
    {
        var planet = new Biosphere();
        var cells = Enumerable.Range(0, Biosphere.Width * Biosphere.Height).ToArray();
        var outlets = new List<int>();
        foreach (var cell in cells)
        {
            var next = Biosphere.Downstream(cell);
            if (next < 0) continue;
            Assert.True(planet.Terrain.Habitable(cell));
            Assert.True(planet.Terrain.HeightAt(next) < planet.Terrain.HeightAt(cell));
            Assert.InRange(Math.Abs(next / Biosphere.Width - cell / Biosphere.Width), 0, 1);
            var dx = Math.Abs(next % Biosphere.Width - cell % Biosphere.Width);
            Assert.True(dx <= 1 || dx == Biosphere.Width - 1);
            if (planet.Terrain.HeightAt(next) <= 0 && Hydrography.Freshwater(cell) > .2f)
            {
                outlets.Add(next);
                Assert.True(planet.Apply(Blessing.Rain, cell));
            }
        }
        var control = new Biosphere();
        Assert.NotEmpty(outlets);
        for (var tick = 1; tick < Biosphere.TicksPerDay; ++tick) { planet.Step(); control.Step(); }
        Assert.All(outlets, i => Assert.Equal(control.EcologyAt(i), planet.EcologyAt(i)));
        planet.Step();
        control.Step();
        Assert.Contains(outlets, i => planet.EcologyAt(i).Litter > control.EcologyAt(i).Litter &&
            planet.EcologyAt(i).Nutrients > control.EcologyAt(i).Nutrients);
        for (var tick = 0; tick < 32; ++tick) { planet.Step(); control.Step(); }
        Assert.Contains(outlets, i => planet.EcologyAt(i).Bacteria > control.EcologyAt(i).Bacteria &&
            planet.EcologyAt(i).Oxygen < control.EcologyAt(i).Oxygen);
    }

    [Fact]
    public void RainPropagatesThroughTheFoodWebAndAnOceanHasNoLandAnimals()
    {
        var control = new Biosphere();
        var wet = new Biosphere();
        var cells = Enumerable.Range(0, Biosphere.Width * Biosphere.Height);
        var dry = cells.Where(i => wet.Terrain.Habitable(i) && wet.Moisture[i] < 42 && wet.WeatherAt(i).Temperature > 17).Take(20).ToArray();
        var ocean = cells.First(i => wet.Terrain.HeightAt(i) < -.2);
        var initial = control.EcologyAt(ocean);
        foreach (var i in dry) Assert.True(wet.Apply(Blessing.Rain, i));
        for (var day = 0; day < 5; day++)
        {
            for (var i = 0; i < Biosphere.TicksPerDay; ++i) { wet.Step(); control.Step(); }
            var sea = wet.EcologyAt(ocean);
            Assert.Equal(0, sea.Grass + sea.Flowers + sea.Pollinators + sea.Grazers + sea.Predators);
            Assert.True(sea.Fish > 0 && sea.Plankton > 0);
            Assert.Equal(control.EcologyAt(ocean), sea);
        }
        Assert.NotEqual(initial, wet.EcologyAt(ocean));
        Assert.True(dry.Sum(i => wet.EcologyAt(i).Grass) > dry.Sum(i => control.EcologyAt(i).Grass));
        Assert.True(dry.Sum(i => wet.EcologyAt(i).Flowers) > dry.Sum(i => control.EcologyAt(i).Flowers));
        Assert.Contains(dry, i => wet.EcologyAt(i).Algae != control.EcologyAt(i).Algae);
        Assert.Throws<ArgumentOutOfRangeException>(() => wet.EcologyAt(-1));
    }
}
