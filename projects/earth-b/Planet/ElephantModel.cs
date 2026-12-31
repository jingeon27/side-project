using Godot;

namespace EarthB.Planet;

internal partial class ElephantHerd
{
    // The bind pose faces +Z. Sections describe centres and half axes in millimetres.
    // The calf has a domed forehead, relatively larger eyes, rounder ears and no ivory.
    private readonly record struct Section(float Y, float Z, float Radius, float Depth, float Joint = 0)
    {
        internal Vector4 Shape => new(Y, Z, Radius, Depth);
    }

    private readonly record struct Vertex(Vector3 P, Color Dye, int Joint, int Next, float Weight, float Surface);
    private const float SkinSurface = 0, Fold = 1, Shell = 2, Ivory = 3, Eye = 4, Hair = 5, Nail = 6;
    private sealed class Model(bool young)
    {
        private readonly List<Vector3> positions = [], normals = [];
        private readonly List<Vector2> uv = [], finish = [];
        private readonly List<Color> colors = [];
        private readonly List<int> bones = [], indices = [];
        private readonly List<float> weights = [];
        private readonly Color skin = new(young ? "90847c" : "827c77");
        private static readonly Color Clay = new("9f7c60"), Shade = new("564c4a"), Black = new("241e1e");

        internal ArrayMesh Build()
        {
            // High rump and shoulder separated by the shallow dip of an African elephant's spine.
            Loft(56, Body, 0, false, SkinSurface, (p, s) =>
            {
                var top = Mathf.SmoothStep(.53f, 1, s);
                var shade = .31f * Mathf.SmoothStep(.12f, .98f, -s);
                return skin.Lerp(Clay, .15f + .34f * top).Darkened(shade);
            },
                new(1810, -1718, 6, 8), new(1830, -1664, 310, 340), new(1850, -1510, 536, 581),
                new(1865, -1210, 696, 763), new(1845, -950, 762, 786), new(1780, -545, 807, 760),
                new(1720, -147, 844, 749), new(1735, 251, 841, 801), new(1810, 617, 772, 857),
                new(1882, 885, 719, 824), new(1910, 1120, 605, 663, .08f), new(2045, 1375, 420, 401, .42f),
                new(2095, 1510, 135, 172, .75f));
            for (var i = 0; i < 4; i++) Limb(i);
            Face();
            Nose();
            SwitchTail();
            Forage();
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = positions.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = finish.ToArray();
            arrays[(int)Mesh.ArrayType.Bones] = bones.ToArray();
            arrays[(int)Mesh.ArrayType.Weights] = weights.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
            var result = new ArrayMesh();
            result.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            return result;
        }

        private void Limb(int index)
        {
            var front = index < 2;
            var joint = Legs + index * 3;
            var x = LegRoot(index).X;
            Color Mud(Vector3 p, float s)
            {
                var dust = .78f - .66f * Mathf.SmoothStep(.12f, .75f, p.Y + .057f * Mathf.Sin(21 * p.X + 10 * p.Z));
                return skin.Lerp(Clay, dust).Darkened(.07f + .19f * Mathf.SmoothStep(.45f, .98f, p.Y) * (1 - Mathf.Abs(p.X)));
            }
            // Flesh over the scapula narrows into a column. The heel fans out behind
            // the toenails to form the compliant foot pad that supports the weight.
            Loft(32, joint, x, true, Fold, Mud,
                new(2280, front ? 792 : -977, 126, 183, -1), new(1940, front ? 839 : -1030, 319, 460, -.82f),
                new(1540, front ? 833 : -1025, 356, 468, -.2f), new(1230, front ? 763 : -941, 307, 360),
                new(1010, front ? 730 : -858, 245, 288, .08f), new(848, front ? 783 : -830, 212, 237, .52f),
                new(661, front ? 877 : -949, 192, 208, 1), new(440, front ? 926 : -1070, 179, 193, 1),
                new(276, front ? 941 : -1080, 189, 197, 1.24f), new(166, front ? 953 : -1050, 205, 226, 1.89f),
                new(58, front ? 960 : -1032, 225, 250, 2), new(12, front ? 962 : -1030, 208, 236, 2),
                new(0, front ? 962 : -1030, 175, 192, 2), new(0, front ? 962 : -1030, 9, 12, 2));
            var nails = front ? 4 : 3;
            for (var i = 0; i < nails; i++)
            {
                var angle = (i - (nails - 1) * .5f) * .50f;
                var normal = new Vector3(Mathf.Sin(angle), .13f, Mathf.Cos(angle));
                var basePoint = Foot(index) + normal * .225f + Vector3.Up * .037f;
                Oval(basePoint, new(.043f, .051f, .016f), normal, joint + 2, new("98846d"), Nail);
            }
        }

