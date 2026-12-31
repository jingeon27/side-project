using EarthB.Analysis;
using EarthB.Core;

namespace EarthB.Tests;

public sealed class AnalysisTests
{
    private static readonly Fact[] Chain =
    {
        new(0, EventKind.Drop, 0, 4, 1),
        new(12, EventKind.Mature, -1, 4, 1, 10),
        new(12, EventKind.Pick, 0, 4, 10),
        new(13, EventKind.Pick, 0, 4, 11),
        new(14, EventKind.Pick, 1, 4, 12),
        new(16, EventKind.Drop, 0, 4, 10),
        new(19, EventKind.Eat, 0, 4, 11),
        new(28, EventKind.Mature, -1, 4, 10, 13),
        new(28, EventKind.Pick, 0, 4, 13),
        new(29, EventKind.Eat, 0, 4, 13)
    };

    [Fact]
    public void ALinkedReplantAndBothMealsAreRequired()
    {
        var result = Lineage.Analyze(Chain, 2);
        Assert.Equal(1, result.Repeated);
        Assert.Equal(29, result.FirstRepeat[0]);
        Assert.Null(result.FirstRepeat[1]);
        Assert.Equal(3, result.OwnPickups);
        Assert.Equal(1, result.OtherPickups);
        Assert.Equal(1, result.Reinvestments);
        Assert.Equal(0, Lineage.Analyze(Chain[..^1], 2).Repeated);
        Assert.Equal(0, Lineage.Analyze(Chain.Where(x => x.Grain != 11), 2).Repeated);
        Assert.Equal(0, Lineage.Analyze(Chain.Select(x => x.Tick >= 28 && x.Person == 0
            ? new Fact(x.Tick, x.Kind, 1, x.Cell, x.Grain) : x), 2).Repeated);
        Assert.Equal(0, Lineage.Analyze(Chain.Select(x => x.Tick == 12 && x.Kind == EventKind.Pick
            ? new Fact(x.Tick, x.Kind, 1, x.Cell, x.Grain) : x), 2).Repeated);
    }

    [Fact]
    public void ASingleMaturationAndRepeatedHandlingDoNotInflateCounts()
    {
        var facts = Chain.Take(5).Concat(new Fact[] {
            new(15, EventKind.Drop, 0, 1, 10), new(16, EventKind.Pick, 0, 1, 10),
            new(17, EventKind.Eat, 0, 1, 10), new(18, EventKind.Eat, 0, 1, 11)
        });
        var result = Lineage.Analyze(facts, 2);
        Assert.Equal(2, result.OwnPickups);
        Assert.Equal(0, result.Repeated);
    }

    [Fact]
    public void PairedIntervalsBootstrapWorldsNotResidents()
    {
        var result = PairedBootstrap.Estimate(new[] { .2, .4 });
        Assert.Equal(.3, result.Mean, 8);
        Assert.Equal(.2, result.Low, 8);
        Assert.Equal(.4, result.High, 8);
        Assert.Throws<ArgumentException>(() => PairedBootstrap.Estimate(Array.Empty<double>()));
    }
}
