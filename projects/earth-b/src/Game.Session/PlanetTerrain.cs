using System;
using System.IO;
using System.IO.Compression;
using EarthB.Core;

namespace EarthB.Session;

// NOAA ETOPO 2022 ice surface. Coordinates are in degrees, heights in meters above the EGM2008 geoid.
public sealed class PlanetTerrain
{
    public const int Width = 4320, Height = 2160;
    private const int W = Biosphere.Width, H = Biosphere.Height;
    private static readonly short[] meters = ReadRelief();
    private static readonly double northPole = PolarMean(0);
    private static readonly double southPole = PolarMean(Height - 1);
    private static readonly float[] heights = CellHeights();
    private readonly int[] fertility = new int[W * H];

    public static ReadOnlySpan<short> Relief => meters;

    public float HeightAt(int cell) => heights[cell];
    public int Fertility(int cell) => fertility[cell];
    public bool Habitable(int cell) => heights[cell] is > 0 and < .63f && cell / W is >= 7 and < H - 7;

    public PlanetTerrain(int seed)
    {
        // Fertility is a game rule. Only vegetation and habitation vary with the seed, never the continents.
        for (var i = 0; i < fertility.Length; i++)
        {
            if (!Habitable(i)) continue;
            var latitude = Math.Abs(90 - (i / W + .5) * 180 / H);
            var equatorial = Math.Max(0, 1 - latitude / 16);
            var dryBelt = Math.Max(0, 1 - Math.Abs(latitude - 26) / 12);
            var variation = Draw.At(seed, 0, 0, i, 608) % 19;
            var climate = 62 + variation + 9 * equatorial - 25 * dryBelt
                - 1.6 * Math.Max(0, latitude - 42) - 52 * heights[i];
            fertility[i] = Math.Clamp((int)climate, 8, 100);
        }
    }

    public static float Elevation(double longitude, double latitude)
    {
        if (!double.IsFinite(longitude)) throw new ArgumentOutOfRangeException(nameof(longitude));
        if (!double.IsFinite(latitude)) throw new ArgumentOutOfRangeException(nameof(latitude));
        if (longitude < -180 || longitude > 180) longitude = Math.IEEERemainder(longitude, 360);
        // Samples are pixel centers. The first and last columns are neighbors across the dateline.
        var x = (longitude + 180) * (Width / 360) - .5;
        var y = (90 - Math.Clamp(latitude, -90, 90)) * (Height / 180) - .5;
        var west = (int)Math.Floor(x);
        var fx = x - west;
        var east = west + 1;
        if (west < 0) west = Width - 1;
        if (east == Width) east = 0;
        double Row(int start) => meters[start + west] * (1 - fx) + meters[start + east] * fx;

        // All meridians meet at each pole. Blend the last half-cell to a single common height.
        if (y < 0) return (float)(Row(0) * (1 + 2 * y) - northPole * 2 * y);
        if (y >= Height - 1)
        {
            var weight = 2 * (y - (Height - 1));
            return (float)(Row((Height - 1) * Width) * (1 - weight) + southPole * weight);
        }
        var north = (int)y;
        var fy = y - north;
        return (float)(Row(north * Width) * (1 - fy) + Row((north + 1) * Width) * fy);
    }

    private static double PolarMean(int row)
    {
        var sum = 0;
        for (var x = 0; x < Width; x++) sum += meters[row * Width + x];
        return (double)sum / Width;
    }

    private static float[] CellHeights()
    {
        var result = new float[W * H];
        for (var y = 0; y < H; y++)
        for (var x = 0; x < W; x++)
        {
            var z = Elevation((x + .5) * 360 / W - 180, 90 - (y + .5) * 180 / H);
            result[y * W + x] = Math.Clamp(z / (z > 0 ? 5000 : 6500), -1, 1);
        }
        return result;
    }

    private static short[] ReadRelief()
    {
        using var resource = typeof(PlanetTerrain).Assembly.GetManifestResourceStream("EarthB.ETOPO2022")
            ?? throw new InvalidDataException("Missing ETOPO 2022 height field.");
        using var input = new GZipStream(resource, CompressionMode.Decompress);
        var result = new short[Width * Height];
        var row = new byte[Width * sizeof(short)];
        for (var y = 0; y < Height; y++)
        {
            var offset = 0;
            while (offset < row.Length)
            {
                var read = input.Read(row, offset, row.Length - offset);
                if (read == 0) throw new InvalidDataException("Truncated ETOPO height field.");
                offset += read;
            }
            var elevation = 0;
            for (var x = 0; x < Width; x++)
            {
                elevation += (short)(row[x * 2] | row[x * 2 + 1] << 8);
                result[y * Width + x] = checked((short)elevation);
            }
        }
        if (input.ReadByte() != -1) throw new InvalidDataException("Unexpected ETOPO data.");
        return result;
    }
}