        private void Face()
        {
            Color Skull(Vector3 p, float s)
            {
                var light = Mathf.SmoothStep(2.18f, 2.8f, p.Y);
                return skin.Lerp(Clay, .28f * light).Darkened(.19f * Mathf.SmoothStep(.32f, 1, -s));
            }
            Loft(48, Head, 0, false, SkinSurface, Skull,
                new(2180, 893, 226, 208), new(2194, 1050, 465, 430), new(2214, 1245, 562, 570),
                new(2248, 1460, 577, young ? 699 : 612), new(2242, 1645, 520, young ? 659 : 583),
                new(2263, 1828, 451, 504), new(2280, 1956, 373, 391), new(2283, 2073, 299, 280),
                new(2277, 2230, 142, 155), new(2267, 2267, 6, 10));
            Oval(new(0, 1.662f, 1.742f), new(.199f, .052f, .145f), Vector3.Back, Head, new("462d2a"), Fold);
            Loft(24, Jaw, 0, false, Fold, (_, s) => Shade.Lerp(skin, .51f + .21f * s),
                new(1727, 1334, 200, 120), new(1635, 1520, 330, 147), new(1598, 1716, 254, 105),
                new(1610, 1851, 150, 90), new(1654, 1943, 11, 16));
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? -1 : 1;
                EarFan(i, side);
                var n = new Vector3(.77f * side, .04f, .64f).Normalized();
                var eye = EyeCenter(side);
                var radius = young ? .061f : .047f;
                Oval(eye - n * .038f, new(.142f, .084f, .069f), n, Head, Shade, Fold);
                Oval(eye + n * .014f, new(radius * 1.2f, radius * .81f, .032f), n, Eyes + i, Black, Eye);
                Oval(eye + n * .041f, new(radius * .51f, radius * .51f, .011f), n, Eyes + i, new("643e22"), Eye);
                Oval(eye + n * .049f, new(radius * .31f, radius * .37f, .006f), n, Eyes + i, new("120d09"), Eye);
                Oval(eye + n * .054f + new Vector3(-.007f, .012f, 0), new(.007f, .006f, .004f), n, Eyes + i, new("e9d9b6"), Eye);
                Oval(eye + new Vector3(-side * .003f, .087f, -.007f), new(.129f, .039f, .052f), n, Head, skin, SkinSurface);
                for (var j = 0; j < 6; j++)
                {
                    var a = (j - 2.5f) * .014f;
                    var lid = eye + n * .035f + new Vector3(a * side, radius * .68f - 10 * a * a, -a);
                    Reed(lid, lid + n * .03f, lid + n * .04f + Vector3.Up * .012f, .0025f, Eyes + i, Black);
                }
                if (!young) Tusk(side);
            }
            var tufts = young ? 54 : 15;
            for (var i = 0; i < tufts; i++)
            {
                var x = .218f * Mathf.Sin(i * 4.7f);
                var z = .157f * Mathf.Sin(i * 1.77f);
                var root = new Vector3(x, (young ? 2.937f : 2.849f) - x * x * .95f - z * z * 1.7f, 1.462f + z);
                Reed(root, root + new Vector3(.012f, .029f, 0), root + new Vector3(.02f, .04f + .017f * Mathf.Sin(i), -.032f), .003f, Head, Shade);
            }
        }

