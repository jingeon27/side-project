using System;
using EarthB.Core;

namespace EarthB.Learning;

public static class Baseline
{
    public static Act Choose(Observation observation, int seed, int episode, int tick, int person, bool reactive)
    {
        if (reactive && observation.Allows(Act.Eat)) return Act.Eat;
        if (reactive && observation.Allows(Act.Pick)) return Act.Pick;
        return Select(observation.Mask, Draw.At(seed, episode, tick, person, 11));
    }

    internal static Act Select(int mask, uint random)
    {
        var count = 0;
        for (var bits = mask & 255; bits != 0; bits &= bits - 1) count++;
        var rank = (int)(((ulong)random * (uint)count) >> 32);
        for (var i = 0; i < 8; i++)
            if ((mask & (1 << i)) != 0 && rank-- == 0) return (Act)i;
        throw new ArgumentException("The observation has no legal action.", nameof(mask));
    }
}
