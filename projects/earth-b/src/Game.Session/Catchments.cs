using System;

namespace EarthB.Session;

public sealed partial class Biosphere
{
    // Terrain and mapped freshwater are the same for all seeds. A depressed inland
    // basin retains its load. A coastal outlet may drain directly into seawater.
    private static readonly int[] drainage = BuildDrainage();
    public static int Downstream(int cell)
    {
        if ((uint)cell >= Count) throw new ArgumentOutOfRangeException(nameof(cell));
        return drainage[cell];
    }

    private static int[] BuildDrainage()
    {
        var terrain = new PlanetTerrain(0);
        var next = new int[Count];
        Array.Fill(next, -1);
        for (var i = 0; i < Count; ++i)
        {
            if (!terrain.Habitable(i)) continue;
            var best = float.NegativeInfinity;
            for (var d = 0; d < 8; ++d)
            {
                var j = Neighbor(i, d);
                if (!terrain.Habitable(j) && terrain.HeightAt(j) > 0) continue;
                var drop = terrain.HeightAt(i) - Math.Max(0, terrain.HeightAt(j));
                if (drop <= 0) continue;
                var weight = drop * (d is 0 or 2 or 5 or 7 ? .707f : 1) + Hydrography.Freshwater(j) * .16f;
                if (weight <= best) continue;
                best = weight;
                next[i] = j;
            }
        }
        return next;
    }

    // Stage the day's flux before applying it. Nothing can cross a second cell
    // just because it is downstream in the loop. Saturated receivers export excess.
    private void CarryRunoff()
    {
        Span<short> organic = stackalloc short[Count];
        Span<short> dissolved = stackalloc short[Count];
        organic.Clear();
        dissolved.Clear();
        foreach (var i in land)
        {
            var j = drainage[i];
            if (j < 0 || Moisture[i] <= 32 || snow[i] > 20) continue;
            var flow = (int)(Hydrography.Freshwater(i) * 6) + (Moisture[i] - 32) / 11;
            if (BlessedUntil[i] > Tick) flow += 4;
            var litter = (short)((ecology[i].Litter * flow + 40) / 145);
            var minerals = (short)((ecology[i].Nutrients * flow + 45) / 100);
            organic[i] -= litter;
            dissolved[i] -= minerals;
            organic[j] += litter;
            dissolved[j] += minerals;
        }
        for (var i = 0; i < Count; i++)
            if (organic[i] != 0 || dissolved[i] != 0)
                ecology[i] = ecology[i].Transport(organic[i], dissolved[i]);
    }
}