        private void Tusk(int side)
        {
            var root = new Vector3(side * .266f, 1.941f, 1.822f);
            var control = root + new Vector3(side * .194f, -.967f, .643f);
            var tip = root + new Vector3(side * (.376f + .014f * side), -.425f + .048f * side, 1.225f + .049f * side);
            Patch(24, 58, (a, t) =>
            {
                var axis = (control - root).Lerp(tip - control, t).Normalized();
                var up = axis.Cross(Vector3.Right).Normalized();
                var center = root.Lerp(control, t).Lerp(control.Lerp(tip, t), t);
                var socket = 1 - Mathf.SmoothStep(.13f, .232f, t);
                var ivory = new Color("b08b5c").Lerp(new("efdfba"), Mathf.SmoothStep(.17f, .58f, t));
                var radius = (.003f + .116f * Mathf.Pow(1 - t, .66f) + (.063f + .049f * (1 - Mathf.SmoothStep(.013f, .112f, t))) * socket) * (1 + .017f * Mathf.Cos(a * 8));
                var p = center + radius * (Mathf.Cos(a) * up.Cross(axis) + Mathf.Sin(a) * up);
                return Solid(p, ivory.Lerp(skin.Darkened(.10f), socket), Head, t < .17f ? Fold : Ivory);
            });
        }

        private void EarFan(int i, int side)
        {
            // A broad, turned-over upper rim and a narrow trailing lobe wrap back around
            // the shoulder. The soft margin follows the cartilaginous root with a delay.
            var start = Ears + 2 * i;
            Section[] shape = [
                new(2780,823,8,12), new(2756,933,344,31), new(2665,1022,556,66),
                new(2475,1062,677,91), new(2180,1033,666,88), new(1943,949,538,72),
                new(1697,879,365,53), new(1454,775,218,47), new(1336,764,120,30), new(1307,739,9,7)];
            Patch(64, 58, (angle, t) =>
            {
                var r = Interpolate(shape, t, out _);
                var x = .001f * (r.Y + side * r.Z * Mathf.Cos(angle));
                var y = r.X * .001f;
                var v = (x - .47f) / 1.24f;
                var rim = Mathf.Pow(Mathf.Abs(Mathf.Cos(angle)), 6);
                x += v * rim * (.018f * Mathf.Sin(31 * y + side) + .009f * Mathf.Cos(54 * y));
                var crease = .034f * Mathf.Sin(10 * y + 3 * x) + .015f * Mathf.Sin(17 * y - x * 7);
                var z = 1.382f - .68f * v * v - .22f * (2.57f - y) + .053f * Mathf.Sin(8 * v + y)
                    + v * crease + Mathf.Sin(angle) * .001f * r.W - .123f * Mathf.SmoothStep(2.58f, 2.79f, y);
                var p = new Vector3(x * side, y, z);
                if (young) p = EarRoot(side) + (p - EarRoot(side)) * new Vector3(.81f, .79f, 1);
                var hue = skin.Lerp(new("a37260"), .13f + .28f * rim + .10f * Mathf.Sin(angle));
                var color = hue.Darkened(.06f + .22f * (1 - Mathf.SmoothStep(.06f, .51f, v)));
                return new Vertex(p, color, start, start + 1, Mathf.SmoothStep(.11f, .87f, v + t * .19f), Shell);
            });
        }

