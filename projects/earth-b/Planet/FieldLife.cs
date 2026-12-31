using Godot;
using EarthB.Session;
using static Godot.Mathf;

namespace EarthB.Planet;

// The butterflies, dragonflies, nectar flowers and dusk lights use at most four draw batches.
// A route owns both of its flowers, so a landing stays on the corolla, even on sloping terrain.
internal partial class FieldLife : Node3D
{
    private readonly record struct Route(Vector3 A, Vector3 B, float Pace, float Offset, float Scale);
    private Route[] nectar = [], water = [];
    private Vector3[] lanterns = [];
    private MultiMesh? butterflies, darters, lights, stems;
    private float time, rain, evening, afterRain, activity = 1;
    private bool arid, frozen, insectSeason = true;
    private float warm = 1, breeze, humidity = 1;
    private Vector3 gust;

    public void Build(Landscape ground)
    {
        if (ground.Habitat == Biome.Alpine)
        {
            SetProcess(false);
            return;
        }
        arid = ground.Habitat == Biome.Desert;
        var random = new Random(ground.Seed ^ 0x25a4c);
        float R(float a, float b) => Lerp(a, b, random.NextSingle());
        var flowers = new List<Transform3D>();
        var paths = new List<Route>();
        var blue = ground.Habitat == Biome.Rainforest;

        Vector3 Bloom(float x, float z)
        {
            var size = R(.86f, 1.16f);
            var origin = new Vector3(x, ground.Height(x, z) - .045f, z);
            var pose = new Transform3D(new Basis(Vector3.Up, R(0, Tau)).Scaled(Vector3.One * size), origin);
            flowers.Add(pose);
            return pose * FlowerTop + Vector3.Up * .009f;
        }

        void Pair(float x, float z, float dx, float dz, float offset)
        {
            if (ground.Height(x, z) < .45f || ground.Height(x + dx, z + dz) < .45f) return;
            if (Landscape.RoadDistance(x, z) < 1.36f || Landscape.RoadDistance(x + dx, z + dz) < 1.36f) return;
            paths.Add(new Route(Bloom(x, z), Bloom(x + dx, z + dz), R(.234f, .285f), offset, R(.86f, 1.04f)));
        }

        Pair(-1.97f, 10.8f, 1.22f, -.84f, .47f);
        Pair(.77f, 10.55f, 1.06f, -.86f, 1.34f);
        if (!arid)
        {
            Pair(-3.44f, 6.18f, 1.35f, -1.58f, .017f);
            for (var i = 0; i < 9; i++)
            {
                var x = R(-9, 12);
                var z = R(-13, 3);
                if (Landscape.Clearing(x, z) > 14) Pair(x, z, R(.91f, 2.1f), R(-1.7f, 1.55f), R(0, 2));
            }
        }
        nectar = paths.ToArray();
        if (nectar.Length > 0)
        {
            butterflies = Batch("Pollinators", Insect(blue ? 1 : 0), nectar.Length);
            stems = Batch("Nectar", Flowers(blue), flowers.Count);
            for (var i = 0; i < flowers.Count; i++) stems.SetInstanceTransform(i, flowers[i]);
        }

        paths.Clear();
        for (var i = 0; i < (arid ? 1 : 3); i++)
        {
            var z = 6 - 7.7f * i;
            for (var x = -2f; x > -30; x -= .31f)
            {
                if (ground.Height(x, z) > -.14f) continue;
                var start = new Vector3(x - .83f, .26f, z);
                var end = new Vector3(x - 3.95f, .31f, z - 2.4f);
                if (ground.Height(end.X, end.Z) < 0)
                    paths.Add(new Route(start, end, R(.32f, .43f), R(0, 2), R(.84f, 1)));
                break;
            }
        }
        water = paths.ToArray();
        if (water.Length != 0) darters = Batch("Dragonflies", Insect(2), water.Length);
        if (!arid)
        {
            var forest = ground.Habitat is Biome.Boreal or Biome.Rainforest;
            var glows = new List<Vector3>();
            void Lantern(float x, float z, float lift)
            {
                var h = ground.Height(x, z);
                if (h > .44f && Landscape.RoadDistance(x, z) > 1.42f)
                    glows.Add(new Vector3(x, h + lift, z));
            }
            Lantern(-1.88f, 9.2f, 1.04f);
            Lantern(1.46f, 8.08f, .89f);
            Lantern(-3.1f, 6.72f, 1.19f);
            for (var i = 0; i < (forest ? 32 : 18); i++)
            {
                var x = R(-10, 12);
                var z = R(-7, 10);
                Lantern(x, z, R(.59f, 1.54f));
            }
            lanterns = glows.ToArray();
            if (lanterns.Length != 0)
                lights = Batch("Fireflies", new SphereMesh
                {
                    Radius = .026f,
                    Height = .052f,
                    Rings = 4,
                    RadialSegments = 8,
                    Material = Landscape.Shader("firefly")
                }, lanterns.Length);
        }
        _Process(0);
    }

