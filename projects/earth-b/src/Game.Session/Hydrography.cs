using System;
using System.IO;
using System.IO.Compression;

namespace EarthB.Session;

// Natural Earth 1:10m river and lake coverage, glacier coverage, in that order.
// The coarse ecological cells integrate the very same values the globe samples.
public static class Hydrography
{
    public const int Width = 4320, Height = 2160;
    private static readonly float[] supply = ReadSupply();

    public static float Freshwater(int cell) => supply[cell];

    public static byte[] ReadGrid()
    {
        using var file = typeof(Hydrography).Assembly.GetManifestResourceStream("EarthB.Water")
            ?? throw new InvalidDataException("Missing inland water grid.");
        using var input = new GZipStream(file, CompressionMode.Decompress);
        var bytes = new byte[Width * Height * 2];
        var position = 0;
        while (position < bytes.Length)
        {
            var read = input.Read(bytes, position, bytes.Length - position);
            if (read == 0) throw new InvalidDataException("Truncated inland water grid.");
            position += read;
        }
        if (input.ReadByte() != -1) throw new InvalidDataException("Unexpected inland water data.");
        return bytes;
    }

    private static float[] ReadSupply()
    {
        var bytes = ReadGrid();
        var sums = new int[Biosphere.Width * Biosphere.Height];
        for (var y = 0; y < Height; ++y)
        {
            var row = ((y * 2 + 1) * Biosphere.Height / (2 * Height)) * Biosphere.Width;
            for (var x = 0; x < Width; ++x)
            {
                var water = bytes[(y * Width + x) * 2];
                if (water != 0) sums[row + (2 * x + 1) * Biosphere.Width / (2 * Width)] += water;
            }
        }
        // A relative catchment score, not measured discharge or drinking-water quality.
        var result = new float[sums.Length];
        for (var i = 0; i < sums.Length; i++)
            result[i] = Math.Min(1, sums[i] / 18360f);
        return result;
    }
}
