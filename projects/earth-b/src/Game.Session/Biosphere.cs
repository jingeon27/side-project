using System;
using System.IO;
using System.Linq;
using EarthB.Core;

namespace EarthB.Session;

public enum Blessing { Rain, Forest, Village }

// The globe has its own clock and ecology. It neither trains nor reads the research policies.
public sealed partial class Biosphere
{
    public const int Width = 128, Height = 64;
    public const int TicksPerDay = 8;
    public const int Migrants = 15;
    private const int Count = Width * Height, Version = 4, RainLength = 16;
    private readonly int[] land;
    private readonly bool[] coast = new bool[Count];
    private readonly bool[] woodland = new bool[Count];

    public int Seed { get; }
    public int Tick { get; private set; }
    public int Trees { get; private set; }
    public int Villages { get; private set; }
    public int Population { get; private set; }
    // A live observation only. Opening a save shouldn't announce an earlier trip as a new event.
    public (int Tick, int Origin, int Destination)? LastMigration { get; private set; }
    public PlanetTerrain Terrain { get; }
    public byte[] Forest { get; } = new byte[Count];
    public byte[] Town { get; } = new byte[Count];
    public byte[] Moisture { get; } = new byte[Count];
    public int[] RainUntil { get; } = new int[Count];
    public int[] BlessedUntil { get; } = new int[Count];
    public int[] Residents { get; } = new int[Count];
    public bool[] Farms { get; } = new bool[Count];

    public Biosphere(int seed = 7) : this(seed, initialize: true) { }

    private Biosphere(int seed, bool initialize)
    {
        Seed = seed;
        Terrain = new PlanetTerrain(seed);
        land = Enumerable.Range(0, Count).Where(Terrain.Habitable).ToArray();
        foreach (var i in land)
        {
            for (var d = 0; d < 8; d++)
                if (Terrain.HeightAt(Neighbor(i, d)) <= 0) coast[i] = true;
            // Some naturally open grassland stays available to the player even in a wet season.
            woodland[i] = Draw.At(Seed, 0, 0, i, 709) % 100 < Terrain.Fertility(i);
            if (!initialize) continue;
            Moisture[i] = (byte)(12 + Terrain.Fertility(i) * 3 / 5 + (coast[i] ? 12 : 0));
            if (Roll(i, 700, 1000) < Terrain.Fertility(i) - 30) Grove(i, planted: false);
        }
        if (initialize)
        {
            InitializeSnow();
            InitializeEcology();
        }
    }

    private int Roll(int cell, int stream, int limit, int index = 0) =>
        (int)(Draw.At(Seed, 0, Tick, cell, stream, index) % (uint)limit);

    // Interactions start on habitable latitudes 7..56 and extend at most five rows.
    // Polar cells stay empty, while the two longitudinal edges are adjacent.
    private static int Offset(int cell, int dx, int dy) =>
        (cell / Width + dy) * Width + ((cell + dx) & (Width - 1));

    private static int Neighbor(int cell, int direction)
    {
        var index = direction < 4 ? direction : direction + 1;
        return Offset(cell, index % 3 - 1, index / 3 - 1);
    }

    private bool NearTown(int cell, int radius)
    {
        for (var y = -radius; y <= radius; y++)
            for (var x = -radius; x <= radius; x++)
                if (Town[Offset(cell, x, y)] > 0) return true;
        return false;
    }

    public bool CanApply(Blessing power, int cell)
    {
        if ((uint)cell >= Count || !Terrain.Habitable(cell)) return false;
        return power switch
        {
            Blessing.Rain => true,
            Blessing.Forest => Town[cell] == 0 && !Farms[cell] && Forest[cell] < 100,
            Blessing.Village => CanGuide(cell),
            _ => false
        };
    }

    public bool Apply(Blessing power, int cell)
    {
        if (!CanApply(power, cell)) return false;
        switch (power)
        {
            case Blessing.Rain: Rain(cell); break;
            case Blessing.Forest: Grove(cell, planted: true); break;
            case Blessing.Village: Guide(cell); break;
        }
        return true;
    }

    private void Rain(int cell)
    {
        var until = Tick + RainLength;
        for (var y = -3; y <= 3; y++)
        for (var x = -3; x <= 3; x++)
        {
            if (x * x + y * y > 9) continue;
            var i = Offset(cell, x, y);
            if (!Terrain.Habitable(i)) continue;
            RainUntil[i] = Math.Max(RainUntil[i], until);
            BlessedUntil[i] = until;
            if (WeatherAt(i).Temperature > 0)
                Moisture[i] = (byte)Math.Max(80, (int)Moisture[i]);
        }
    }

    private void Grove(int cell, bool planted)
    {
        for (var y = -2; y <= 2; y++)
        for (var x = -2; x <= 2; x++)
        {
            var distance = x * x + y * y;
            if (distance > 4) continue;
            var i = Offset(cell, x, y);
            if (!planted && Terrain.Fertility(i) < 35) continue;
            if (Terrain.Habitable(i) && Town[i] == 0 && !Farms[i])
                SetForest(i, Math.Max(Forest[i], 100 - 13 * distance));
        }
    }

