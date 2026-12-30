using System;

namespace EarthB.Session;

public enum SkyKind { Clear, Cloudy, Fog, Rain, Storm, Snow, Blizzard, Dust }

// Celsius, sea-level hPa and wind in m/s (+X east, +Z south). Other values are fractions.
public readonly struct WeatherState
{
    public SkyKind Kind { get; }
    public float Temperature { get; }
    public float Cover { get; }
    public float Precipitation { get; }
    public float WindX { get; }
    public float WindZ { get; }
    public float Fog { get; }
    public float SnowPack { get; }
    public float Pressure { get; }

    internal WeatherState(SkyKind kind, float temperature, float cover, float precipitation,
        float windX, float windZ, float fog, float snowPack, float pressure)
    {
        Kind = kind;
        Temperature = temperature;
        Cover = cover;
        Precipitation = precipitation;
        WindX = windX;
        WindZ = windZ;
        Fog = fog;
        SnowPack = snowPack;
        Pressure = pressure;
    }
}

public sealed partial class Biosphere
{
    private const int Year = 72 * TicksPerDay;
    private readonly byte[] snow = new byte[Count];

    // Phase is in 1/4096 turns. Every longitudinal wave wraps at the date line.
    private static readonly float[] wave = Waves();

    private static float[] Waves()
    {
        var result = new float[4096];
        for (var i = 0; i < result.Length; ++i)
            result[i] = (float)Math.Sin(i * (2 * Math.PI / result.Length));
        return result;
    }

    private static float Sin(int angle) => wave[angle & 4095];
    private static float Cos(int angle) => Sin(angle + 1024);
    private static float Unit(float value) => Math.Clamp(value, 0f, 1f);

    // An observation has no side effects. The moving atmosphere is reconstructed from
    // seed and time, while the ground remembers precipitation even after a front passes.
    public WeatherState WeatherAt(int cell)
    {
        if ((uint)cell >= Count) throw new ArgumentOutOfRangeException(nameof(cell));
        var x = cell % Width;
        var y = cell / Width;
        var latitude = (Height - 1 - 2 * y) / (float)Height;
        var north = latitude > 0 ? 1 : -1;
        var lat = Math.Abs(latitude);
        var elevation = Terrain.HeightAt(cell);
        var ocean = elevation <= 0;
        var altitude = Math.Max(elevation, 0);
        var summer = north * Cos(Tick % Year * 4096 / Year);
        var daylight = Cos(Tick * 512 + x * 32 + 576);
        var tropics = Unit(1 - lat * 4);
        var dry = Unit(1 - Math.Abs(lat - .30f) * 7);
        var trades = Unit((.38f - lat) * 10);

        // Westward tropical disturbances and eastward midlatitude fronts meander
        // across the same continuous pressure field. Smaller cells carry showers.
        var seed = unchecked((Seed * 751 + 2816) ^ (Seed >> 12));
        var bend = y * 192 + Tick * 7 + seed;
        var a = x * 224 - Tick * 53 + (int)(470 * Sin(bend)) + seed;
        var b = x * 192 + Tick * 41 - y * 144 - seed;
        var c = x * 448 - y * 160 - Tick * 79 + seed * 3;
        var d = x * 736 + y * 480 + Tick * 113 - seed * 7;
        var low = .53f * ((1 - trades) * Sin(a) + trades * Sin(b)) + .31f * Sin(c) + .16f * Sin(d);
        var pressure = 1014 - 23 * low + 4 * dry - 3 * tropics;
        var windX = 6 - 11 * trades + 4 * north * Cos(c) - 3 * north * Cos(bend) * Cos(a);
        var windZ = north * (6 * ((1 - trades) * Cos(a) + trades * Cos(b)) + 5 * Cos(c) + 2 * Cos(d));
        var speed2 = windX * windX + windZ * windZ;
        var temperature = 29 - 55 * lat * (.43f + .57f * lat) - 31 * altitude
            + summer * Unit(2 * lat) * (ocean ? 7 : coast[cell] ? 15 : 18)
            + daylight * (ocean ? 1 : 3.5f) - low * 2;
        var cover = Unit(.43f + .76f * low + .1f * tropics - .18f * dry + (ocean ? .07f : 0));
        var forced = BlessedUntil[cell] > Tick;
        if (forced) cover = 1;
        var precipitation = forced ? 1 : Unit((cover - .68f) * 3.1f);
        var fog = Unit((1 - speed2 / 40) * (1 - daylight) *
            (ocean ? .7f : .15f + Moisture[cell] / 100f));
        SkyKind kind;
        if (precipitation > 0 && temperature <= 0)
            kind = speed2 > 95 ? SkyKind.Blizzard : SkyKind.Snow;
        else if (precipitation > 0)
            kind = precipitation > .53f && temperature > 12 && low > .55f ? SkyKind.Storm : SkyKind.Rain;
        else if (!ocean && temperature > 15 && speed2 > 78 && Moisture[cell] < 26 && Forest[cell] < 20)
            kind = SkyKind.Dust;
        else if (fog > .52f) kind = SkyKind.Fog;
        else kind = cover > .48f ? SkyKind.Cloudy : SkyKind.Clear;
        return new WeatherState(kind, temperature, cover, precipitation, windX, windZ, fog,
            snow[cell] / 100f, pressure);
    }

    private void InitializeSnow()
    {
        for (var i = 0; i < Count; ++i)
            if (Terrain.HeightAt(i) > 0)
                snow[i] = (byte)Math.Clamp(-3 * WeatherAt(i).Temperature, 0, 100);
    }

    // Each patch is sampled twice per game day. Frozen water is released gradually on warm days.
    private int MeltOrAccumulate(int i, WeatherState sky)
    {
        if (sky.Temperature <= 0)
        {
            snow[i] = (byte)Math.Min(100, snow[i] + (int)(14 * sky.Precipitation + .5f));
            return 0;
        }
        var melt = Math.Min(snow[i], 1 + (int)sky.Temperature);
        snow[i] -= (byte)melt;
        return melt;
    }

    private int SoilWater(int i, int target, WeatherState sky)
    {
        var melt = MeltOrAccumulate(i, sky);
        if (sky.Precipitation > 0 && BlessedUntil[i] <= Tick)
            RainUntil[i] = Math.Max(RainUntil[i], Tick + 4);
        // Shallow groundwater buffers the dry season near lakes and rivers.
        target += (int)(Hydrography.Freshwater(i) * Math.Clamp(60 - target, 0, 24));
        if (BlessedUntil[i] > Tick && sky.Temperature > 0) target = 100;
        var rain = sky.Temperature > 0 ? (int)(sky.Precipitation * 5 + .5f) : 0;
        var drying = sky.Kind == SkyKind.Dust ? 3 : sky.Temperature > 30 && sky.Cover < .3f ? 1 : 0;
        var water = Moisture[i] + Math.Clamp(target - Moisture[i], -3, 3);
        return Math.Clamp(water + rain + melt - drying, 0, 100);
    }
}
