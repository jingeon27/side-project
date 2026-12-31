using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EarthB.Core;

namespace EarthB.Analysis;

// Analyze one completed episode at a time. Grain IDs are local to an episode.
public sealed class Lineage
{
    private sealed class Harvest(int grower, Harvest? source)
    {
        public int Grower { get; } = grower;
        public Harvest? Source { get; } = source;
        public int? FirstMeal;
    }

    private sealed class Product(Harvest harvest)
    {
        public Harvest Harvest { get; } = harvest;
        public bool Picked;
        public bool Own { get; set; } = true;
        public bool Replanted;
    }

    public int?[] FirstRepeat { get; }
    public int Repeated => FirstRepeat.Count(x => x.HasValue);
    public int OwnPickups { get; private set; }
    public int OtherPickups { get; private set; }
    public int Reinvestments { get; private set; }
    public int Drops { get; private set; }
    public int Sprouts { get; private set; }
    public int Maturations { get; private set; }
    public int ProductMeals { get; private set; }

    private Lineage(int population) => FirstRepeat = new int?[population];

    public static Lineage Analyze(IEnumerable<Fact> events, int population)
    {
        var report = new Lineage(population);
        var planters = new Dictionary<int, int>();
        var products = new Dictionary<int, Product>();
        var harvests = new List<Harvest>();
        var lastTick = -1;
        foreach (var fact in events)
        {
            if (fact.Tick < lastTick) throw new InvalidDataException("Events are not in tick order.");
            lastTick = fact.Tick;
            products.TryGetValue(fact.Grain, out var product);
            switch (fact.Kind)
            {
                case EventKind.Drop:
                    report.Drops++;
                    planters[fact.Grain] = fact.Person;
                    if (product is { Picked: true, Own: true } && fact.Person == product.Harvest.Grower)
                    {
                        if (!product.Replanted) report.Reinvestments++;
                        product.Replanted = true;
                    }
                    break;
                case EventKind.Sprout:
                    report.Sprouts++;
                    break;
                case EventKind.Mature:
                    if (!planters.TryGetValue(fact.Grain, out var grower))
                        throw new InvalidDataException("Missing seed placement.");
                    var source = product is { Replanted: true, Own: true } && product.Harvest.Grower == grower
                        ? product.Harvest : null;
                    var harvest = new Harvest(grower, source);
                    harvests.Add(harvest);
                    for (var i = 0; i < 3; i++) products.Add(fact.Product + i, new Product(harvest));
                    report.Maturations++;
                    break;
                case EventKind.Pick when product != null:
                    product.Own &= product.Harvest.Grower == fact.Person;
                    if (product.Picked) break;
                    product.Picked = true;
                    if (product.Own) report.OwnPickups++;
                    else report.OtherPickups++;
                    break;
                case EventKind.Eat when product is { Picked: true, Own: true }:
                    if (fact.Person != product.Harvest.Grower) break;
                    product.Harvest.FirstMeal ??= fact.Tick;
                    report.ProductMeals++;
                    break;
            }
        }
        foreach (var harvest in harvests)
        {
            if (harvest.FirstMeal is not int second || harvest.Source?.FirstMeal is not int first) continue;
            var complete = Math.Max(first, second);
            var previous = report.FirstRepeat[harvest.Grower];
            if (!previous.HasValue || complete < previous) report.FirstRepeat[harvest.Grower] = complete;
        }
        return report;
    }
}