    private void SetForest(int i, int density)
    {
        if (Forest[i] >= 35 && density < 35) Trees--;
        if (Forest[i] < 35 && density >= 35) Trees++;
        Forest[i] = (byte)density;
    }

    private static byte Stage(int residents) => residents switch
    {
        0 => 0, < 35 => 1, < 75 => 2, < 145 => 3, _ => 4
    };

    private void SetPopulation(int i, int count)
    {
        if (Residents[i] == 0 && count > 0) Villages++;
        if (Residents[i] > 0 && count == 0) Villages--;
        Population += count - Residents[i];
        if (count == 0 && LastMigration?.Destination == i) LastMigration = null;
        if (count == 0)
        {
            settledAt[i] = 0;
            if (FirstVillage == i) FirstVillage = -1;
        }
        Residents[i] = count;
        Town[i] = Stage(count);
    }

    private void Settle(int i, int count)
    {
        Farms[i] = false;
        SetForest(i, 0);
        SetPopulation(i, count);
        settledAt[i] = Tick;
    }

    public void Step()
    {
        if (Tick >= int.MaxValue - RainLength) throw new InvalidOperationException("Planet clock exhausted.");
        Tick++;
        if (land.Length == 0) return;
        // High mountains and ice sheets collect snow even outside habitable latitudes.
        for (var i = Tick % 4; i < Count; i += 4)
            if (Terrain.HeightAt(i) > 0 && !Terrain.Habitable(i)) MeltOrAccumulate(i, WeatherAt(i));
        // Stagger the soil updates over one second and the settlement updates over one day.
        for (var n = Tick % 4; n < land.Length; n += 4) GrowSoil(land[n]);
        for (var i = Tick % TicksPerDay; i < Count; i += TicksPerDay)
        {
            var marine = Terrain.HeightAt(i) <= 0;
            if (marine || Terrain.Habitable(i)) CycleLife(i, marine);
        }
        if (Tick % TicksPerDay == 0)
        {
            CarryRunoff();
            if (Villages == 0) Dawn();
        }
        for (var n = Tick % TicksPerDay; n < land.Length; n += TicksPerDay)
            if (Town[land[n]] > 0) GrowTown(land[n]);
    }

    private void GrowSoil(int i)
    {
        // Opposite seasonal peaks in each hemisphere, with less variation at the equator.
        var latitude = i / Width - Height / 2;
        var phase = (Tick / 4 + i % Width / 4 + (latitude < 0 ? 0 : 72)) % 144;
        var season = (Math.Abs(phase - 72) - 36) * Math.Min(10, Math.Abs(latitude)) / 10;
        var fertility = Terrain.Fertility(i);
        var target = 8 + fertility * 3 / 5 + (coast[i] ? 12 : 0) + Forest[i] / 10 + season;
        target = Math.Min(target, fertility + 20);
        var weather = WeatherAt(i);
        var water = SoilWater(i, target, weather);
        Moisture[i] = (byte)water;
        if (Town[i] != 0) return;
        if (Farms[i])
        {
            if ((water < 18 && snow[i] == 0) || !NearTown(i, 1)) Farms[i] = false;
            return;
        }

        if (snow[i] > 20) return;
        if (Forest[i] > 0)
        {
            if (water < 32) SetForest(i, Math.Max(0, Forest[i] - 7));
            else if (water > 45) SetForest(i, Math.Min(100, Forest[i] + 5));
            return;
        }
        if (water < 48 || !woodland[i] || Roll(i, 705, 100) >= 13) return;
        for (var d = 0; d < 8; d++)
            if (Forest[Neighbor(i, d)] >= 35)
            {
                SetForest(i, 21);
                break;
            }
    }

    private void GrowTown(int i)
    {
        // New camps subsist on gathering before cultivating nearby ground.
        if (!ReadyToFarm(i)) return;
        var fields = 0;
        var supply = 0;
        var best = -1;
        var bestScore = 0;
        for (var d = 0; d < 8; d++)
        {
            var j = Neighbor(i, d);
            if (Farms[j])
            {
                fields++;
                // Overwintering fields feed fewer people until the thaw.
                // Mixed fields benefit from pollination. Wind-pollinated crops still
                // produce a reduced harvest when the local insects have died back.
                var harvest = Terrain.Fertility(j) * Moisture[j] / (140 + snow[j]);
                supply += harvest * (90 + ecology[j].Pollinators / 4) / 100;
                continue;
            }
            if (Town[j] > 0 || !Terrain.Habitable(j)) continue;
            if (Forest[j] >= 35) supply += 5;
            var score = Terrain.Fertility(j) + Moisture[j] - Forest[j] / 3 - snow[j];
            if (Moisture[j] < 32 || snow[j] > 35 || score <= bestScore) continue;
            bestScore = score;
            best = j;
        }
        if (best >= 0 && fields < Math.Min(3, Town[i] + 1))
        {
            SetForest(best, 0);
            Farms[best] = true;
        }
        var fishing = (int)(ecology[i].Fish * Hydrography.Freshwater(i) * .13f);
        var capacity = Moisture[i] / 2 + (coast[i] ? 20 : 0) + supply + fishing;
        var people = Residents[i] + Math.Clamp((capacity - Residents[i]) / 6, -6, 9);
        SetPopulation(i, people < 6 ? 0 : people);

        // A mild crop shortage may send families looking for land. A town in a severe
        // famine cannot equip a party or support the people who would stay behind.
        if (people < 85 || fields < 2 || capacity < people - Migrants ||
            CultureAt(i) != Settlement.Village || Roll(i, 706, 18) != 0) return;
        for (var attempt = 0; attempt < 12; attempt++)
        {
            var candidate = Offset(i, Roll(i, 707, 11, attempt) - 5, Roll(i, 708, 11, attempt) - 5);
            if (!Terrain.Habitable(candidate) || Moisture[candidate] < 42 || snow[candidate] > 25 ||
                NearTown(candidate, 3)) continue;
            SetPopulation(i, people - Migrants);
            Settle(candidate, Migrants);
            LastMigration = (Tick, i, candidate);
            return;
        }
    }

