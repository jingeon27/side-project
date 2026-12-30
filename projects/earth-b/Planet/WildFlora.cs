using Godot;
using static EarthB.Planet.Landscape;
using static Godot.Mathf;

namespace EarthB.Planet;

// A few detailed meshes per habitat. The individual plants carry their own tint,
// wind phase and germination threshold, so growing a forest never rebuilds a mesh.
internal static class WildFlora
{
    public static ShaderMaterial? Plant(Node3D parent, Landscape ground, Biome habitat)
    {
        if (habitat is not (Biome.Desert or Biome.Savanna or Biome.Rainforest)) return null;
        var foliage = Shader("wildflora");
        var nursery = new Nursery(ground, habitat);
        nursery.Scatter();
        nursery.Draw(parent, foliage);
        return foliage;
    }

    private enum Form { Palm, Banana, Agave, Yucca, Canopy, Thicket, Distant }
    private readonly record struct Planting(Transform3D Frame, Color Traits);

    private sealed class Nursery(Landscape ground, Biome habitat)
    {
        private readonly Random random = new(ground.Seed ^ 0x1a783b);
        private readonly Dictionary<Form, List<Planting>> groups = new();
        private readonly List<Vector2> trees = new();
        private bool Wet => habitat == Biome.Rainforest;
        private bool Arid => habitat == Biome.Desert;
        private float Range(float a, float b) => Lerp(a, b, random.NextSingle());

        public void Draw(Node3D parent, ShaderMaterial material)
        {
            foreach (var (shape, plants) in groups)
            {
                var model = new Model(ground.Seed + (int)shape * 79, habitat);
                model.Build(shape);
                var batch = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                    UseCustomData = true,
                    Mesh = model.Bake(material),
                    InstanceCount = plants.Count
                };
                for (var i = 0; i < plants.Count; i++)
                {
                    batch.SetInstanceTransform(i, plants[i].Frame);
                    batch.SetInstanceCustomData(i, plants[i].Traits);
                }
                parent.AddChild(new MultiMeshInstance3D
                {
                    Name = shape.ToString(),
                    Multimesh = batch,
                    ExtraCullMargin = .35f,
                    CastShadow = shape == Form.Distant ? GeometryInstance3D.ShadowCastingSetting.Off
                        : GeometryInstance3D.ShadowCastingSetting.On
                });
            }
        }

        // Sample the near shore rather than assuming that a given seed has water at a fixed x.
        private void Bank(float z, Form kind, float size, float angle)
        {
            for (var x = -20f; x < -4.1f; x += .42f)
            {
                var h = ground.Height(x, z);
                if (h > .64f && h < 4.5f && Place(kind, x, z, size, false, angle)) return;
            }
        }

        private bool Place(Form form, float x, float z, float size, bool growing = false, float? angle = null)
        {
            var tall = form is Form.Palm or Form.Canopy or Form.Distant;
            var radius = tall ? (form == Form.Palm ? 2.5f : 4f) * size : .8f * size;
            if (Clearing(x, z) < 12 + radius || RoadDistance(x, z) < 1.42f + .38f * radius) return false;
            // Keep the herd, path to the mill, and the camera's initial line of sight open.
            if (z is > -22 and < 17)
            {
                var distance = Max(0, 13.7f - z);
                var margin = tall ? 2.65f + .092f * distance : 1.35f;
                if (Abs(x) < margin || Abs(x - .42f * distance) < (tall ? 1.36f + .117f * distance : 1)) return false;
            }
            var y = ground.Height(x, z);
            if (y < .41f || y > Min(ground.Snowline - 2, Arid ? 7 : 33)) return false;
            if (tall)
            {
                var point = new Vector2(x, z);
                var spacing = form == Form.Palm ? 2.35f : Wet ? 3.45f : 6.4f;
                foreach (var other in trees)
                    if (point.DistanceSquaredTo(other) < spacing * spacing) return false;
                trees.Add(point);
            }
            var baseDepth = tall ? .19f : .055f;
            var scale = new Vector3(size, size * Range(.84f, 1.14f), size);
            var transform = new Transform3D(new Basis(Vector3.Up, angle ?? Range(0, Tau)).Scaled(scale),
                new Vector3(x, y - baseDepth * size, z));
            var traits = new Color(growing ? Range(.01f, .72f) : 0, growing ? 1 : 0, Range(.64f, 1), Range(0, 1));
            if (!groups.TryGetValue(form, out var items)) groups[form] = items = new();
            items.Add(new Planting(transform, traits));
            return true;
        }

