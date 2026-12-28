using System;
using System.Collections.Generic;
using System.Linq;
using EarthB.Core;
using EarthB.Session;

namespace EarthB.Presentation;

public sealed class Outcome
{
    public int Food { get; internal set; }
    public int Population { get; internal set; }
    public int HungryTicks { get; internal set; }
    public int PopulationHungryTicks { get; internal set; }
    public double HungerRate { get; internal set; }
    public int SproutTick { get; internal set; } = -1;
    public int MatureTick { get; internal set; } = -1;
    public int PickTick { get; internal set; } = -1;
    public int Picker { get; internal set; } = -1;
    public int Eaten { get; internal set; }
    public int Eater { get; internal set; } = -1;
    public int EatTick { get; internal set; } = -1;
}

public static class Tracking
{
    public static Outcome Measure(History history, int from, int to, int person, int grain)
    {
        if (to < from || from < history.OldestTick) throw new ArgumentOutOfRangeException(nameof(from));
        var start = history.At(from);
        var end = history.At(to);
        var total = end.People.Sum(p => p.HungerTicks) - start.People.Sum(p => p.HungerTicks);
        var result = new Outcome
        {
            Population = end.People.Count,
            Food = end.Food,
            HungryTicks = end.People[person].HungerTicks - start.People[person].HungerTicks,
            PopulationHungryTicks = total,
            HungerRate = to == from || end.People.Count == 0 ? double.NaN : (double)total / end.People.Count / (to - from)
        };
        if (grain <= 0) return result;
        var family = new HashSet<int> { grain };
        for (var t = from + 1; t <= to; t++)
        {
            foreach (var fact in history.At(t).Events)
            {
                if (!family.Contains(fact.Grain)) continue;
                switch (fact.Kind)
                {
                    case EventKind.Sprout when result.SproutTick < 0:
                        result.SproutTick = fact.Tick;
                        break;
                    case EventKind.Mature:
                        if (result.MatureTick < 0) result.MatureTick = fact.Tick;
                        for (var i = 0; i < 3; i++) family.Add(fact.Product + i);
                        break;
                    case EventKind.Pick when result.PickTick < 0:
                        result.PickTick = fact.Tick;
                        result.Picker = fact.Person;
                        break;
                    case EventKind.Eat:
                        if (result.Eaten++ > 0) break;
                        result.Eater = fact.Person;
                        result.EatTick = fact.Tick;
                        break;
                }
            }
        }
        return result;
    }
}
