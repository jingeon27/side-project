using Godot;
using static Godot.Mathf;
using static EarthB.Planet.Landscape;

namespace EarthB.Planet;

// A nurse log at the edge of the clearing. Four batches share one material and
// their own local coordinates. The ground is sampled when the landscape is built.
internal sealed class ForestFloor
{
    private const float X = -6.7f, Z = 10.57f, Yaw = -.167f;
    private static readonly Basis Rotation = new(Vector3.Up, Yaw);
    private readonly record struct Colony(Transform3D Frame, Color Traits);
    // Vertex UV2.x selects a surface in forest_floor.gdshader.
    private const int Bark = 0, Heartwood = 1, Soil = 2, Fan = 3, Stem = 4, Cap = 5, Gills = 6, Frond = 7, Litter = 8, Moss = 9;
    private readonly Landscape ground;
    private readonly Random random;
    private readonly ShaderMaterial material = Shader("forest_floor");
    private readonly Transform3D origin;
    private readonly float west, east;
    private float biomass;
    private float substrate = .4f, decomposers = .3f;
    private float R(float low, float high) => Lerp(low, high, random.NextSingle());

    public static bool Suitable(Landscape ground) =>
        ground.Habitat is Biome.Boreal or Biome.Meadow or Biome.Rainforest &&
        ground.Height(X - 1.4f, Z - .26f) > .54f && ground.Height(X + 1.4f, Z + .26f) > .54f;

    public static float Clearance(float x, float z)
    {
        var dx = x - X;
        var dz = z - Z - .168f * dx;
        return SmoothStep(.84f, 1.54f, dx * dx * .36f + dz * dz);
    }