    public void Write(BinaryWriter writer)
    {
        writer.Write(Version);
        writer.Write(Seed);
        writer.Write(Tick);
        for (var i = 0; i < Count; i++)
        {
            writer.Write(Forest[i]);
            writer.Write(Town[i]);
            writer.Write(Moisture[i]);
            writer.Write(RainUntil[i]);
            writer.Write(BlessedUntil[i]);
            writer.Write(Residents[i]);
            writer.Write(Farms[i]);
        }
        WriteOrigins(writer);
        for (var i = 0; i < Count; ++i)
            if (Terrain.HeightAt(i) > 0) writer.Write(snow[i]);
        for (var i = 0; i < Count; ++i)
        {
            var marine = Terrain.HeightAt(i) <= 0;
            if (marine || Terrain.Habitable(i)) ecology[i].Write(writer, marine);
        }
    }

    // Live observers share the last migration while disk saves keep announcements session-local.
    public static Biosphere ReadLive(BinaryReader reader)
    {
        var world = Read(reader);
        var tick = reader.ReadInt32();
        if (tick == -1) return world;
        var origin = reader.ReadInt32();
        var destination = reader.ReadInt32();
        if (tick < 1 || tick > world.Tick || (uint)origin >= Count || (uint)destination >= Count ||
            origin == destination || !world.Terrain.Habitable(origin) || world.Town[destination] == 0)
            throw new InvalidDataException("Invalid migration.");
        world.LastMigration = (tick, origin, destination);
        return world;
    }

    public void WriteLive(BinaryWriter writer)
    {
        Write(writer);
        writer.Write(LastMigration?.Tick ?? -1);
        if (LastMigration is not { } trip) return;
        writer.Write(trip.Origin);
        writer.Write(trip.Destination);
    }

    public static Biosphere Read(BinaryReader reader)
    {
        var version = reader.ReadInt32();
        if (version is < 1 or > Version) throw new NotSupportedException("Unsupported biosphere format.");
        var world = new Biosphere(reader.ReadInt32(), initialize: false) { Tick = reader.ReadInt32() };
        if (world.Tick < 0 || world.Tick > int.MaxValue - RainLength) throw new InvalidDataException("Invalid planet clock.");
        for (var i = 0; i < Count; i++)
        {
            var trees = reader.ReadByte();
            var town = reader.ReadByte();
            var water = reader.ReadByte();
            var rain = reader.ReadInt32();
            var blessed = reader.ReadInt32();
            var people = reader.ReadInt32();
            var farm = reader.ReadByte();
            if (trees > 100 || water > 100 || (uint)rain > world.Tick + RainLength || (uint)blessed > rain ||
                (uint)people > 650 || town != Stage(people) || farm > 1 || farm != 0 && town != 0 ||
                trees > 0 && (farm != 0 || town != 0) || !world.Terrain.Habitable(i) && (trees + town + water + farm != 0 || rain != 0))
                throw new InvalidDataException("Impossible planet cell.");
            world.SetForest(i, trees);
            world.SetPopulation(i, people);
            world.Moisture[i] = water;
            world.RainUntil[i] = rain;
            world.BlessedUntil[i] = blessed;
            world.Farms[i] = farm == 1;
        }
        world.ReadOrigins(reader, version);
        if (version < 3) world.InitializeSnow();
        else for (var i = 0; i < Count; ++i)
        {
            if (world.Terrain.HeightAt(i) <= 0) continue;
            world.snow[i] = reader.ReadByte();
            if (world.snow[i] > 100) throw new InvalidDataException("Invalid snow cover.");
        }
        if (version < 4) world.InitializeEcology();
        else for (var i = 0; i < Count; ++i)
        {
            var marine = world.Terrain.HeightAt(i) <= 0;
            if (marine || world.Terrain.Habitable(i)) world.ecology[i] = FoodWeb.Read(reader, marine);
        }
        return world;
    }
}
