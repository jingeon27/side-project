using Godot;
using System.Runtime.InteropServices;

namespace EarthB.Planet;

// Resample the actual terrain triangles once. Fish, reeds and the water shader all
// see the same half-metre depth grid, independent of the camera or other objects.
internal sealed class LakeBed
{
    private const int Side = 256;
    private readonly float[] floor = new float[Side * Side];

    public LakeBed(Vector3[] vertices, int stride)
    {
        Span<int> baseIndex = stackalloc int[Side];
        Span<float> factor = stackalloc float[Side];
        var left = 0;
        for (var k = 0; k < Side; k++)
        {
            var value = (k + .5f - Side / 2) * .5f;
            while (vertices[left + 1].X < value) left++;
            baseIndex[k] = left;
            factor[k] = Mathf.InverseLerp(vertices[left].X, vertices[left + 1].X, value);
        }
        for (var z = 0; z < Side; z++)
        for (var x = 0; x < Side; x++)
        {
            var a = baseIndex[z] * stride + baseIndex[x];
            var corner = vertices[a].Y;
            var along = factor[x];
            var across = factor[z];
            var middle = along > across ? vertices[a + 1].Y : vertices[a + stride].Y;
            floor[z * Side + x] = corner * (1 - Math.Max(along, across)) +
                middle * Math.Abs(along - across) + vertices[a + stride + 1].Y * Math.Min(along, across);
        }
    }

    public float At(Vector2 p)
    {
        var u = p.X * 2 + 127.5f;
        var v = p.Y * 2 + 127.5f;
        if (u < 0 || u >= Side - 1 || v < 0 || v >= Side - 1) return 100;
        var index = (int)v * Side + (int)u;
        var fx = u - (int)u;
        return Mathf.Lerp(Mathf.Lerp(floor[index], floor[index + 1], fx),
            Mathf.Lerp(floor[index + Side], floor[index + Side + 1], fx), v - (int)v);
    }

    public ImageTexture Texture()
    {
        var bytes = new byte[floor.Length * 2];
        var half = MemoryMarshal.Cast<byte, Half>(bytes);
        for (var i = 0; i < half.Length; i++) half[i] = (Half)floor[i];
        using var image = Image.CreateFromData(Side, Side, false, Image.Format.Rh, bytes);
        return ImageTexture.CreateFromImage(image);
    }
}
