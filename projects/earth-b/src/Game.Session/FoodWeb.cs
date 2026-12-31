using System;
using System.IO;

namespace EarthB.Session;

// Relative abundance in a patch, not a count of individual animals. All transfers are
// calculated from the previous state, including in cells nobody has ever visited.
public readonly struct FoodWeb(int grass, int flowers, int pollinators, int grazers, int predators,
    int litter, int bacteria, int nutrients, int algae, int plankton, int fish, int oxygen)
{
    public byte Grass { get; } = Limit(grass);
    public byte Flowers { get; } = Limit(flowers);
    public byte Pollinators { get; } = Limit(pollinators);
    public byte Grazers { get; } = Limit(grazers);
    public byte Predators { get; } = Limit(predators);
    public byte Litter { get; } = Limit(litter);
    public byte Bacteria { get; } = Limit(bacteria);
    public byte Nutrients { get; } = Limit(nutrients);
    public byte Algae { get; } = Limit(algae);
    public byte Plankton { get; } = Limit(plankton);
    public byte Fish { get; } = Limit(fish);
    public byte Oxygen { get; } = Limit(oxygen);

    private static byte Limit(int n) => (byte)Math.Clamp(n, 0, 100);
    private static int Change(int value, int target, int rate)
    {
        var gap = Limit(target) - value;
        return value + Math.Clamp((gap + 3 * Math.Sign(gap)) / 4, -rate, rate);
    }

    // Game days compress succession. Soft capacities leave time for a bloom, grazing
    // pressure and decay to peak on different days instead of changing in lockstep.
    public FoodWeb Next(bool marine, int moisture, int warmth, int light, int cover,
        int snow, int runoff, int disturbance, int refuge, int leafFall = 0)
    {
        var growing = Math.Min(moisture, warmth) * (100 - snow) / 100;
        var pollination = Math.Min(Pollinators, Flowers);
        var pasture = Change(Grass, 12 + growing + Nutrients / 3 - cover / 3 -
            Grazers * 2 / 3 - disturbance / 2 - snow / 3, 9);
        var flowers = Change(Flowers, Math.Min(Grass + 6, growing) + pollination / 2 -
            Grazers / 5 - cover / 5 - disturbance / 3, 7);
        var insects = Change(Pollinators, Math.Min(Flowers * 2, warmth) * (65 + light / 2) / 100, 8);
        var grazers = Change(Grazers, Grass + cover / 4 + refuge - Predators * 2 / 3 -
            disturbance - snow / 4, 5);
        var hunters = Change(Predators, Grazers * 3 / 4 + cover / 9 - disturbance / 2, 3);

        // Dead growth, grazing waste and oxygen stress return organic matter to the pool.
        var fall = marine ? 0 : Math.Max(0, Grass - pasture) + Math.Max(0, Flowers - flowers)
            + (cover + Grazers + disturbance) / 18 + Math.Max(0, Grazers - grazers) + leafFall;
        var deadFish = Math.Min(Fish, Math.Max(0, 32 - Oxygen)) / 4;
        var remains = (Algae + Plankton) / 17 + deadFish;
        var breakdown = Math.Min(Litter, 1 + Bacteria * (30 + warmth) / 460);
        var litter = Litter + fall + remains - breakdown - Litter / 12;
        var bacteria = Change(Bacteria, Litter * (45 + warmth) / 90, 9);
        var uptake = (Algae + (marine ? 0 : Grass / 2)) / 12;
        var nutrients = Nutrients + breakdown * 3 / 4 + runoff - uptake - Nutrients / 9;
        var photosynthesis = Math.Min(light, 22 + warmth) * (100 - snow / 2) / 100;
        var algae = Change(Algae, Math.Min(Nutrients + 16, photosynthesis) + 10 - Plankton / 2, 11);
        var plankton = Change(Plankton, Math.Min(Algae * 2, Oxygen + 10) - Fish / 2, 8);
        var fish = Change(Fish, Math.Min(Plankton + insects / 5 + 6, Math.Max(0, Oxygen - 10) * 2), 5);
        var oxygen = Change(Oxygen, 93 + Algae * light / 220 - warmth / 6 -
            Bacteria * 4 / 5 - Fish / 6 - Math.Max(0, Algae - 63) - snow / 5, 10);
        return new FoodWeb(marine ? 0 : pasture, marine ? 0 : flowers, marine ? 0 : insects,
            marine ? 0 : grazers, marine ? 0 : hunters, litter, bacteria, nutrients,
            algae, plankton, fish, oxygen);
    }

    internal FoodWeb Transport(int organic, int dissolved) =>
        new(Grass, Flowers, Pollinators, Grazers, Predators, Litter + organic, Bacteria,
            Nutrients + dissolved, Algae, Plankton, Fish, Oxygen);

    internal void Write(BinaryWriter writer, bool marine)
    {
        if (!marine)
        {
            writer.Write(Grass);
            writer.Write(Flowers);
            writer.Write(Pollinators);
            writer.Write(Grazers);
            writer.Write(Predators);
        }
        writer.Write(Litter);
        writer.Write(Bacteria);
        writer.Write(Nutrients);
        writer.Write(Algae);
        writer.Write(Plankton);
        writer.Write(Fish);
        writer.Write(Oxygen);
    }

    internal static FoodWeb Read(BinaryReader reader, bool marine)
    {
        int Index()
        {
            var value = reader.ReadByte();
            return value <= 100 ? value : throw new InvalidDataException("Invalid ecosystem index.");
        }
        return new FoodWeb(marine ? 0 : Index(), marine ? 0 : Index(), marine ? 0 : Index(),
            marine ? 0 : Index(), marine ? 0 : Index(), Index(), Index(), Index(), Index(), Index(), Index(), Index());
    }
}