        private void Nose()
        {
            // The bridge grows out of the forehead. Starting the first ring inside
            // the skull prevents a flat cut across the brow as the trunk swings.
            Patch(36, 168, (a, v) =>
            {
                var t = (v * 168 - 14) / 154;
                if (t < 0)
                {
                    var bridge = Mathf.Clamp((v * 168) / 14, 0, 1);
                    var extent = Mathf.Sin(bridge * Mathf.Pi * .5f);
                    var center = RestNose(0) + new Vector3(0, .325f * (1 - bridge), -.248f * (1 - extent));
                    var rim = new Vector3(Mathf.Cos(a), 0, 1.04f * Mathf.Sin(a));
                    var width = .146f + .144f * extent;
                    var vertex = center + width * rim * (1 + .026f * Mathf.Cos(3 * a));
                    return new Vertex(vertex, skin.Lerp(Clay, .13f), Head, Trunk,
                        Mathf.SmoothStep(.19f, 1, bridge), Fold);
                }
                var joint = t * Links;
                var lo = Math.Min((int)joint, Links - 1);
                var band = t * 41 + .18f * Mathf.Sin(2 * a + t * 14) + .07f * Mathf.Cos(t * 32);
                var fold = Mathf.Pow(.5f + .5f * Mathf.Cos(Mathf.Tau * band), 3) * Mathf.SmoothStep(0, .123f, t);
                var radius = (.075f + .215f * Mathf.Pow(1 - t, 1.57f) + .026f * Mathf.SmoothStep(.945f, 1, t))
                    * (1 + .026f * Mathf.Cos(3 * a) - .049f * fold);
                var p = RestNose(joint) + radius * new Vector3(Mathf.Cos(a), 0, 1.04f * Mathf.Sin(a));
                var dye = skin.Lerp(Clay, .13f + .29f * t).Darkened(.145f * fold + .112f * t);
                return new Vertex(p, dye, Trunk + lo, Trunk + lo + 1, joint - lo, Fold);
            });
            var tip = RestNose(Links);
            Oval(tip, new(.103f, .033f, .107f), Vector3.Back, Trunk + Links, skin.Darkened(.1f), Fold);
            for (var side = -1; side <= 1; side += 2)
            {
                Oval(tip + new Vector3(.041f * side, -.029f, 0), new(.026f, .009f, .04f), Vector3.Back, Trunk + Links, Black, Hair);
                Oval(tip + new Vector3(0, -.029f, .083f * side), new(.045f, .049f, .022f), Vector3.Back, Trunk + Links, skin, Fold);
            }
        }

        private void Forage()
        {
            for (var i = 0; i < 23; i++)
            {
                var side = i % 2 == 0 ? -1 : 1;
                var y = .037f * Mathf.Sin(2.73f * i);
                var z = .049f * Mathf.Cos(3.89f * i);
                var root = new Vector3(0, y * .31f, z * .46f);
                var stem = new Vector3(.132f * side, y + .042f, z);
                var end = new Vector3(side * (.235f + .105f * Mathf.Sin(.81f * i)), y - .047f, 1.64f * z);
                var straw = new Color("837039").Lerp(new("c2ae63"), .52f + .44f * Mathf.Sin(4.2f * i));
                Reed(root, stem, end, .009f, Bundle, straw);
            }
            for (var i = 0; i < Drops; i++)
                Oval(Vector3.Zero, new(.013f, .021f, .013f), Vector3.Back, Bundle + i + 1, new("c2dbe3"), Eye);
        }

        private void SwitchTail()
        {
            Loft(15, Tail, 0, true, Fold, (_, _) => skin,
                new(2288, -1498, 82, 67), new(2110, -1673, 64, 71), new(1814, -1778, 41, 43),
                new(1360, -1803, 28, 33, .32f), new(915, -1807, 22, 26, 1), new(773, -1810, 38, 30, 1));
            for (var i = 0; i < 36; i++)
            {
                var axis = new Vector3(Mathf.Sin(i * 1.83f), 0, Mathf.Cos(i * 1.83f));
                var basePoint = new Vector3(0, .812f, -1.81f) + .017f * axis;
                Reed(basePoint, basePoint + .032f * axis + Vector3.Down * .12f,
                    basePoint + .061f * axis + Vector3.Down * (.24f + .082f * Mathf.Sin(i)), .012f, Tail + 1, Black);
            }
        }

        private static Vertex Solid(Vector3 p, Color c, int bone, float material) => new(p, c, bone, bone, 0, material);

