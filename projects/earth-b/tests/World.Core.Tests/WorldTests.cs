using EarthB.Core;

namespace EarthB.Tests;

public class WorldTests
{
    [Theory]
    [InlineData(true, true, 2)]
    [InlineData(false, true, 0)]
    [InlineData(true, false, 0)]
    public void ManualHarvestIsPossibleOnlyOnWetSoil(bool wet, bool growth, int harvests)
    {
        var world = World.Fixture(wet, growth);
        var log = new List<Fact>();
        for (var tick = 0; tick <= 29; tick++)
        {
            var result = world.Step((_, _) => tick switch
            {
                0 or 16 => Act.Drop,
                4 or 8 or 15 or 19 or 23 or 29 => Act.Eat,
                12 or 13 or 14 or 28 => Act.Pick,
                _ => Act.Wait
            });
            log.AddRange(result.Events);
            world.CheckLedger();
            if (tick == 0) Assert.Equal(Stage.Grain, world.Cells[0].Stage);
            if (tick == 2) Assert.Equal(harvests > 0 ? Stage.Sprout : Stage.Grain, world.Cells[0].Stage);
        }
        Assert.Equal(harvests, log.Count(x => x.Kind == EventKind.Mature));
        if (harvests == 0) return;
        Assert.Equal(new[] { 12, 28 }, log.Where(x => x.Kind == EventKind.Mature).Select(x => x.Tick));
        var first = log.First(x => x.Kind == EventKind.Mature);
        Assert.Equal(first.Product, log.Single(x => x.Tick == 16 && x.Kind == EventKind.Drop).Grain);
        Assert.Equal(log.Last(x => x.Kind == EventKind.Mature).Product,
            log.Single(x => x.Tick == 29 && x.Kind == EventKind.Eat).Grain);
    }

    [Fact]
    public void EarlyPickupCancelsGrowth()
    {
        var world = World.Fixture(true);
        world.Step((_, _) => Act.Drop);
        Assert.True(world.Step((_, _) => Act.Pick).Actions[0].Success);
        for (var tick = 2; tick < 20; tick++) Assert.Empty(world.Step((_, _) => Act.Wait).Events);
        world.CheckLedger();
    }
}