    private MultiMesh Batch(string title, Mesh mesh, int count)
    {
        var batch = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = mesh,
            InstanceCount = count
        };
        AddChild(new MultiMeshInstance3D
        {
            Name = title,
            Multimesh = batch,
            ExtraCullMargin = .12f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        return batch;
    }

    private int flowers, visitors;
    internal bool InBloom => stems is { VisibleInstanceCount: > 0 };

    internal void Weather(HabitatConditions conditions, FoodWeb web)
    {
        flowers = Math.Min(nectar.Length, (int)MathF.Ceiling(nectar.Length * web.Flowers / 68f));
        visitors = Math.Min(flowers, (int)MathF.Ceiling(nectar.Length * web.Pollinators / 66f));
        if (stems != null) stems.VisibleInstanceCount = 2 * flowers;
        rain = conditions.Sky.Precipitation;
        evening = conditions.Dusk;
        humidity = SmoothStep(.08f, .65f, conditions.Soil);
        warm = SmoothStep(8, 19, conditions.Sky.Temperature) *
            (1 - SmoothStep(36, 43, conditions.Sky.Temperature));
        breeze = SmoothStep(3, 9, conditions.Wind.Length());
        gust = new Vector3(conditions.Sky.WindX, 0, conditions.Sky.WindZ).LimitLength(5);
        frozen = conditions.Sky.Temperature < 3 || conditions.Pack > .14f;
        insectSeason = warm > .08f && !frozen && !conditions.Severe;
        if (rain > .25f) afterRain = 38;
        // Weather can change in a paused or newly entered scene before the next animation tick.
        // Suppress the initial MultiMesh instances immediately, including the flower stalks.
        if (frozen || conditions.Sky.Temperature < 7 || conditions.Severe || rain >= .34f)
        {
            activity = 0;
            if (butterflies != null) butterflies.VisibleInstanceCount = 0;
            if (darters != null) darters.VisibleInstanceCount = 0;
            if (lights != null) lights.VisibleInstanceCount = 0;
            if (frozen && stems != null) stems.VisibleInstanceCount = 0;
        }
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() && delta > 0) return;
        var dt = (float)Math.Min(delta, .12);
        time += dt;
        afterRain = Max(0, afterRain - dt);
        var dry = !arid || afterRain > 0 && rain < .19f;
        var flying = dry && insectSeason && breeze < .85f && rain < .21f && evening < .47f;
        activity = MoveToward(activity, flying ? 1 : 0, dt * .79f);
        travel += dt * activity * (.59f + .41f * warm);
        var show = !frozen && rain < .34f && dry && (insectSeason || activity > .02f) && evening < .75f;
        if (stems != null) stems.VisibleInstanceCount = !frozen && dry ? flowers * 2 : 0;
        if (butterflies != null) Swarm(butterflies, nectar, false, show);
        if (darters != null) Swarm(darters, water, true, show && activity > .02f);
        if (lights == null) return;
        var glow = insectSeason && rain < .34f ? SmoothStep(.48f, .91f, evening) * (1 - rain) * warm * humidity * (1 - breeze) : 0;
        lights.VisibleInstanceCount = glow > .01f ? -1 : 0;
        if (glow <= .01f) return;
        for (var i = 0; i < lanterns.Length; i++)
        {
            var phase = time * (.73f + i * .008f) + 2.4f * i;
            var position = lanterns[i] + new Vector3(.53f * Sin(phase), .17f * Cos(phase * 1.7f), .37f * Cos(phase));
            var flicker = phase * 2.48f + Sin(phase * 3.87f);
            if (i < 3) flicker = time * 1.87f + Tau * i / 3 + .18f * Sin(time * 2.33f + i);
            var pulse = SmoothStep(.19f, .93f, Sin(flicker));
            lights.SetInstanceTransform(i, new Transform3D(Basis.Identity, position));
            lights.SetInstanceCustomData(i, new Color(glow * pulse, 0, 0, 1));
        }
    }