public sealed partial class Biosphere
{
    private readonly FoodWeb[] ecology = new FoodWeb[Count];

    public FoodWeb EcologyAt(int cell)
    {
        if ((uint)cell >= Count) throw new ArgumentOutOfRangeException(nameof(cell));
        return ecology[cell];
    }

    private void InitializeEcology()
    {
        for (var i = 0; i < Count; ++i)
        {
            var marine = Terrain.HeightAt(i) <= 0;
            if (!marine && !Terrain.Habitable(i)) continue;
            var habitat = marine ? 0 : Math.Max(0, Moisture[i] + 13 - snow[i] / 2 - Forest[i] / 4);
            var fertility = marine ? 14 + Roll(i, 720, 23) : 12 + Terrain.Fertility(i) / 3;
            ecology[i] = new FoodWeb(habitat, habitat * 2 / 3, habitat / 2, habitat / 2, habitat / 4,
                fertility, fertility * 3 / 4, fertility, fertility + 5, fertility, fertility, 85);
        }
    }

    // Spread work over a day. Dispersal samples one adjacent refuge per day in a
    // reproducible order. Ocean patches receive upwelling instead of land runoff.
    private void CycleLife(int i, bool marine)
    {
        var weather = WeatherAt(i);
        var warmth = Math.Clamp((int)(weather.Temperature * 3.3f + 13), 0, 100);
        var light = 100 - (int)(weather.Cover * 55);
        if (marine)
        {
            var upwelling = 4 + (int)(Math.Abs(weather.WindZ) / 3);
            ecology[i] = ecology[i].Next(true, 0, warmth, light, 0, 0, upwelling, 0, 0);
            return;
        }
        var neighbor = Neighbor(i, (Tick / TicksPerDay + i) % 8);
        var refuge = ecology[neighbor].Grazers / 7;
        var clearing = Farms[i] ? 32 : Town[i] * 18;
        var runoff = 3 + (int)(weather.Precipitation * (Farms[i] ? 13 : 5)) + Moisture[i] / 25;
        var day = (Tick / TicksPerDay + (i / Width < Height / 2 ? 0 : 36)) % 72;
        var autumn = day is >= 17 and <= 25 && Math.Abs(i / Width - Height / 2) >= 8;
        var leafFall = autumn ? Forest[i] / 14 : 0;
        ecology[i] = ecology[i].Next(false, Moisture[i], warmth, light, Forest[i], snow[i], runoff, clearing, refuge, leafFall);
    }
}