        private void Reed(Vector3 a, Vector3 b, Vector3 c, float radius, int bone, Color dye)
        {
            Patch(5, 4, (angle, t) =>
            {
                var n = (b - a).Lerp(c - b, t).Normalized();
                var u = n.Cross(Vector3.Right).Normalized();
                var rim = u * Mathf.Cos(angle) + n.Cross(u) * Mathf.Sin(angle);
                var center = a.Lerp(b, t).Lerp(b.Lerp(c, t), t);
                return Solid(center + radius * rim * (1.003f - t), dye, bone, Hair);
            });
        }

        private void Oval(Vector3 center, Vector3 radius, Vector3 facing, int bone, Color dye, float material)
        {
            var n = facing.Normalized();
            var u = Vector3.Up.Cross(n).Normalized();
            var v = n.Cross(u);
            Patch(16, 10, (angle, t) =>
            {
                var latitude = (t - .5f) * (Mathf.Pi - .002f);
                var rim = u * (radius.X * Mathf.Cos(angle)) + v * (radius.Y * Mathf.Sin(angle));
                var p = center + Mathf.Cos(latitude) * rim + n * (radius.Z * Mathf.Sin(latitude));
                return Solid(p, dye, bone, material);
            });
        }

        private static Vector4 Interpolate(Section[] profile, float t, out float bone)
        {
            var k = t * (profile.Length - 1);
            var i = Math.Min((int)k, profile.Length - 2);
            var a = profile[i];
            var b = profile[i + 1];
            bone = Mathf.Lerp(a.Joint, b.Joint, k - i);
            return a.Shape.CubicInterpolate(b.Shape, profile[Math.Max(0, i - 1)].Shape,
                profile[Math.Min(profile.Length - 1, i + 2)].Shape, k - i);
        }

        private void Loft(int sides, int first, float offset, bool descending, float material,
            Func<Vector3, float, Color> dye, params Section[] profile)
        {
            Patch(sides, 4 * (profile.Length - 1), (angle, t) =>
            {
                var section = Interpolate(profile, t, out var bone);
                var s = Mathf.Sin(angle);
                var p = new Vector3(offset + .001f * section.Z * Mathf.Cos(angle), .001f * section.X, .001f * section.Y)
                    + (descending ? Vector3.Back : Vector3.Up) * (.001f * section.W * s);
                var lo = Mathf.FloorToInt(bone);
                var joint = lo < 0 ? Body : first + lo;
                return new Vertex(p, dye(p, s), joint, bone == lo ? joint : first + lo + 1, bone - lo, material);
            });
        }

        // UV and UV2 retain the original three coordinates so wrinkles move with the
        // skinned surface. Ring normals wrap continuously without a longitudinal seam.
        private void Patch(int sides, int rows, Func<float, float, Vertex> sample)
        {
            var first = positions.Count;
            for (var row = 0; row <= rows; row++)
                for (var col = 0; col < sides; col++)
                {
                    var v = sample(Mathf.Tau * col / sides, row / (float)rows);
                    positions.Add(v.P);
                    colors.Add(v.Dye);
                    uv.Add(new(v.P.X, v.P.Y));
                    finish.Add(new(v.P.Z, v.Surface));
                    bones.Add(v.Joint); bones.Add(v.Next); bones.Add(0); bones.Add(0);
                    weights.Add(1 - v.Weight); weights.Add(v.Weight); weights.Add(0); weights.Add(0);
                }
            for (var row = 0; row <= rows; row++)
            {
                var start = first + row * sides;
                for (var col = 0; col < sides; col++)
                {
                    var k = start + col;
                    var next = start + (col + 1) % sides;
                    var around = positions[next] - positions[start + (col + sides - 1) % sides];
                    var along = positions[row < rows ? k + sides : k] - positions[row == 0 ? k : k - sides];
                    normals.Add(around.Cross(along).Normalized());
                    if (row == 0) continue;
                    indices.Add(k - sides); indices.Add(k); indices.Add(next - sides);
                    indices.Add(next - sides); indices.Add(k); indices.Add(next);
                }
            }
        }
    }
}
