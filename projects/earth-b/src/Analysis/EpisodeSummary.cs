using System.Collections.Generic;
using System.Linq;
using EarthB.Core;

namespace EarthB.Analysis;

public sealed class EpisodeSummary
{
    public const string Header = "worldSeed,condition,generation,episode,population,ticks,repeated,hungryTicks," +
        "otherPickups,ownPickups,drops,sprouts,maturations,productMeals,reinvestments,wetDrops,wetChances," +
        "dryDrops,dryChances,imitationMatches,imitations,shuffleChanged,demonstrations,conflicts,uniqueStates,status";

    public Lineage Lineage { get; }
    public int HungryTicks { get; }
    private readonly int wetDrops, dryDrops, wetChances, dryChances, conflicts, uniqueStates;
    private readonly int ticks, population;

    public EpisodeSummary(IReadOnlyList<TickResult> log)
    {
        ticks = log.Count;
        population = log[0].Actions.Length;
        Lineage = Lineage.Analyze(log.SelectMany(x => x.Events), population);
        var states = new HashSet<int>();
        foreach (var result in log)
        {
            foreach (var d in result.Actions)
            {
                states.Add(d.Observation.State);
                if (d.Satiety == 0) HungryTicks++;
                if (!d.Success && d.Observation.Allows(d.Action)) conflicts++;
                if (!d.Observation.Allows(Act.Drop)) continue;
                if (d.Observation.Wet)
                {
                    wetChances++;
                    if (d.Action == Act.Drop) wetDrops++;
                }
                else
                {
                    dryChances++;
                    if (d.Action == Act.Drop) dryDrops++;
                }
            }
        }
        uniqueStates = states.Count;
    }

    public string Row(int seed, string condition, int generation, int episode, int matches, int copied, int changed, int examples) =>
        string.Join(",", seed, condition, generation, episode, population, ticks, Lineage.Repeated, HungryTicks,
            Lineage.OtherPickups, Lineage.OwnPickups, Lineage.Drops, Lineage.Sprouts, Lineage.Maturations,
            Lineage.ProductMeals, Lineage.Reinvestments, wetDrops, wetChances, dryDrops, dryChances, matches,
            copied, changed, examples, conflicts, uniqueStates, "ok");

    public IEnumerable<(int Tick, int Cumulative)> Curve()
    {
        var counts = new int[ticks];
        foreach (var first in Lineage.FirstRepeat)
            if (first.HasValue) counts[first.Value]++;
        var total = 0;
        for (var t = 0; t < ticks; t++)
        {
            total += counts[t];
            yield return (t, total);
        }
    }
}
