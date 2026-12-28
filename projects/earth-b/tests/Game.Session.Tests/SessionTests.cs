using EarthB.Core;
using EarthB.Session;

namespace EarthB.Tests;

public sealed class SessionTests
{
    [Fact]
    public void RestoringFrom32AndForkingBefore45ReplaysThrough100WithoutChangingTheOriginal()
    {
        var game = new GameSession(42);
        var original = game.Original;
        original.AdvanceTo(100);
        var before = original.Fingerprint();
        var copy = game.Fork(0, 45);
        Assert.Equal(45, copy.Tick);
        Assert.Equal(32, copy.RestoredFrom);
        for (var tick = 45; tick <= 100; tick++)
        {
            var expected = original.At(tick);
            var actual = copy.AdvanceTo(tick);
            Assert.Equal(expected.Actions, actual.Actions);
            Assert.Equal(expected.Events, actual.Events);
            Assert.Equal(expected.Food, actual.Food);
            Assert.Equal(expected.Cells, actual.Cells);
        }
        Assert.Equal(before, copy.Fingerprint());
        Assert.Equal(before, original.Fingerprint());
        Assert.Equal(100, original.Tick);
    }

    [Fact]
    public void PreviewDoesNotSpendRainAndCommandReplayDoesNotStackIt()
    {
        var game = new GameSession(12, 10);
        var original = game.Original;
        original.AdvanceTo(100);
        var before = original.Fingerprint();
        var frame = original.At(45);
        var target = Enumerable.Range(0, frame.Cells.Count)
            .First(i => !frame.Cells[i].Wet && frame.Cells[i].Stage == Stage.Grain);
        var grain = frame.Cells[target].Grain;
        Assert.Throws<InvalidOperationException>(() => game.Fork(0, 45, target, "one", grain + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => game.Fork(0, 45, -1));
        Assert.Single(game.Branches);
        var branch = game.Fork(0, 45, target, "one", grain);
        Assert.False(branch.Current.Cells[target].Wet);
        Assert.Same(branch, game.Fork(0, 45, target, "one", grain));
        Assert.Throws<InvalidOperationException>(() => game.Fork(0, 45, target, "one"));
        Assert.Throws<InvalidOperationException>(() => game.Fork(0, 44, target, "one", grain));

        var after = branch.Step();
        Assert.Equal(45, Assert.Single(after.Events, e => e.Kind == EventKind.Rain).Tick);
        for (var i = 0; i < frame.Cells.Count; i++)
            Assert.Equal(i == target || frame.Cells[i].Wet, after.Cells[i].Wet);
        Assert.True(branch.AdvanceTo(48).Cells[target].Wet);
        Assert.False(branch.AdvanceTo(49).Cells[target].Wet);
        branch.AdvanceTo(100);
        Assert.Single(Enumerable.Range(46, 55).SelectMany(t => branch.At(t).Events),
            e => e.Kind == EventKind.Rain);
        Assert.Equal(before, original.Fingerprint());
        Assert.NotEqual(before, branch.Fingerprint());
        Assert.Equal(2, game.Branches.Count);

        var earlier = game.Fork(branch.Id, 45);
        earlier.AdvanceTo(100);
        Assert.Equal(before, earlier.Fingerprint());
        var later = game.Fork(branch.Id, 46);
        Assert.True(later.Current.Cells[target].Wet);
        Assert.Throws<InvalidOperationException>(() => game.Fork(later.Id, 46, target));
        later.AdvanceTo(100);
        Assert.Equal(branch.Fingerprint(), later.Fingerprint());
    }

    [Fact]
    public void AGrainTargetThatHasAlreadySproutedRejectsRainWithoutConsumingTheRequest()
    {
        var game = new GameSession(7);
        game.Original.AdvanceTo(100);
        var sprout = Enumerable.Range(1, 100).SelectMany(t => game.Original.At(t).Events)
            .First(e => e.Kind == EventKind.Sprout);
        var tick = sprout.Tick + 1;
        Assert.Equal(sprout.Grain, game.Original.At(tick).Cells[sprout.Cell].Grain);
        Assert.Throws<InvalidOperationException>(() =>
            game.Fork(0, tick, sprout.Cell, "expired", sprout.Grain));
        Assert.Single(game.Branches);
        Assert.Equal(1, game.Fork(0, tick, sprout.Cell, "expired").Id);
    }

    [Fact]
    public void OlderFramesExpireButBranchAnchorsAndBookmarksRemainIndependent()
    {
        var game = new GameSession(42, 1);
        var root = game.Original;
        root.AdvanceTo(46);
        root.Pin(15);
        var rain = game.Fork(0, 45, 0);
        root.AdvanceTo(350);
        Assert.Equal(94, root.OldestTick);
        Assert.Throws<ArgumentOutOfRangeException>(() => root.At(93));
        Assert.Equal(15, root.At(15).Tick);
        Assert.Equal(45, root.At(45).Tick);
        var restored = game.Fork(0, 15);
        restored.AdvanceTo(350);
        Assert.Equal(root.Fingerprint(), restored.Fingerprint());
        Assert.Equal(45, rain.Tick);
        Assert.Equal(46, rain.Step().Tick);
        Assert.Equal(0, root.At(45).Cells[0].RainUntil);
    }
}
