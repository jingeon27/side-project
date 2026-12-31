using EarthB.Session;
using Godot;

namespace EarthB.Planet;

internal enum Biome { Meadow, Rainforest, Desert, Alpine, Savanna, Boreal }

// Broad visual regions for the game. The topography is measured, the climate here is an approximation.
internal static class Ecoregions
{
    private static readonly (Biome Habitat, float Longitude, float Latitude)[] Route =
    [
        (Biome.Meadow, 128, 38), (Biome.Rainforest, -63, -4), (Biome.Desert, 13, 24),
        (Biome.Alpine, 84, 29), (Biome.Savanna, 35, -3), (Biome.Boreal, 97, 61)
    ];

    public static Biome At(Biosphere world, int cell)
    {
        var p = Orbit.Coordinates(Orbit.CellNormal(cell));
        var latitude = MathF.Abs(p.Y);
        var meters = world.Terrain.HeightAt(cell) * 5000;
        if (p.Y < -60 || meters > 2150 || latitude > 61 && meters > 850 || latitude > 48 && meters > 1400) return Biome.Alpine;
        if (latitude >= 53) return Biome.Boreal;
        if (p.X is >= -18 and <= 59 && p.Y is >= 16 and <= 32 ||
            p.X is >= 113 and <= 143 && p.Y is >= -32 and <= -20 ||
            p.X is >= 66 and <= 110 && p.Y is >= 37 and <= 46 ||
            p.X is >= -116 and <= -104 && p.Y is >= 25 and <= 36 ||
            p.X is >= 10 and <= 25 && p.Y is >= -29 and <= -18) return Biome.Desert;
        if (latitude < 15 && (p.X is >= -81 and <= -48 || p.X is >= 9 and <= 30 || p.X >= 88 && p.X < 161))
            return Biome.Rainforest;
        if (latitude < 24) return Biome.Savanna;
        return Biome.Meadow;
    }

    public static bool AfricanSavanna(Biosphere world, int cell)
    {
        if (At(world, cell) != Biome.Savanna) return false;
        var p = Orbit.Coordinates(Orbit.CellNormal(cell));
        return p.X is >= -18 and <= 51 && p.Y is >= -24 and <= 18;
    }

    public static string Name(Biome kind, bool en) => kind switch
    {
        Biome.Rainforest => en ? "Tropical rainforest" : "열대 우림",
        Biome.Desert => en ? "Desert oasis" : "사막 오아시스",
        Biome.Alpine => en ? "Alpine snowfields" : "고산 설원",
        Biome.Savanna => en ? "Savanna" : "사바나",
        Biome.Boreal => en ? "Boreal forest" : "북방 침엽수림",
        _ => en ? "Temperate meadow" : "온대 초원"
    };

    public static int Next(Biosphere world, int current)
    {
        var index = Array.FindIndex(Route, stop => stop.Habitat == At(world, current));
        return Locate(world, Route[(index + 1) % Route.Length].Habitat);
    }

    public static int Locate(Biosphere world, Biome habitat)
    {
        var next = Array.Find(Route, entry => entry.Habitat == habitat);
        if (next.Habitat == Biome.Meadow) return Earth.Home;
        var best = -1;
        var min = float.MaxValue;
        var target = Orbit.PositionAt(next.Longitude, next.Latitude);
        for (var i = 0; i < Biosphere.Width * Biosphere.Height; i++)
        {
            if (!world.Terrain.Habitable(i) || At(world, i) != next.Habitat) continue;
            var distance = target.DistanceSquaredTo(Orbit.CellNormal(i));
            if (distance >= min) continue;
            best = i;
            min = distance;
        }
        return best < 0 ? Earth.Home : best;
    }
}