    private float travel;
    private void Swarm(MultiMesh batch, Route[] paths, bool dragonfly, bool show)
    {
        batch.VisibleInstanceCount = show ? dragonfly ? -1 : visitors : 0;
        if (!show) return;
        for (var i = 0; i < paths.Length; i++)
        {
            var path = paths[i];
            var step = travel * path.Pace + path.Offset;
            var phase = step - Floor(step);
            var reverse = ((int)step & 1) == 1;
            var a = reverse ? path.B : path.A;
            var b = reverse ? path.A : path.B;
            var t = SmoothStep(.14f, .87f, phase);
            var span = b - a;
            var axis = span.Cross(Vector3.Up).Normalized();
            var arch = Sin(Pi * t);
            var beat = time * (dragonfly ? 141 : 35.5f + 1.24f * i) + path.Offset;
            var bend = dragonfly ? .22f * Sin(t * Tau) : .4f * Sin(4.6f * t + i);
            var lift = dragonfly ? .28f + .08f * Sin(beat * .045f) :
                .81f + .11f * Cos(t * 15 + i) + .037f * Sin(beat);
            var position = a.Lerp(b, t) + (axis * bend + Vector3.Up * lift) * arch;
            // On a shower the insect returns to its perch, without teleporting at the midpoint.
            position = path.A.Lerp(position, activity) + gust * (.061f * arch * activity * Sin(phase * Pi));
            var bank = arch * activity;
            var heading = path.B - path.A;
            var turn = Floor(step) + SmoothStep(.87f, 1, phase);
            var yaw = Atan2(heading.X, heading.Z) + Pi * turn + bend * bank;
            var attitude = new Vector3(-.26f * bank * Cos(Pi * t), yaw, .28f * bank * Sin(t * Tau));
            var frame = new Transform3D(Basis.FromEuler(attitude).Scaled(Vector3.One * path.Scale), position);
            batch.SetInstanceTransform(i, frame);
            var effort = dragonfly ? 1 : SmoothStep(.005f, .25f, bank);
            var fold = 1.22f + .095f * Sin(time * 2 + i);
            float Stroke(float lag) => Lerp(fold, dragonfly ? .41f * Sin(beat - lag) :
                .39f + .93f * Sin(beat - lag), effort);
            batch.SetInstanceCustomData(i, new Color(.5f + Stroke(0) / Pi, .5f + Stroke(.41f) / Pi, 0, 1));
        }
    }

    private static readonly Vector3 FlowerTop = new(.072f, .68f, 0);
    private static readonly Color Black = new("1d1411");
    private static void Point(SurfaceTool m, Vector3 p, Color tint, Vector3 normal, Vector2 uv = default, float wing = 0)
    {
        m.SetNormal(normal);
        m.SetColor(tint.SrgbToLinear());
        m.SetUV(uv);
        m.SetUV2(new Vector2(wing, 0));
        m.AddVertex(p);
    }

    private static void Taper(SurfaceTool m, Vector3 a, Vector3 b, float radius, float tip, Color color, int count = 7)
    {
        var axis = (b - a).Normalized();
        var u = axis.Cross(Abs(axis.Y) > .9f ? Vector3.Back : Vector3.Up).Normalized();
        var v = axis.Cross(u);
        Vector3 At(int i) => u * Cos(i * Tau / count) + v * Sin(i * Tau / count);
        for (var i = 0; i < count; i++)
        {
            var n = At(i);
            var next = At(i + 1);
            void Add(Vector3 basePoint, float width, Vector3 d) => Point(m, basePoint + width * d, color, d);
            Add(a, radius, n); Add(b, tip, n); Add(b, tip, next);
            Add(a, radius, n); Add(b, tip, next); Add(a, radius, next);
        }
    }

    private static ArrayMesh Flowers(bool tropics)
    {
        using var m = new SurfaceTool();
        m.Begin(Mesh.PrimitiveType.Triangles);
        m.SetMaterial(Landscape.Shader("fieldlife"));
        var stem = new Color("507f2c");
        var tint = tropics ? new Color("ff7343") : new Color("f9eefb");
        Taper(m, Vector3.Zero, FlowerTop, .009f, .004f, stem);
        for (var i = 0; i < 9; i++)
        {
            var direction = new Vector3(Cos(i * Tau / 9), 0, Sin(i * Tau / 9));
            var cross = direction.Cross(Vector3.Up);
            var tip = FlowerTop + direction * .071f + Vector3.Up * .017f;
            var mid = FlowerTop + direction * .042f + Vector3.Up * .006f;
            void Petal(Vector3 p, Color color) => Point(m, p, color, Vector3.Up);
            Petal(FlowerTop, new Color("ffa92a")); Petal(mid + cross * .021f, tint); Petal(tip, tint);
            Petal(FlowerTop, new Color("ffa92a")); Petal(tip, tint); Petal(mid - cross * .021f, tint);
            if (i % 3 != 0) continue;
            var start = FlowerTop * (.21f + i * .066f);
            Petal(start, stem); Petal(start + direction * .14f + Vector3.Up * .08f, stem.Lightened(.12f));
            Petal(start + direction * .06f + cross * .033f + Vector3.Up * .05f, stem);
        }
        Taper(m, FlowerTop - .005f * Vector3.Up, FlowerTop + .008f * Vector3.Up, .019f, .006f, new Color("ffba24"));
        return m.Commit();
    }

