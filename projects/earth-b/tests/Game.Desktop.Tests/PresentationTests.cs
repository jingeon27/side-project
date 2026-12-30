using EarthB.Core;
using EarthB.Presentation;
using EarthB.Session;

namespace EarthB.Tests;

public class PresentationTests
{
    [Fact]
    public void TutorialHasTwoRealChoicesAndPreservesOriginal()
    {
        var session = Scenario.Create();
        var original = session.Original;
        var before = original.Fingerprint();
        var candidates = Scenario.Candidates(original, 45).Take(2).ToArray();
        Assert.Equal(2, candidates.Length);
        Assert.NotEqual(candidates[0].Cell, candidates[1].Cell);
        foreach (var drop in candidates)
        {
            Assert.Equal(EventKind.Drop, drop.Kind);
            Assert.False(original.At(45).Cells[drop.Cell].Wet);
            Assert.Equal(drop.Grain, original.At(45).Cells[drop.Cell].Grain);
            var alternative = session.Fork(0, 45, drop.Cell, "tutorial-" + drop.Cell, drop.Grain);
            alternative.AdvanceTo(100);
            var baseline = Tracking.Measure(original, 45, 100, drop.Person, drop.Grain);
            var rainy = Tracking.Measure(alternative, 45, 100, drop.Person, drop.Grain);
            Assert.Equal(-1, baseline.SproutTick);
            Assert.Equal(47, rainy.SproutTick);
            Assert.Equal(57, rainy.MatureTick);
            Assert.Equal(58, rainy.HighlightFrame(45));
            Assert.Equal("변화 없음", rainy.HungerChange(rainy, false));
            if (drop.Grain == 549)
            {
                Assert.Equal("3틱 감소", rainy.HungerChange(baseline, false));
                Assert.Equal("3 fewer ticks", rainy.HungerChange(baseline, true));
            }
            Assert.Equal(alternative.Current.Food, rainy.Food);
            Assert.InRange(rainy.HungerRate, 0, 1);
            Assert.Equal(before, original.Fingerprint());
        }
    }

    [Fact]
    public void ClickAndResultAreSeparatedAndOnlyOptInCanSend()
    {
        var delivered = new List<Metric>();
        foreach (var (key, consent) in new[] { ("", true), ("test", false), ("test", true) })
        {
            var metrics = new Metrics(key, consent, delivered.Add);
            metrics.Click(Intent.Save);
            metrics.Complete(Intent.Save, Failure.Storage);
            Assert.Equal(1, metrics.Count(Intent.Save, false));
            Assert.Equal(1, metrics.Count(Intent.Save, true));
            Assert.Equal(0, metrics.Results(Intent.Save, Failure.None));
            Assert.Equal(1, metrics.Results(Intent.Save, Failure.Storage));
        }
        Assert.Equal(2, delivered.Count);
        Assert.Equal("earth_save_clicked", delivered[0].EventName);
        Assert.Equal("earth_save_completed", delivered[1].EventName);
        Assert.Equal(Failure.Storage, delivered[1].Error);
        Assert.False(delivered[1].Success);
        Assert.Null(delivered[0].Success);
        var offline = new Metrics("test", true, _ => throw new IOException());
        offline.Complete(Intent.Create);
        Assert.Equal(1, offline.Count(Intent.Create, true));
    }
}