    public ForestFloor(Node3D parent, Landscape surface)
    {
        ground = surface;
        random = new Random(ground.Seed ^ 73419);
        origin = new Transform3D(Rotation, new Vector3(X, ground.Height(X, Z), Z));
        west = Floor(-1.29f, 0);
        east = Floor(1.29f, 0);
        material.SetShaderParameter("grain", Atlas("rock_face_03_diff"));
        material.SetShaderParameter("mulch", Atlas("forest_ground_04_diff"));
        material.SetShaderParameter("lichen", Atlas("aerial_grass_rock_diff"));
        var wood = new PlantSurface();
        Trunk(wood);
        Humus(wood);
        Batch("NurseLog", wood, [new(Transform3D.Identity, Colors.White)]);
        Batch("Brackets", Bracket(), Brackets());
        Batch("Mushrooms", Mushroom(), Caps());
        Batch("Ferns", Fern(), Ferns());

        void Batch(string name, PlantSurface shape, List<Colony> patches)
        {
            var mesh = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseCustomData = true,
                Mesh = shape.Bake(material),
                InstanceCount = patches.Count
            };
            for (var i = 0; i < patches.Count; i++)
            {
                mesh.SetInstanceTransform(i, patches[i].Frame);
                mesh.SetInstanceCustomData(i, patches[i].Traits);
            }
            parent.AddChild(new MultiMeshInstance3D
            {
                Name = name,
                Transform = origin,
                Multimesh = mesh,
                ExtraCullMargin = .12f,
                VisibilityRangeEnd = 31,
                VisibilityRangeEndMargin = 2
            });
        }
    }

    public void Nutrients(float litter, float microbes)
    {
        substrate = Clamp(litter, 0, 1);
        decomposers = Clamp(microbes, 0, 1);
    }

    public void Animate(float time, float dt, float temperature, float wet, float snow, Vector2 wind)
    {
        // Fruiting responds to rain over time. Perennial brackets still show in winter.
        var mild = SmoothStep(-2, 10, temperature) * (1 - SmoothStep(28, 43, temperature));
        var activity = .44f * Sqrt(substrate) + .56f * Sqrt(decomposers);
        var target = mild * Clamp(.08f + .88f * activity + .37f * wet, 0, 1) * (1 - SmoothStep(.03f, .44f, snow));
        biomass = dt is < 0 or > 2 ? target : Lerp(biomass, target, 1 - Exp(-dt * (target > biomass ? .76f : .45f)));
        material.SetShaderParameter("clock_s", time);
        material.SetShaderParameter("biomass", biomass);
        material.SetShaderParameter("litter", substrate);
        material.SetShaderParameter("wet", wet);
        material.SetShaderParameter("snow", snow);
        material.SetShaderParameter("wind_ms", wind);
    }

    private float Floor(float x, float z)
    {
        var point = origin * new Vector3(x, 0, z);
        return ground.Height(point.X, point.Z) - origin.Origin.Y;
    }

    private Vector3 Axis(float t) => new(Lerp(-1.29f, 1.29f, t),
        Lerp(west, east, t) + .147f + .019f * Sin(4 * t), .038f * Sin(6.2f * t));
    private static float Girth(float t) => .254f - .045f * t + .009f * Sin(t * 9);

    private void Trunk(PlantSurface mesh)
    {
        const int sides = 54, intervals = 18;
        var split = new float[sides];
        var raised = new float[sides];
        for (var i = 0; i < sides; i++)
        {
            split[i] = R(-.09f, .056f);
            raised[i] = R(-.009f, .011f);
        }
        Vector3 Rim(float t, int i, float r)
        {
            var angle = Tau * i / sides;
            var n = new Vector3(0, Sin(angle), Cos(angle));
            var swell = .007f * Sin(angle * 7 + t * 5) + .014f * Cos(angle * 4 + t * 2);
            var jag = split[i % sides] * Pow(Abs(t * 2 - 1), 6);
            return Axis(t) + n * ((Girth(t) + raised[i % sides] + swell) * r) + Vector3.Right * jag;
        }
        for (var j = 0; j <= intervals; j++)
            for (var i = 0; i <= sides; i++)
            {
                var t = j / (float)intervals;
                var u = i / (float)sides;
                var n = (Rim(t, i, 1) - Axis(t)).Normalized();
                var idx = mesh.Add(Rim(t, i, 1), n, new Vector2(t, u), new Vector2(Bark, 0));
                if (i > 0 && j > 0) mesh.Quad(idx - sides - 2, idx - sides - 1, idx - 1, idx);
            }
        for (var end = 0; end <= 1; end++)
            for (var row = 0; row < 5; row++)
                for (var i = 0; i <= sides; i++)
                {
                    var r = row switch { 0 => 1, 1 => .91f, 2 => .56f, 3 => .28f, _ => .001f };
                    var u = i / (float)sides;
                    var normal = end == 0 ? Vector3.Left : Vector3.Right;
                    var p = Rim(end, i, r).Lerp(Axis(end), row == 4 ? 1 : 0) - normal * (.067f * (1 - r));
                    var idx = mesh.Add(p, normal, new Vector2(u, r), new Vector2(Heartwood, end));
                    if (i > 0 && row > 0) mesh.Quad(idx - sides - 2, idx - sides - 1, idx - 1, idx);
                }
        // Irregular clumps of moss follow the radial ridges of the old bark.
        for (var patch = 0; patch < 17; patch++)
        {
            var t = R(.04f, .95f);
            var angle = R(.34f, 2.04f);
            for (var j = 0; j < 6; j++)
            {
                var i = RoundToInt((angle + R(-.34f, .34f)) * sides / Tau);
                var at = Rim(t + R(-.038f, .038f), i, 1);
                var normal = (at - Axis(t)).Normalized();
                var around = normal.Cross(Vector3.Right).Normalized();
                var brush = around.Cross(normal).Normalized();
                var radius = R(.024f, .053f);
                for (var layer = 0; layer <= 3; layer++)
                    for (var k = 0; k <= 8; k++)
                    {
                        var u = k / 8f;
                        var s = layer / 3f;
                        var axis = brush * (1.2f * Cos(u * Tau)) + around * (.83f * Sin(u * Tau));
                        var shape = axis * (Sin(s * Pi * .5f) * radius);
                        var point = at + shape + normal * (radius * (.71f - s * s));
                        var index = mesh.Add(point, (normal + axis * s).Normalized(), new Vector2(u, s), new Vector2(Moss, t));
                        if (layer > 0 && k > 0) mesh.Quad(index - 10, index - 9, index - 1, index);
                    }
            }
        }
        Stub(.125f, 1.34f, .44f, .084f);
        Stub(.598f, 2.44f, .52f, .073f);
        Stub(.834f, .81f, .32f, .047f);
        Stub(.365f, 2.18f, .34f, .059f);
        void Stub(float t, float angle, float length, float baseWidth)
        {
            var d = new Vector3(-.42f, Sin(angle), Cos(angle)).Normalized();
            var side = d.Cross(Vector3.Right).Normalized();
            for (var j = 0; j < 5; j++)
                for (var i = 0; i <= 13; i++)
                {
                    var u = i / 13f;
                    var radial = side.Rotated(d, u * Tau);
                    var along = j == 4 ? 1 : j * .333333f;
                    var point = Axis(t) + d * (Lerp(.12f, length, along) + (j == 3 ? .016f * Sin(u * Tau * 5) : 0));
                    var normal = j == 4 ? d : radial;
                    var p = point + (j == 4 ? Vector3.Zero : radial * (baseWidth * (1.53f - .95f * along)));
                    var k = mesh.Add(p, normal, new Vector2(t + along * .22f, u), new Vector2(Bark, j == 4 ? 1 : 0));
                    if (i > 0 && j > 0) mesh.Quad(k - 15, k - 14, k - 1, k);
                }
        }
    }

    private void Humus(PlantSurface mesh)
    {
        const int steps = 52;
        for (var layer = 0; layer <= 8; layer++)
            for (var j = 0; j <= steps; j++)
            {
                var angle = j * Tau / steps;
                var r = layer / 8f;
                var spread = r * (.985f + .053f * Sin(7 * angle) + .048f * Cos(11 * angle));
                var x = 1.79f * spread * Cos(angle);
                var z = .91f * spread * Sin(angle);
                var up = Floor(x, z) + .042f - .068f * Pow(r, 5) + .008f * Sin(x * 12 + z * 17);
                var idx = mesh.Add(new Vector3(x, up, z), Vector3.Up, new Vector2(x, z), new Vector2(Soil, r));
                if (layer > 0 && j > 0) mesh.Quad(idx - steps - 2, idx - steps - 1, idx - 1, idx);
            }
        for (var j = 0; j < 93; j++)
        {
            var x = R(-1.37f, 1.37f);
            var z = R(.27f, .78f) * (j % 4 == 0 ? -1 : 1);
            var p = new Vector3(x, Floor(x, z) + R(.026f, .058f), z);
            var axis = Vector3.Right.Rotated(Vector3.Up, R(0, Tau)) * R(.028f, .11f);
            var wing = axis.Cross(Vector3.Up) * R(.11f, .46f);
            var hue = R(.02f, .93f);
            for (var i = 0; i < 4; i++)
                for (var k = -1; k <= 1; k++)
                {
                    var d = i / 3f;
                    var bend = .008f * (Abs(k) + Sin(d * Pi));
                    var shape = axis * (2 * d - 1) + wing * (k * (.21f + .79f * Sin(d * Pi)));
                    var idx = mesh.Add(p + shape + Vector3.Up * bend, Vector3.Up, new Vector2(k, d), new Vector2(Litter, hue));
                    if (k > -1 && i > 0) mesh.Quad(idx - 4, idx - 3, idx - 1, idx);
                }
        }
    }

    private List<Colony> Brackets()
    {
        var brackets = new List<Colony>();
        foreach (var t in new[] { .20f, .42f, .71f, .89f })
        {
            var tone = R(.1f, .93f);
            for (var tier = 0; tier < 4; tier++)
                for (var i = 0; i < (tier == 3 ? 1 : 2); i++)
                {
                    var f = t + (i - .42f) * .047f + R(-.021f, .021f);
                    var theta = -.254f + tier * .351f + R(-.041f, .048f);
                    var offset = new Vector3(0, Sin(theta), Cos(theta)) * (Girth(f) - .035f);
                    var size = R(.127f, .222f) * (1 - .141f * tier);
                    var shape = new Basis(Vector3.Up, (i - .5f) * .83f + R(-.14f, .14f)).Scaled(new Vector3(size, size * R(.87f, 1.31f), size));
                    brackets.Add(new(new Transform3D(shape, Axis(f) + offset), new Color(tone, R(0, .81f), R(.32f, .97f), 1)));
                }
        }
        return brackets;
    }

    private static PlantSurface Bracket()
    {
        var mesh = new PlantSurface();
        const int arc = 26;
        for (var j = 0; j <= 9; j++)
            for (var i = 0; i <= arc; i++)
            {
                var u = i / (float)arc;
                var a = (u - .5f) * 2.87f;
                var top = j < 7;
                var d = top ? j / 6f : (9 - j) / 3f;
                var angle = new Vector3(Sin(a), 0, Cos(a));
                var r = d * (.96f + .041f * Sin(a * 9) + .022f * Cos(14 * a) + .013f * Sin(23 * a));
                var y = d * (.153f + .046f * Sin(9 * a) + .020f * Cos(17 * a)) + (top ? .138f * (1 - d * d) : -.068f * (1 - d));
                var n = top ? (Vector3.Up + angle * (d * .51f)).Normalized() : Vector3.Down;
                var idx = mesh.Add(angle * r + Vector3.Up * y, n, new Vector2(u, d), new Vector2(Fan, top ? 1 : 0));
                if (j > 0 && i > 0) mesh.Quad(idx - arc - 2, idx - arc - 1, idx - 1, idx);
            }
        return mesh;
    }

    private List<Colony> Caps()
    {
        var caps = new List<Colony>();
        foreach (var point in new[] { new Vector2(-1.21f, .42f), new Vector2(-.36f, .48f), new Vector2(.56f, .51f), new Vector2(1.33f, -.12f) })
        {
            var family = point.X switch { < -1 => .57f, < 0 => .04f, < 1 => .88f, _ => .71f };
            for (var i = 0; i < 8; i++)
            {
                var spread = i == 0 ? Vector2.Zero : Vector2.FromAngle(i * 2.39996f) * (.162f + .013f * i);
                var pos = point + spread;
                if (Abs(pos.Y) < .29f && Abs(pos.X) < 1.36f) continue;
                var y = Floor(pos.X, pos.Y) + .003f;
                var size = i == 0 ? .218f : R(.083f, .191f);
                var shape = new Basis(Vector3.Up, R(0, Tau)).Scaled(new Vector3(size, size * R(.75f, 1.26f), size));
                caps.Add(new(new Transform3D(shape, new Vector3(pos.X, y, pos.Y)),
                    new Color(family + R(-.038f, .059f), i == 0 ? .02f : R(.05f, .78f), R(.1f, .98f), R(.07f, .84f))));
            }
        }
        return caps;
    }

    private static PlantSurface Mushroom()
    {
        var mesh = new PlantSurface();
        const int slices = 21;
        for (var j = 0; j <= 15; j++)
            for (var i = 0; i <= slices; i++)
            {
                var u = i / (float)slices;
                var a = Tau * u;
                var radial = new Vector3(Cos(a), 0, Sin(a));
                var stem = j <= 4;
                var part = stem ? Stem : j < 9 ? Gills : Cap;
                var t = stem ? j / 4f : j < 9 ? (j - 5) / 3f : (15 - j) / 6f;
                var width = stem ? .074f + .047f * Pow(1 - t, 3) : j == 5 ? .074f : .51f * Sin(t * Pi * .5f);
                var y = stem ? .79f * t : j < 9 ? .79f - .09f * t : .70f + .337f * Cos(t * Pi * .5f);
                if (!stem) y += t * (.027f * Sin(3 * a) + .013f * Cos(7 * a));
                var center = new Vector3(.111f * Sin(y * 2.4f), y, -.035f * y);
                var p = center + radial * (width * (1 + .036f * Sin(a * 5)));
                var n = stem ? radial : j < 9 ? Vector3.Down : (Vector3.Up * (1 - t) + radial * t).Normalized();
                var idx = mesh.Add(p, n, new Vector2(u, t), new Vector2(part, y));
                if (i > 0 && j > 0 && j != 9 && j != 5) mesh.Quad(idx - slices - 2, idx - slices - 1, idx - 1, idx);
            }
        return mesh;
    }

    private List<Colony> Ferns()
    {
        var ferns = new List<Colony>();
        foreach (var p in new[] { new Vector2(-1.46f, -.22f), new Vector2(-1.07f, -.55f), new Vector2(.09f, -.56f), new Vector2(.93f, -.43f), new Vector2(1.55f, .38f), new Vector2(-.91f, .55f), new Vector2(.046f, .48f) })
        {
            var size = R(.94f, 1.17f) * (ground.Habitat == Biome.Rainforest ? 1.24f : 1);
            if (p.Y > 0) size *= p.X is > -.1f and < .1f ? .43f : .61f;
            var frame = new Transform3D(new Basis(Vector3.Up, R(0, Tau)).Scaled(Vector3.One * size),
                new Vector3(p.X, Floor(p.X, p.Y) - .019f, p.Y));
            ferns.Add(new(frame, new Color(R(.07f, .98f), R(.01f, .82f), R(.04f, .98f), 1)));
        }
        return ferns;
    }

    private PlantSurface Fern()
    {
        var mesh = new PlantSurface();
        for (var j = 0; j < 8; j++)
        {
            var axis = Vector3.Right.Rotated(Vector3.Up, j * 2.399962f);
            var wing = axis.Cross(Vector3.Up);
            var length = R(.41f, .71f);
            var rise = R(.69f, 1.22f);
            Vector3 Point(float t) => axis * (length * t * t) + Vector3.Up * (rise * t * (1 - .61f * t));
            var previous = -1;
            for (var k = 0; k <= 15; k++)
            {
                var t = k / 15f;
                var p = Point(t);
                mesh.Add(p - wing * .003f, Vector3.Up, new Vector2(0, t), new Vector2(Frond, .55f));
                var idx = mesh.Add(p + wing * .003f, Vector3.Up, new Vector2(1, t), new Vector2(Frond, .55f));
                if (previous >= 0) mesh.Quad(previous - 1, previous, idx - 1, idx);
                previous = idx;
                if (k < 5) continue;
                var spread = (.022f + .087f * Sin((t - .24f) * Pi * 1.33f)) * R(.76f, 1.21f);
                for (var side = -1; side <= 1; side += 2)
                {
                    var direction = wing * (side * spread) + axis * (.018f + .043f * t);
                    var up = R(-.043f, .046f);
                    for (var i = 0; i <= 3; i++)
                        for (var x = -1; x <= 1; x++)
                        {
                            var f = i / 3f;
                            var width = (.12f + .88f * Sin(f * Pi)) * .019f;
                            var blade = p + direction * f + axis * (x * width) + Vector3.Up * (up * f + .017f * Sin(f * Pi) - .005f * Abs(x));
                            var normal = (Vector3.Up + axis * (x * .41f)).Normalized();
                            var n = mesh.Add(blade, normal, new Vector2(x, f), new Vector2(Frond, t));
                            if (i > 0 && x > -1) mesh.Quad(n - 4, n - 3, n - 1, n);
                        }
                }
            }
        }
        // A pair of young fiddleheads, coiled at the still-growing tip.
        for (var shoot = 0; shoot < 2; shoot++)
        {
            var direction = Vector3.Right.Rotated(Vector3.Up, .8f + shoot * 2.48f);
            var side = direction.Cross(Vector3.Up);
            var height = R(.416f, .61f);
            Vector3 Center(float t)
            {
                if (t <= .65f) return Vector3.Up * (height * t / .65f) + direction * (.14f * t * t);
                var spin = (t - .65f) * 25;
                var radius = .074f * (1 - .079f * spin);
                return Vector3.Up * (height + radius * Sin(spin)) + direction * (.14f * .65f * .65f + .074f - radius * Cos(spin));
            }
            for (var k = 0; k <= 39; k++)
            {
                var t = k / 39f;
                var tangent = (Center(t + .001f) - Center(t - .001f)).Normalized();
                var axis = tangent.Cross(side);
                for (var ring = 0; ring <= 5; ring++)
                {
                    var u = ring / 5f;
                    var radial = axis * Sin(u * Tau) + side * Cos(u * Tau);
                    var p = Center(t) + radial * (.007f + .005f * SmoothStep(.67f, .96f, t));
                    var idx = mesh.Add(p, radial, new Vector2(u, t), new Vector2(Frond, .96f));
                    if (k > 0 && ring > 0) mesh.Quad(idx - 7, idx - 6, idx - 1, idx);
                }
            }
        }
        return mesh;
    }
}
