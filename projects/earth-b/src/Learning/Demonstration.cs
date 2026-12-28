using System;
using System.Collections.Generic;
using System.Linq;
using EarthB.Core;

namespace EarthB.Learning;

// Each object receives only a single parent's observations and actions, never scores or rewards.
public sealed class Demonstration
{
    private readonly Dictionary<(int State, int Mask), List<Act>> examples = new();
    public int Changed { get; }
    public int Count { get; }

    public Demonstration(IEnumerable<(Observation Seen, Act Choice)> records, int seed, int person, bool shuffle)
    {
        foreach (var group in records.GroupBy(x => x.Seen.Mask))
        {
            var original = group.ToArray();
            var actions = original.Select(x => x.Choice).ToArray();
            if (shuffle)
            {
                for (var i = actions.Length - 1; i > 0; i--)
                {
                    var j = (int)(Draw.At(seed, group.Key, i, person, 14) % (uint)(i + 1));
                    (actions[i], actions[j]) = (actions[j], actions[i]);
                }
            }
            for (var i = 0; i < actions.Length; i++)
            {
                var observation = original[i].Seen;
                if ((uint)actions[i] >= 8 || !observation.Allows(actions[i]))
                    throw new ArgumentException("Demonstration contains an impossible action.", nameof(records));
                var key = (observation.State, observation.Mask);
                if (!examples.TryGetValue(key, out var list)) examples.Add(key, list = new List<Act>());
                list.Add(actions[i]);
                Count++;
                if (actions[i] != original[i].Choice) Changed++;
            }
        }
    }

    public bool Matches(Observation observation) => examples.ContainsKey((observation.State, observation.Mask));

    public Act? Sample(Observation observation, int seed, int episode, int tick, int person, double probability)
    {
        if (!examples.TryGetValue((observation.State, observation.Mask), out var choices) ||
            Draw.At(seed, episode, tick, person, 12) >= probability * 4294967296d) return null;
        var index = Draw.At(seed, episode, tick, person, 13) % (uint)choices.Count;
        return choices[(int)index];
    }
}