        public void Scatter()
        {
            // Frame the lake and the village with near silhouettes, leaving the center open.
            if (Wet || Arid)
            {
                Bank(-4, Form.Palm, 1.12f, .48f);
                Bank(1, Form.Palm, .81f, -1.3f);
                Bank(-12, Form.Palm, .94f, 2.28f);
                Place(Form.Palm, 9.45f, 2.4f, .92f, angle: 2.75f);
                if (Wet)
                {
                    Bank(-17, Form.Canopy, 1.3f, 2);
                    Place(Form.Canopy, 12.2f, 4.6f, 1.22f);
                    Place(Form.Banana, -4.2f, 7.5f, 1.03f);
                    Place(Form.Banana, -3.65f, 8.9f, .59f);
                    Place(Form.Banana, 3.42f, 5.35f, .72f);
                }
                else
                {
                    Place(Form.Yucca, -4.25f, 6.4f, 1.19f);
                    Place(Form.Agave, -2.94f, 9.05f, 1.15f);
                    Place(Form.Agave, 3.7f, 6.45f, .93f);
                }
            }
            else
            {
                Place(Form.Canopy, -7.4f, -4.8f, 1.12f, angle: .36f);
                Place(Form.Canopy, 11.1f, -1.1f, .95f);
                Place(Form.Thicket, -4.85f, 7.1f, .65f);
            }

            var attempts = Wet ? 1350 : Arid ? 155 : 315;
            for (var i = 0; i < attempts; i++)
            {
                var x = Range(-84, 84);
                var z = Range(-85, 78);
                var distance = Sqrt(x * x + z * z);
                if (distance < 13) continue;
                var patch = Sin(x * .21f - z * .12f) + Cos(z * .24f + .09f * x);
                if (patch < (Wet ? -.97f : .2f)) continue;
                if (Arid && (x > 5 || x < -63 || z > 35 || z < -49 || ground.Height(x, z) > 3.6f)) continue;
                var form = Arid || Wet && distance < 38 && i % 4 == 0 ? Form.Palm :
                    distance > 36 ? Form.Distant : Form.Canopy;
                Place(form, x, z, Range(.69f, Wet ? 1.45f : 1.18f), i % 3 == 0);
            }

            // Extra pockets of palms and scrub emerge with forest growth or watering.
            for (var i = 0; i < 90; i++)
            {
                var x = Range(-36, 35);
                var z = Range(-35, 33);
                if (x * x + z * z < 80) continue;
                Place(Arid || Wet && i % 3 == 0 ? Form.Palm : Form.Canopy, x, z, Range(.52f, .9f), true);
            }
            for (var i = 0; i < (Wet ? 250 : Arid ? 93 : 112); i++)
            {
                var x = Range(-46, 46);
                var z = Range(-45, 45);
                var kind = Arid ? (i % 4 == 0 ? Form.Yucca : Form.Agave) :
                    Wet && i % 3 != 0 ? Form.Banana : Form.Thicket;
                var count = random.Next(1, Wet ? 5 : 4);
                for (var j = 0; j < count; j++)
                {
                    var px = x + Range(-1.6f, 1.6f);
                    var pz = z + Range(-1.6f, 1.6f);
                    if (px * px + (pz - 5) * (pz - 5) < 35) continue;
                    Place(kind, px, pz, Range(.39f, 1.23f) / (1 + .24f * j), i % 4 == 0);
                }
            }
        }
    }

    // UV describes a leaf or a section of bark. UV2 carries material class and tip flexibility.
    private sealed class Model(int seed, Biome habitat)
    {
        private readonly Random random = new(seed);
        private readonly List<Vector3> points = new(), normals = new();
        private readonly List<Vector2> uv = new(), traits = new();
        private readonly List<Color> colors = new();
        private readonly List<int> indices = new();
        private static readonly Vector3 Up = Vector3.Up;
        private static readonly Color Heartwood = new("66442f"), Olive = new("657d3d"), Fern = new("448235");
        private bool Wet => habitat == Biome.Rainforest;
        private float Range(float a, float b) => Lerp(a, b, random.NextSingle());
        private static Vector3 Axis(float angle) => new(Cos(angle), 0, Sin(angle));

        public void Build(Form kind)
        {
            switch (kind)
            {
                case Form.Palm: Palm(); break;
                case Form.Agave: case Form.Yucca: case Form.Banana: Rosette(kind); break;
                default: Broadleaf(kind); break;
            }
        }

        public ArrayMesh Bake(Material material)
        {
            var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = points.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = traits.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(0, material);
            return mesh;
        }

        private int Vertex(Vector3 point, Vector3 normal, Color tint, float u, float v, float type, float flex)
        {
            var index = points.Count;
            points.Add(point);
            normals.Add(normal.Normalized());
            colors.Add(tint.SrgbToLinear());
            uv.Add(new Vector2(u, v));
            traits.Add(new Vector2(type, flex));
            return index;
        }

        private void Face(int a, int b, int c)
        {
            // Godot's front faces are clockwise.
            if ((points[b] - points[a]).Cross(points[c] - points[a]).Dot(normals[a]) > 0) (b, c) = (c, b);
            indices.Add(a); indices.Add(b); indices.Add(c);
        }

        private void Join(int a, int b, int c, int d)
        {
            Face(a, b, c);
            Face(b, c, d);
        }

        private static Vector3 Arc(Vector3 a, Vector3 b, Vector3 c, float t) => a.Lerp(b, t).Lerp(b.Lerp(c, t), t);

        private void Stem(Vector3 root, Vector3 bend, Vector3 tip, float start, float end, Color tone,
            int sides = 6, int spans = 3, bool palm = false)
        {
            var guide = (tip - root).Normalized();
            var side = guide.Cross(Abs(guide.Y) > .84f ? Vector3.Back : Up).Normalized();
            var length = root.DistanceTo(tip);
            for (var j = 0; j <= spans; j++)
            {
                var t = (float)j / spans;
                var p = Arc(root, bend, tip, t);
                var along = (bend - root).Lerp(tip - bend, t).Normalized();
                var across = along.Cross(side).Normalized();
                var right = across.Cross(along).Normalized();
                var radius = Lerp(start, end, t) * (1 + .22f * Pow(1 - t, 7));
                for (var i = 0; i <= sides; i++)
                {
                    var theta = Tau * i / sides;
                    var n = right * Cos(theta) + across * Sin(theta);
                    var r = radius * (1 + .052f * Sin(theta * 3 + t * 2));
                    var color = tone.Darkened(.27f * Pow(1 - t, 3));
                    var k = Vertex(p + n * r, n, color, (float)i / sides, t * length, palm ? .5f : 0, 0);
                    if (j > 0 && i > 0) Join(k - sides - 2, k - sides - 1, k - 1, k);
                }
            }
        }

        private void Rosette(Form form)
        {
            var banana = form == Form.Banana;
            var yucca = form == Form.Yucca;
            var crown = Up * (banana ? 1.14f : yucca ? .61f : .14f);
            var baseColor = banana ? new Color("599736") : yucca ? new Color("8d9950") : new Color("589989");
            if (banana || yucca)
                Stem(Vector3.Down * .07f, crown * .41f + Vector3.Left * .08f, crown,
                    .132f, .074f, banana ? new Color("849332") : Heartwood);
            var count = banana ? 11 : yucca ? 34 : 21;
            for (var i = 0; i < count; i++)
            {
                var layer = (float)i / count;
                var length = Range(.79f, 1.23f) * (banana ? 1.93f : yucca ? .86f : .79f);
                var axis = Axis(i * 2.39996f + Range(-.17f, .17f));
                var root = crown - Up * ((1 - layer) * crown.Y * .28f);
                var width = length * (banana ? .182f : yucca ? .049f : .134f);
                var lift = banana ? layer * 1.37f - .48f : .053f + layer * .92f;
                var color = baseColor.Lerp(banana ? new Color("b8d94c") : new Color("ced988"), layer * .43f);
                if (yucca && i < 5) { color = new Color("bc8242"); lift -= .45f; }
                Blade(root, axis, length * (1 - layer * .71f), lift * length,
                    (banana ? .27f : .075f) * length, width, color, banana ? 1 : 2, banana ? 12 : 5);
            }
        }

        // Three rails let the halves of a leaf fold along a raised midrib.
        private void Blade(Vector3 root, Vector3 axis, float reach, float rise, float arch, float width,
            Color color, float type, int steps)
        {
            var across = axis.Cross(Up);
            var twist = Range(-.43f, .43f);
            var tilt = type == 2 ? -.25f : .39f;
            var split = random.Next(3, steps);
            for (var j = 0; j <= steps; j++)
            {
                var t = (float)j / steps;
                var wave = 4 * t * (1 - t);
                var center = root + axis * (t * reach) + Up * (rise * t + arch * wave)
                    + across * (twist * width * t * t);
                var profile = type == 1 ? Pow(Max(.001f, Sin(Pi * Pow(t, 1.19f))), .66f) : (1 - t) * (.42f + .84f * wave);
                var span = width * (.015f + profile);
                var along = (axis * reach + Up * (rise + 4 * arch * (1 - 2 * t))).Normalized();
                var normal = across.Cross(along);
                var tint = color.Darkened(.38f * (1 - t));
                for (var side = -1; side <= 1; side++)
                {
                    var taper = type == 1 && j == split && side == -1 ? .32f : 1;
                    var height = side * twist * t - Abs(side) * tilt;
                    var point = center + (across * side + Up * height) * (span * taper);
                    var n = normal + across * (side * tilt - twist * t);
                    var k = Vertex(point, n, tint, side, t, type, t * t * (type == 2 ? .23f : 1));
                    if (j > 0 && side > -1) Join(k - 4, k - 3, k - 1, k);
                }
            }
        }

        private void Palm()
        {
            var crown = new Vector3(1.36f, 6.47f, .38f);
            Stem(Vector3.Down * .15f, new Vector3(1.71f, 3.32f, -.13f), crown, .287f, .146f,
                new Color("ad8052"), 10, 12, true);
            Stem(crown - .29f * Up, crown, crown + .44f * Up, .223f, .12f, new Color("806437"));
            for (var i = 0; i < 7; i++)
            {
                var toe = Axis(i * Tau / 7);
                Stem(new Vector3(.18f, .31f, 0), toe * .21f, toe * .59f - Up * .22f, .13f, .034f,
                    new Color("916442"), 5, 3);
            }
            var foliage = Wet ? new Color("438539") : new Color("78904b");
            for (var i = 0; i < 16; i++)
            {
                var layer = i / 16f;
                var axis = Axis(i * 2.39996f);
                var side = axis.Cross(Up);
                var length = Range(2.46f, 3.29f) * (1 - Pow(layer, 3) * .63f);
                var a = crown + Up * (.36f * layer);
                var b = a + axis * (.57f * length) + Up * (1.05f + layer * 1.41f);
                var c = a + axis * length + Up * (-1.51f + layer * 3.36f) + side * Range(-.38f, .38f);
                var dry = i < 2;
                var color = dry ? new Color("bc873a") : foliage.Lerp(new Color("b3ce4c"), layer * .54f);
                Stem(a, b, c, .048f, .006f, color, 4, 6);
                // Pinnae emerge in pairs, with the tips hanging below the arched rachis.
                for (var j = 0; j < 18; j++)
                {
                    var t = .095f + .049f * j + Range(-.006f, .006f);
                    var origin = Arc(a, b, c, t);
                    var direction = (b - a).Lerp(c - b, t).Normalized();
                    var span = (.18f + Sin(Pi * t) * .52f) * Range(.88f, 1.12f);
                    for (var sign = -1; sign <= 1; sign += 2)
                    {
                        var ray = side * (sign * Range(.92f, 1.07f)) + axis * (.24f + t * .65f);
                        var width = direction * (.048f + span * .057f);
                        var halfway = origin + (ray * .53f - Up * .14f) * span;
                        var tip = origin + (ray - Up * Range(.42f, .88f)) * span;
                        var n = (Up + side * sign * .52f + axis * (t - .34f)).Normalized();
                        var shade = color.Darkened(Range(.04f, .23f));
                        var k = Vertex(origin - width, n, shade, -1, 0, 3, 0);
                        Vertex(origin + width, n, shade, 1, 0, 3, 0);
                        Vertex(halfway - width * .84f, n, color, -1, .47f, 3, .33f);
                        Vertex(halfway + width * .84f, n, color, 1, .47f, 3, .33f);
                        Vertex(tip, n, color.Lightened(.09f), 0, 1, 3, .8f);
                        Join(k, k + 1, k + 2, k + 3);
                        Face(k + 2, k + 3, k + 4);
                    }
                }
            }
        }

        private void Broadleaf(Form kind)
        {
            var scrub = kind == Form.Thicket;
            var far = kind == Form.Distant;
            var tall = Wet && !scrub;
            var trunk = scrub ? .34f : tall ? 4.5f : 2.34f;
            var spread = scrub ? .78f : tall ? 2.72f : 3.28f;
            var fork = new Vector3(.13f * trunk, trunk, -.06f * trunk);
            var bark = Wet ? new Color("715136") : new Color("543d2c");
            var foot = Vector3.Down * .2f;
            var bend = new Vector3(-.17f * trunk, trunk * .67f, .095f * trunk);
            Stem(foot, bend, fork, scrub ? .085f : tall ? .49f : .34f, scrub ? .059f : .21f,
                bark, far ? 5 : 9, far ? 2 : 5);
            if (tall && !far)
                for (var i = 0; i < 6; i++)
                {
                    var toe = Axis(i * Tau / 6);
                    Stem(Up * 1.56f, toe * .4f, toe * 1.27f - Up * .48f, .18f, .067f, bark);
                }
            var limbs = far ? 4 : scrub ? 5 : 6;
            for (var i = 0; i < limbs; i++)
            {
                var axis = Axis(i * 2.39996f);
                var span = spread * (i == 0 ? .11f : Range(.66f, 1.02f));
                var height = scrub ? Range(.29f, .78f) : tall ? Range(2.65f, 4.2f) : Range(1.67f, 2.22f);
                var tip = fork + axis * span + Up * (height + (i == 0 ? spread * .25f : 0));
                var basePoint = i == 0 ? fork : Arc(foot, bend, fork, Range(.68f, .96f));
                var joint = basePoint + axis * (span * .61f) + Up * (height * Range(.17f, .59f))
                    + axis.Cross(Up) * (span * Range(-.32f, .29f));
                Stem(basePoint, joint, tip, scrub ? .046f : .148f, scrub ? .009f : .048f,
                    bark, far ? 4 : 6, far ? 2 : 4);
                var width = spread * Range(.53f, .76f) * (far && Wet ? 1.15f : 1);
                var depth = width * (tall ? .69f : scrub ? .64f : .285f);
                var color = Wet ? Fern.Lerp(new Color("17613b"), Range(.05f, .8f)) :
                    Olive.Lerp(new Color("92a33b"), Range(.07f, .72f));
                Crown(tip, width, depth, color, far, scrub);
                if (far || scrub) continue;
                var offset = axis.Cross(Up) * Range(.87f, 1.51f);
                var start = Arc(basePoint, joint, tip, .54f);
                var end = tip + offset - Up * depth * .37f;
                Stem(start, end - Up * .81f, end, .069f, .017f, bark, 5, 3);
                Crown(end, width * .72f, depth * .82f, color.Darkened(.09f), false, true);
                if (!Wet)
                {
                    var twig = tip - offset * .71f;
                    Stem(Arc(basePoint, joint, tip, .68f), twig - Up * .57f, twig, .051f, .012f, bark, 4, 3);
                }
                if (Wet && i % 2 == 1)
                {
                    var tail = end + axis * .35f - Up * Range(2.4f, 4.6f);
                    Stem(end, end - offset * .44f - Up * 1.9f, tail, .033f, .011f, Fern, 4, 6);
                }
            }
        }

        // Scalloped crowns have an exposed, lit upper layer and darker undersides.
        // Separate sprays break up their silhouette without a transparent billboard.
        private void Crown(Vector3 center, float radius, float depth, Color color, bool far, bool small)
        {
            var sides = far ? 9 : small ? 10 : 13;
            var phase = Range(0, Tau);
            for (var j = 0; j < 4; j++)
            {
                var level = j switch { 0 => -.76f, 1 => -.29f, 2 => .52f, _ => .95f };
                var span = j switch { 0 => .26f, 1 => 1, 2 => .86f, _ => .33f };
                for (var i = 0; i < sides; i++)
                {
                    var theta = i * Tau / sides;
                    var direction = Axis(theta);
                    var edge = 1 + .117f * Sin(3 * theta + phase) + .087f * Cos(5 * theta - phase);
                    var point = center + direction * (radius * span * edge) + Up * (depth * (level + Range(-.14f, .14f)));
                    var normal = direction * (1 - Abs(level) * .62f) + Up * (level * 1.36f + .34f);
                    var paint = color.Darkened(.33f * (1 - j / 3f)).Lightened(.065f * j / 3f);
                    var k = Vertex(point, normal, paint, point.X, point.Z, 4, .22f);
                    if (j > 0 && i > 0) Join(k - sides - 1, k - sides, k - 1, k);
                }
                var last = points.Count - 1;
                var first = last - sides + 1;
                if (j > 0) Join(last - sides, first - sides, last, first);
                if (j == 0 || j == 3)
                    for (var i = 1; i < sides - 1; i++) Face(first, first + i, first + i + 1);
            }
            var count = far ? 15 : small ? 18 : 36;
            for (var i = 0; i < count; i++)
            {
                var axis = Axis(i * 2.39996f + phase);
                // Each spray starts inside the crown, including those at its irregular upper edge.
                var above = i % 3 == 1;
                var basePoint = center + axis * (radius * (above ? .27f : .52f))
                    + Up * (depth * (above ? .39f : Range(-.16f, .28f)));
                var reach = radius * (above ? Range(.29f, .59f) : Range(.52f, .81f));
                var rise = depth * (above ? Range(.56f, .87f) : Range(-.44f, .39f));
                for (var side = -1; side <= 1; side += 2)
                {
                    var direction = axis.Rotated(Up, side * .29f);
                    var cross = direction.Cross(Up) * (reach * .235f);
                    var midpoint = basePoint + direction * (.72f * reach) + Up * (.75f * rise + reach * .12f);
                    var tip = basePoint + direction * reach + Up * (rise - Range(.002f, .094f));
                    var normal = Up * .78f + direction * .48f;
                    var tint = color.Lightened(Range(.0f, .135f));
                    var k = Vertex(basePoint, normal, color, 0, 0, 5, .22f);
                    Vertex(midpoint + cross, normal, tint, 1, .47f, 5, .35f);
                    Vertex(tip, normal, tint, 0, 1, 5, .66f);
                    Vertex(midpoint - cross, normal, tint, -1, .47f, 5, .35f);
                    Face(k, k + 1, k + 2);
                    Face(k, k + 2, k + 3);
                }
            }
        }
    }
}
