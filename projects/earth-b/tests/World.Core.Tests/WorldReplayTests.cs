using EarthB.Core;

namespace EarthB.Tests;

public class WorldReplayTests
{
    private static byte[] Snapshot(World world)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        world.Write(writer);
        return stream.ToArray();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    [InlineData(100)]
    public void ChangingDecisionOrderPreservesEveryActionEventAndId(int population)
    {
        var a = new World(71, population, 3);
        var b = new World(71, population, 3);
        Assert.Equal(2 * population, a.Cells.Count(c => c.Stage == Stage.Grain && !c.Wet));
        for (var tick = 0; tick < 256; tick++)
        {
            Act Choose(int id, Observation observation)
            {
                Assert.InRange(observation.State, 0, 11999);
                var picks = Enum.GetValues<Act>().Where(observation.Allows).ToArray();
                return picks[Draw.At(71, 3, tick, id, 10) % picks.Length];
            }
            var normal = a.Step(Choose);
            var reversed = b.Step(Choose, reverse: true);
            Assert.Equal(normal.Events, reversed.Events);
            Assert.Equal(normal.Actions, reversed.Actions);
            Assert.Equal(population, normal.Actions.Length);
            Assert.Equal(Snapshot(a), Snapshot(b));
            a.CheckLedger();
            if (tick == 31) b = World.Read(new BinaryReader(new MemoryStream(Snapshot(b))));
        }
    }

    [Fact]
    public void FivePeopleCompeteForThreeDistinctGrainsAndCannotReuseTheCell()
    {
        var world = World.Fixture(true, population: 6);
        var start = world.Step((_, _) => Act.Drop);
        Assert.Single(start.Actions, a => a.Success);
        Assert.All(start.Actions, a => Assert.Equal(-0.01f, a.Reward));
        for (var i = 1; i < 12; i++) world.Step((_, _) => Act.Wait);
        var result = world.Step((id, _) => id == 5 ? Act.Drop : Act.Pick);
        Assert.Equal(3, result.Actions.Count(a => a.Success));
        Assert.False(result.Actions[5].Success);
        Assert.Equal(3, result.Events.Where(e => e.Kind == EventKind.Pick).Select(e => e.Grain).Distinct().Count());
        Assert.Equal(Stage.Empty, world.Cells[0].Stage);
        world.CheckLedger();
    }

    [Fact]
    public void RainLastsFourTicksAndDryTimeDoesNotCount()
    {
        Assert.Throws<InvalidOperationException>(() => World.Fixture(false).ApplyRain(0));
        var world = World.Fixture(false, mode: Mode.Game);
        for (var i = 0; i <= 44; i++) world.Step((_, _) => i == 44 ? Act.Drop : Act.Wait);
        world.ApplyRain(0);
        var resumed = World.Read(new BinaryReader(new MemoryStream(Snapshot(world))));
        Assert.All(world.Cells.Skip(1), c => Assert.False(c.Moist(45)));
        for (var i = 45; i <= 57; i++)
        {
            Assert.Equal(i < 49, world.Cells[0].Moist(i));
            var step = world.Step((_, _) => Act.Wait);
            Assert.Equal(step.Events, resumed.Step((_, _) => Act.Wait).Events);
            Assert.Equal(i < 47 ? Stage.Grain : i < 57 ? Stage.Sprout : Stage.Ripe, world.Cells[0].Stage);
        }
    }

    [Fact]
    public void ClusteredWorkloadOnlyChangesTheStartingPositions()
    {
        var regular = new World(73, mode: Mode.Game);
        var dense = World.CreateClustered(73);
        Assert.Single(dense.People.Select(p => p.Cell).Distinct());
        Assert.Equal(regular.Cells.Select(c => (c.Wet, c.Grain)), dense.Cells.Select(c => (c.Wet, c.Grain)));
        Assert.Equal(regular.People.SelectMany(p => p.Bag), dense.People.SelectMany(p => p.Bag));
        dense.CheckLedger();
    }

    [Fact]
    public void RejectTruncatedWorld()
    {
        var bytes = Snapshot(new World(1));
        Assert.Throws<EndOfStreamException>(() => World.Read(new BinaryReader(new MemoryStream(bytes[..^1]))));
    }
}
