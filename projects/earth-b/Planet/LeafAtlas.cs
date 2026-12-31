using Godot;

namespace EarthB.Planet;

// Two species, each with a close leaf and a spray for the crown. Each lobe is
// grown outwards from its petiole. R stores relief, G the individual leaf's
// maturation offset, B the raised veins, and A the serrated silhouette.
internal static class LeafAtlas
{
    private const int Tile = 256, Size = Tile * 2;
    private static readonly Lazy<byte[]> Pixels = new(Paint);

    internal static Texture2D Create()
    {
        using var image = Image.CreateFromData(Size, Size, false, Image.Format.Rgba8, Pixels.Value);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static byte[] Paint()
    {
        var data = new byte[Size * Size * 4];
        var random = new Random(74239);
        float R(float a, float b) => a + (b - a) * random.NextSingle();
        for (var species = 0; species < 2; species++)
        {
            var silver = species == 1;
            Leaf(new Vector2(.5f, .06f), 0, .89f, true);
            Stem(new Vector2(.5f, 0), new Vector2(.5f, .78f), .008f);
            for (var j = 0; j < 33; j++)
            {
                var t = j / 33f;
                var side = (j % 2 == 0 ? 1 : -1);
                var spread = .203f * Mathf.Sin(t * Mathf.Pi);
                var reach = j % 5 == 3 ? .05f : R(.12f, 1.16f);
                var root = new Vector2(.5f + side * spread * reach, .086f + t * .65f + R(-.01f, .027f));
                Stem(new Vector2(.5f, root.Y - .069f), root, .0042f);
                Leaf(root, side * R(.41f, 1.47f) * (1 - .52f * t), R(.17f, .278f), false);
            }

            void Stem(Vector2 start, Vector2 end, float width)
            {
                var delta = end - start;
                var normal = new Vector2(-delta.Y, delta.X).Normalized() * width;
                var steps = (int)(delta.Length() * Tile * 2) + 1;
                for (var j = 0; j <= steps; j++)
                    for (var k = -2; k <= 2; k++)
                    {
                        var point = (start + delta * (j / (float)steps) + normal * (k * .5f)) * Tile;
                        var offset = 4 * ((Tile + (int)point.Y) * Size + species * Tile + (int)point.X);
                        data[offset] = 77; data[offset + 1] = 138; data[offset + 2] = 30; data[offset + 3] = 255;
                    }
            }

            void Leaf(Vector2 root, float angle, float length, bool single)
            {
                var axis = new Vector2(MathF.Sin(angle), MathF.Cos(angle));
                var center = root + axis * (length * (silver ? .105f : .36f));
                var age = R(.04f, .97f);
                Lobe(root, center - root, .009f * length, true);
                if (silver) Lobe(center, axis * (length * .89f), length * .351f, false);
                else
                {
                    for (var lobe = -3; lobe <= 3; lobe++)
                    {
                        var index = Math.Abs(lobe);
                        var width = (index == 0 ? .143f : index == 1 ? .13f : .108f) * length;
                        var direction = axis.Rotated(lobe * .647f + R(-.036f, .036f));
                        var reach = (index switch { 0 => .64f, 1 => .551f, 2 => .444f, _ => .294f }) * length;
                        Lobe(center, direction * reach, width, false);
                    }
                }

                void Lobe(Vector2 from, Vector2 delta, float breadth, bool stem)
                {
                    var extent = delta.Length();
                    var forward = delta / extent;
                    var side = new Vector2(-forward.Y, forward.X);
                    var end = from + delta;
                    var min = ((from.Min(end) - Vector2.One * breadth) * Tile).Floor().Max(Vector2.One * 3);
                    var max = ((from.Max(end) + Vector2.One * breadth) * Tile).Ceil().Min(Vector2.One * (Tile - 4));
                    for (var y = (int)min.Y; y <= max.Y; y++)
                        for (var x = (int)min.X; x <= max.X; x++)
                        {
                            var point = new Vector2(x + .5f, y + .5f) / Tile - from;
                            var t = point.Dot(forward) / extent;
                            if (t is < 0 or > 1) continue;
                            var u = point.Dot(side) / breadth;
                            var radius = MathF.Abs(u);
                            var profile = (.08f + t) * (1 - t) * (silver ? 4.14f - 1.26f * t : 3.63f);
                            var vein = t - radius * (silver ? .291f : .196f);
                            var teeth = Mathf.PosMod(vein * (silver ? 12 : 8), 1);
                            var margin = profile * (.91f + .09f * teeth);
                            if (radius > (stem ? 1 : margin)) continue;
                            var raised = stem ? .8f : Math.Max(1 - Math.Min(1, radius * 23), (.045f > MathF.Abs(teeth - .5f) ? .46f : 0));
                            var index = 4 * ((y + (single ? 0 : Tile)) * Size + x + species * Tile);
                            var relief = .65f + .18f * t - .09f * radius + .049f * u + R(-.024f, .024f);
                            data[index] = (byte)(255 * relief);
                            data[index + 1] = (byte)(255 * age);
                            data[index + 2] = (byte)(255 * raised);
                            data[index + 3] = 255;
                        }
                }
            }
        }
        return data;
    }
}
