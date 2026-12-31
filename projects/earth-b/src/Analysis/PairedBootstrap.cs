using System;
using System.Collections.Generic;
using System.Linq;
using EarthB.Core;

namespace EarthB.Analysis;

public static class PairedBootstrap
{
    public const int Samples = 10000;

    public static (double Mean, double Low, double High) Estimate(IReadOnlyList<double> pairedWorldDifferences)
    {
        var count = pairedWorldDifferences.Count;
        if (count == 0) throw new ArgumentException("No paired worlds.", nameof(pairedWorldDifferences));
        var values = new double[Samples];
        for (var sample = 0; sample < Samples; sample++)
        {
            var total = 0d;
            for (var i = 0; i < count; i++)
            {
                var index = Draw.At(2026, 0, sample, i, 15) % (uint)count;
                total += pairedWorldDifferences[(int)index];
            }
            values[sample] = total / count;
        }
        Array.Sort(values);
        return (pairedWorldDifferences.Average(), values[249], values[9749]);
    }
}