    // All dimensions below are millimetres. Each mirrored wing has its own curved edge,
    // camber and hinge. The two pairs bend with a small phase difference in the shader.
    private static readonly Vector2[] Fore =
    [
        new(1, 1), new(6, 8), new(17, 18), new(29, 26), new(41, 31),
        new(50, 32), new(54, 29), new(53, 23), new(49, 16), new(46, 11),
        new(42, 7), new(39, 3), new(31, 0), new(17, -3), new(0, -3)
    ];
    private static readonly Vector2[] Hind =
    [
        new(0, 1), new(13, 4), new(26, 6), new(36, 3), new(41, -3),
        new(42, -10), new(40, -17), new(36, -23), new(31, -26), new(25, -28),
        new(18, -27), new(12, -24), new(7, -19), new(3, -12), new(0, -4)
    ];
    private static readonly Vector2[] LongWing =
    [
        new(1, 1), new(20, 6), new(37, 9), new(49, 8), new(53, 6), new(51, 3),
        new(42, -1), new(28, -4), new(14, -5), new(0, -1)
    ];

    private static void Wing(SurfaceTool m, bool secondary, int side, bool dragonfly)
    {
        var rim = dragonfly ? LongWing : secondary ? Hind : Fore;
        var root = new Vector3(1.5f * side, secondary ? -.1f : 1.5f, secondary ? -1.6f : 3.8f);
        void Add(int index, float distance)
        {
            var p = rim[index] * distance;
            if (dragonfly && secondary) p.Y -= p.X * .21f;
            var lift = 2.4f * Sin(distance * Pi) + p.Y * .035f;
            var vertex = (root + new Vector3(side * p.X, lift, p.Y)) * .001f;
            var normal = new Vector3(-side * .18f * Cos(distance * Pi), 1, -.035f).Normalized();
            Point(m, vertex, Colors.White, normal, new Vector2((float)index / (rim.Length - 1), distance), secondary ? 2 : 1);
        }
        for (var i = 0; i < rim.Length - 1; i++)
            for (var j = 0; j < 5; j++)
            {
                var low = j * .2f;
                var high = low + .2f;
                Add(i, low); Add(i, high); Add(i + 1, high);
                if (j == 0) continue;
                Add(i, low); Add(i + 1, high); Add(i + 1, low);
            }
    }

    private static ArrayMesh Insect(int species)
    {
        using var m = new SurfaceTool();
        m.Begin(Mesh.PrimitiveType.Triangles);
        var material = Landscape.Shader("fieldlife");
        material.SetShaderParameter("species", species);
        m.SetMaterial(material);
        var dragonfly = species == 2;
        var body = dragonfly ? new Color("00acbe") : Black;
        var head = Vector3.Back * (dragonfly ? .018f : .013f);
        Taper(m, Vector3.Forward * .005f, head * .67f, .0029f, .004f, body);
        Taper(m, head * .67f, head, .004f, .0008f, Black);
        var length = dragonfly ? .044f : .019f;
        for (var j = 0; j < 8; j++)
        {
            var start = Vector3.Forward * (.005f + j * length / 8);
            var next = start + Vector3.Forward * (length / 8);
            var radius = .0029f - .00018f * j;
            Taper(m, start, next, radius, radius - .00018f, dragonfly && j % 2 == 1 ? new Color("25527d") : body);
        }
        for (var side = -1; side <= 1; side += 2)
        {
            Wing(m, false, side, dragonfly);
            Wing(m, true, side, dragonfly);
            var eye = head * .79f + Vector3.Right * (side * .0028f);
            Taper(m, eye - Vector3.Back * .0026f, eye + Vector3.Back * .0017f,
                .0024f, .0016f, dragonfly ? new Color("08626b") : Black);
            if (!dragonfly)
            {
                var tip = eye + new Vector3(.006f * side, .0065f, .011f);
                Taper(m, eye, tip, .00038f, .00025f, Black, 4);
                Taper(m, tip, tip + Vector3.Back * .002f, .00061f, .00027f, Black, 4);
            }
            for (var leg = 0; leg < 3; leg++)
            {
                var basePoint = Vector3.Back * (.007f - leg * .004f);
                var knee = basePoint + new Vector3(side * .006f, -.001f, .002f);
                var foot = knee + new Vector3(side * .002f, -.0064f, .005f - leg * .006f);
                Taper(m, basePoint, knee, .00043f, .00032f, Black, 4);
                Taper(m, knee, foot, .00032f, .00022f, Black, 4);
            }
        }
        return m.Commit();
    }
}
