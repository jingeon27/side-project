using Godot;
using static Godot.Mathf;

namespace EarthB.Planet;

// One baked settlement, one flame mesh and one shared batch for ash and smoke.
// All geometry uses world metres. The layout is relative to the same plateau as Hamlet.
internal partial class FirstCamp : Node3D
{
    private const int Wisps = 18, Sparks = 13;
    private static readonly Vector3 Up = Vector3.Up;
    private ShaderMaterial? material, flame, plume;
    private OmniLight3D? light;
    private MultiMesh? particles;
    private Vector3 pit, wind, breeze;
    private float snow, cold;
    private float heat = 1, elapsed, rain, dusk, steam, offset;

    internal void Build(Func<float, float, float> height, Vector3 center, int stage, int seed)
    {
        foreach (var previous in GetChildren())
        {
            if (previous is Node3D element) element.Visible = false;
            previous.QueueFree();
        }
        SetProcess(stage > 0);
        material = flame = plume = null;
        light = null;
        particles = null;
        if (stage <= 0) return;

        var camp = new Builder(height, center, seed);
        camp.Erect(Math.Min(3, stage));
        pit = camp.Hearth;
        material = Landscape.Shader("campfiber");
        flame = Landscape.Shader("campfire");
        plume = Landscape.Shader("campfire");
        plume.SetShaderParameter("airborne", true);
        AddChild(new MeshInstance3D { Name = "Lodges", Mesh = camp.Solid.Bake(material) });
        AddChild(new MeshInstance3D
        {
            Name = "Hearth", Mesh = camp.Flames.Bake(flame), Position = pit,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            ExtraCullMargin = .45f
        });
        particles = new MultiMesh
        {
            Mesh = new SphereMesh { Height = 2, Radius = 1, Rings = 5, RadialSegments = 10, Material = plume },
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true, InstanceCount = Wisps + Sparks
        };
        AddChild(new MultiMeshInstance3D
        {
            Name = "Smoke and sparks", Multimesh = particles, Position = pit,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        light = new OmniLight3D
        {
            Name = "Firelight", Position = pit + Up * .69f, OmniRange = 5.8f,
            LightColor = new Color("ff953e"), OmniAttenuation = 1.34f, ShadowEnabled = false
        };
        AddChild(light);
        offset = (seed & 255) * .0763f;
        heat = rain > .85f ? 0 : 1;
        steam = 0;
        Animate(0);
    }

    internal void Weather(HabitatConditions conditions)
    {
        rain = conditions.Rain;
        dusk = conditions.Dusk;
        snow = conditions.Sky.SnowPack;
        cold = 1 - SmoothStep(-7, 10, conditions.Sky.Temperature);
        wind = new Vector3(conditions.Sky.WindX, 0, conditions.Sky.WindZ).LimitLength(13);
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree()) Animate((float)Math.Min(.12, delta));
    }

    private void Animate(float dt)
    {
        if (particles == null || light == null || material == null || flame == null || plume == null) return;
        elapsed += dt;
        var time = elapsed + offset;
        breeze = breeze.Lerp(wind, 1 - Exp(-dt * 1.5f));
        var target = (1 - SmoothStep(.17f, .86f, rain)) *
            (.84f + .16f * Max(cold, dusk)) * (1 - .28f * SmoothStep(9, 13, breeze.Length()));
        heat = MoveToward(heat, target, dt * (target < heat ? .77f : .21f));
        steam = MoveToward(steam, rain * heat * 2, dt * .42f);
        var flicker = .93f + .098f * Sin(time * 11.07f) + .051f * Sin(time * 21.5f + .37f) + .083f * Cos(time * 6.3f);
        light.Visible = heat > .02f;
        light.LightEnergy = (.66f + 3.45f * dusk + .32f * cold) * heat * flicker;
        light.Position = pit + new Vector3(.06f * Sin(time * 4.6f), .67f * flicker, .058f * Cos(time * 5.63f));
        material.SetShaderParameter("wind", time);
        material.SetShaderParameter("wet", Max(rain, snow * .39f));
        material.SetShaderParameter("warmth", heat * flicker);
        flame.SetShaderParameter("clock_s", time);
        flame.SetShaderParameter("heat", heat);
        plume.SetShaderParameter("clock_s", time);
        var smoke = Clamp(heat * .89f + steam, 0, 1);
        particles.VisibleInstanceCount = heat < .012f ? smoke < .01f ? 0 : Wisps : -1;
        if (particles.VisibleInstanceCount == 0) return;
        for (var i = 0; i < Wisps + Sparks; i++)
        {
            var spark = i >= Wisps;
            var seed = i * 2.39996f;
            var age = PosMod(time * (spark ? .67f + .025f * (i % 6) : .254f) + seed, 1);
            var drift = age * age;
            var swirl = seed + age * 3.7f + .37f * Sin(time + seed);
            var radius = spark ? .088f + .54f * age : .037f + .18f * age;
            var rise = spark ? (.44f + age * (1.74f + .72f * Sin(seed)) - .54f * drift) * heat :
                .38f + .13f * heat + 3.72f * age;
            var p = new Vector3(radius * Cos(swirl), rise, radius * Sin(swirl))
                + breeze * ((spark ? .09f : .41f) * drift * (1 + .11f * Sin(time * 1.4f + age)));
            var scale = spark ? new Vector3(.009f, .026f, .009f) * (1 - .6f * age) :
                new Vector3(1.18f, 1.56f, 1) * (.125f + age * .56f);
            var fade = (1 - SmoothStep(.41f, 1, age)) * SmoothStep(0, .13f, age);
            particles.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(scale), p));
            particles.SetInstanceCustomData(i, new Color(age, spark ? 1 : 0, fade * (spark ? heat : smoke), (i % 7) / 7f));
        }
    }

    private const int Wood = 0, Cord = 1, Rock = 2, Skin = 3, Reed = 4, Earth = 5, Clay = 6, Grain = 7, Coal = 8, Plaster = 9, Thatch = 10;
    private static readonly Color Bark = new("755031"), Dark = new("442d23"), Straw = new("cf9c54"),
        Fibre = new("c5975f"), Flint = new("82796d"), Ochre = new("b37447"), Ash = new("372c27");
    private static Vector3 Axis(float angle) => new(Sin(angle), 0, Cos(angle));

    private sealed class Geometry
    {
        private readonly List<Vector3> vertices = new(), normals = new();
        private readonly List<Vector2> uv = new(), data = new();
        private readonly List<Color> colors = new();
        private readonly List<int> indices = new();

        public int Add(Vector3 p, Vector3 n, Color c, float u, float v, int kind, float weight = 0)
        {
            var id = vertices.Count;
            vertices.Add(p);
            normals.Add(n.Normalized());
            uv.Add(new Vector2(u, v));
            data.Add(new Vector2(kind, weight));
            colors.Add(c.SrgbToLinear());
            return id;
        }

        public void Face(int a, int b, int c)
        {
            if ((vertices[b] - vertices[a]).Cross(vertices[c] - vertices[a]).Dot(normals[a]) > 0) (b, c) = (c, b);
            indices.Add(a); indices.Add(b); indices.Add(c);
        }

        public void Quad(int a, int b, int c, int d)
        {
            Face(a, b, c);
            Face(c, b, d);
        }

        public void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color color, int kind, float weight = 0)
        {
            var width = a.DistanceTo(b);
            var i = Add(a, normal, color, 0, 0, kind);
            Add(b, normal, color, width, 0, kind);
            Add(c, normal, color, 0, 1, kind, weight);
            Add(d, normal, color, width, 1, kind, weight);
            Quad(i, i + 1, i + 2, i + 3);
        }

        public void Pole(Vector3 a, Vector3 b, float radius, float tip, Color color, int kind = Wood,
            int sides = 7, bool caps = true)
        {
            var delta = b - a;
            var axis = delta.Normalized();
            var u = axis.Cross(Abs(axis.Y) > .92f ? Vector3.Back : Up).Normalized();
            var v = axis.Cross(u);
            var length = delta.Length();
            var cap = caps && radius > .034f;
            var start = cap ? Add(a, -axis, color.Lightened(.16f), .5f, .5f, Clay) : -1;
            var end = cap ? Add(b, axis, color.Lightened(.19f), .5f, .5f, Clay) : -1;
            for (var i = 0; i <= sides; i++)
            {
                var t = (float)i / sides;
                var n = u * Cos(t * Tau) + v * Sin(t * Tau);
                var p = a + n * radius;
                var q = b + n * tip;
                var k = Add(p, n, color.Darkened(.08f), t, 0, kind);
                Add(q, n, color, t, length, kind, kind == Grain ? 1 : 0);
                if (cap)
                {
                    var s = .5f + Cos(t * Tau) * .5f;
                    var r = .5f + Sin(t * Tau) * .5f;
                    Add(p, -axis, color.Lightened(.16f), s, r, Clay);
                    Add(q, axis, color.Lightened(.19f), s, r, Clay);
                }
                if (i == 0) continue;
                var before = cap ? k - 4 : k - 2;
                Quad(before, k, before + 1, k + 1);
                if (cap) { Face(start, before + 2, k + 2); Face(end, before + 3, k + 3); }
            }
        }

        public ArrayMesh Bake(Material material)
        {
            using var arrays = new Godot.Collections.Array();
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex] = vertices.ToArray();
            arrays[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            arrays[(int)Mesh.ArrayType.Color] = colors.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
            arrays[(int)Mesh.ArrayType.TexUV2] = data.ToArray();
            arrays[(int)Mesh.ArrayType.Index] = indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            mesh.SurfaceSetMaterial(0, material);
            return mesh;
        }
    }

    private sealed class Builder(Func<float, float, float> height, Vector3 center, int seed)
    {
        public readonly Geometry Solid = new(), Flames = new();
        public Vector3 Hearth { get; private set; }
        private readonly Random random = new(seed ^ 0x3c8112);
        private float R(float a, float b) => Lerp(a, b, random.NextSingle());
        private Color Shade(Color c, float amount = .15f) => c.Darkened(R(-amount * .52f, amount));
        private Vector3 Ground(Vector3 p) => new(p.X, height(p.X, p.Z), p.Z);
        private Vector3 At(float x, float z) => Ground(center + new Vector3(x - 12, 0, z + 15));

        public void Erect(int stage)
        {
            Hearth = At(5.3f, -4.6f) + Up * .043f;
            FireCircle();
            LeanTo(stage);
            WoodPile(At(2.03f, -5.52f));
            if (stage < 2) return;
            Roundhouse(At(5, -12.5f), 1.91f, .25f, 1.94f);
            Roundhouse(At(13.55f, -8.75f), 1.72f, -.61f, 1.67f);
            if (stage < 3) return;
            Roundhouse(At(11.6f, -19.8f), 2.02f, -.08f, 1.89f);
            Roundhouse(At(18.9f, -14.6f), 1.84f, -.8f, 1.76f);
            Barley();
        }

        // Knot bands are actual cord wraps, silhouetted against the timber.
        private void Bind(Vector3 p, Vector3 axis, float width, int turns = 3)
        {
            var n = axis.Normalized();
            for (var j = 0; j < turns; j++)
            {
                var a = p + n * (.029f * (j - turns * .5f));
                Solid.Pole(a, a + n * .025f, width, width, Shade(Fibre), Cord, 9, false);
            }
        }

        private void Pebble(Vector3 centerPoint, Vector3 extent, Color color, int kind = Rock)
        {
            const int sides = 7;
            var offset = R(0, Tau);
            var bottom = Solid.Add(centerPoint - Up * extent.Y, -Up, color.Darkened(.23f), 0, 0, kind);
            var top = Solid.Add(centerPoint + Up * extent.Y, Up, color, .5f, 1, kind);
            for (var row = 0; row < 2; row++)
                for (var i = 0; i < sides; i++)
                {
                    var axis = Axis(offset + i * Tau / sides);
                    var n = axis + Up * ((row - .5f) * R(.43f, 1.47f));
                    var p = centerPoint + n * extent * R(.69f, 1.13f);
                    var k = Solid.Add(p, n, row == 0 ? color.Darkened(.21f) : color, i / (float)sides, row, kind);
                    if (i == sides - 1)
                    {
                        var first = k - sides + 1;
                        Solid.Face(row == 0 ? bottom : top, first, k);
                        if (row > 0) Solid.Quad(k - sides, first - sides, k, first);
                    }
                    if (i == 0) continue;
                    Solid.Face(row == 0 ? bottom : top, k - 1, k);
                    if (row > 0) Solid.Quad(k - sides - 1, k - sides, k - 1, k);
                }
        }

        private void FireCircle()
        {
            var centerId = Solid.Add(Hearth, Up, Ash, 0, 0, Earth);
            for (var i = 0; i <= 24; i++)
            {
                var direction = Axis(i * Tau / 24);
                var edge = Ground(Hearth + direction * .88f) + Up * .026f;
                var at = Solid.Add(edge, Up, Ash.Lightened(.17f), edge.X, edge.Z, Earth);
                if (i > 0) Solid.Face(centerId, at - 1, at);
            }
            for (var i = 0; i < 16; i++)
            {
                var direction = Axis((i + R(-.17f, .17f)) * Tau / 16);
                var basePoint = Ground(Hearth + direction * R(.686f, .732f));
                Pebble(basePoint + Up * .077f, new Vector3(R(.16f, .227f), R(.11f, .22f), R(.15f, .21f)), Shade(Flint, .31f));
            }
            for (var i = 0; i < 21; i++)
            {
                var spot = Hearth + Axis(i * 2.4f) * R(.04f, .48f);
                Pebble(spot + Up * .068f, new Vector3(.12f, .077f, .135f), Shade(Ash), i % 3 == 0 ? Rock : Coal);
            }
            for (var i = 0; i < 8; i++)
            {
                var axis = Axis(i * Tau / 8);
                Solid.Pole(Hearth + axis * .55f + Up * .13f, Hearth + axis.Rotated(Up, 1.7f) * .15f + Up * .39f,
                    .088f, .05f, Shade(Ash), Wood);
            }
            for (var i = 0; i < 13; i++) Tongue(i);
            // A split-stick roasting rack on the far side of the fire.
            var left = Ground(Hearth + new Vector3(-.79f, 0, -.29f));
            var right = Ground(Hearth + new Vector3(.79f, 0, -.29f));
            foreach (var p in new[] { left, right })
            {
                Solid.Pole(p - Up * .13f, p + Up * 1.28f, .051f, .029f, Bark);
                Solid.Pole(p + Up * .92f, p + Up * 1.23f + Vector3.Back * .18f, .035f, .017f, Bark);
                Bind(p + Up * 1.06f, Up, .058f);
            }
            Solid.Pole(left + new Vector3(-.24f, 1.105f, .074f), right + new Vector3(.23f, 1.105f, .074f),
                .037f, .031f, Dark);
        }

        private void Tongue(int i)
        {
            var axis = Axis(i * 2.4f);
            var direction = axis * (i < 3 ? .079f : R(.16f, .37f));
            var rise = i < 3 ? R(.74f, 1.07f) : R(.32f, .75f);
            var width = R(.086f, .169f);
            var phase = R(0, 1);
            const int ring = 7;
            for (var j = 0; j <= 10; j++)
            {
                var t = j * .1f;
                var radius = width * (.03f + Pow(1 - t, .79f) * (.7f + .62f * Sin(Pi * t)) *
                    (1 + t * .29f * Sin(phase * Tau + t * 9.4f)));
                var p = direction * (1 - .54f * t) + Up * (.128f + rise * t);
                for (var k = 0; k < ring; k++)
                {
                    var n = Axis(k * Tau / ring);
                    var id = Flames.Add(p + n * radius, n + Up * t * .49f, Colors.White, phase, t, 0);
                    if (j == 0) continue;
                    if (k > 0) Flames.Quad(id - ring - 1, id - ring, id - 1, id);
                    if (k == ring - 1) Flames.Quad(id - ring, id - ring * 2 + 1, id, id - ring + 1);
                }
            }
        }

        private void WoodPile(Vector3 p)
        {
            for (var row = 0; row < 3; row++)
                for (var j = 0; j < 4 - row; j++)
                {
                    var x = .19f * (j - 1.5f + .5f * row);
                    var a = Ground(p + new Vector3(x - .15f, 0, -.51f)) + Up * (.081f + .166f * row);
                    var b = Ground(p + new Vector3(x + .15f, 0, R(.41f, .65f))) + Up * (.081f + .166f * row);
                    Solid.Pole(a, b, .098f, R(.073f, .096f), Shade(Bark, .23f), Wood, 9);
                }
        }

        private void LeanTo(int stage)
        {
            var p = At(1.95f, -7.8f);
            var forward = Axis(.31f);
            var right = Axis(.31f + Pi * .5f);
            Vector3 Foot(float x, float z) => Ground(p + right * x + forward * z);
            Vector3 Ridge(float z) => p + forward * z + Up * (2 + .088f * z);
            Solid.Pole(Ridge(-1.56f), Ridge(1.68f), .082f, .055f, Shade(Bark));
            foreach (var side in new[] { -1, 1 })
            {
                var sideward = right * side;
                // Joined hides sag between the bindings and are pinned with field stones.
                Vector3 Hide(float t, float z)
                {
                    var foot = Foot(side * (1.57f + .07f * Sin(z * 6)), z) + Up * .066f;
                    var sag = Sin(t * Pi) * (.13f + .074f * Sin(z * 5.16f));
                    return foot.Lerp(Ridge(z), t) - sideward * sag + Up * (.045f - .46f * sag);
                }
                for (var j = 0; j < 10; j++)
                {
                    var z = -1.32f + j * .264f;
                    var hue = (j / 2 + side) % 3 == 0 ? new Color("d5af7a") : new Color("bd8854");
                    for (var i = 0; i < 4; i++)
                    {
                        var t = i * .25f;
                        var a = Hide(t, z);
                        var b = Hide(t, z + .264f);
                        var c = Hide(t + .25f, z);
                        var d = Hide(t + .25f, z + .264f);
                        var normal = sideward + Up * (.64f + t * .31f) + forward * (.21f * Sin(z * 5.16f));
                        Solid.Sheet(a, b, c, d, normal, hue, Skin);
                        if (j % 2 == 0) Solid.Pole(a, c, .015f, .016f, Dark, Cord, 4, false);
                        if (j % 2 == 0 && i > 0)
                        {
                            var seam = a + .013f * normal;
                            Solid.Pole(seam - forward * .065f, seam + forward * .061f + Up * .035f,
                                .009f, .009f, Fibre, Cord, 4, false);
                        }
                    }
                    if (j % 2 == 0)
                        Pebble(Foot(1.57f * side, z), new Vector3(.131f, .144f, .16f), Shade(Flint));
                }
                foreach (var z in new[] { -1.34f, 1.34f })
                {
                    var a = Foot(side * 1.55f, z) - Up * .13f;
                    var b = Ridge(z) + forward * (side * .051f);
                    Solid.Pole(a, b.Lerp(a, -.15f), .077f, .043f, Shade(Bark));
                    Bind(b.Lerp(a, .073f), b - a, .063f);
                }
                Solid.Pole(Foot(side * 1.55f, -1.4f) + Up * .083f, Foot(side * 1.55f, 1.4f) + Up * .081f,
                    .069f, .044f, Shade(Bark));
                var a0 = Foot(side * 1.55f, -1.3f);
                var i0 = Solid.Add(a0, forward, Dark, 0, 0, Skin);
                Solid.Add(Foot(0, -1.3f), forward, Dark, 1, 0, Skin);
                Solid.Add(Ridge(-1.3f), forward, Dark, 1, 1, Skin);
                Solid.Face(i0, i0 + 1, i0 + 2);
            }
            // A bed of cut rushes, a rolled pelt, and at the settled stage a basket.
            for (var i = 0; i < 17; i++)
            {
                var x = -.91f + i * .11f;
                Solid.Sheet(Foot(x, 1.16f) + Up * .05f, Foot(x + .11f, 1.16f) + Up * .05f,
                    Foot(x, -.96f) + Up * .05f, Foot(x + .11f, -.96f) + Up * .05f, Up, Shade(Fibre), Reed);
            }
            Solid.Pole(Foot(-.89f, .57f) + Up * .19f, Foot(-.89f, -.74f) + Up * .19f, .168f, .16f, Ochre, Skin, 11);
            if (stage > 1)
            {
                var a = Foot(-1.39f, 1.68f);
                for (var i = 0; i < 12; i++)
                {
                    var r = .22f + .074f * Sin(i * .241f);
                    Solid.Pole(a + Up * (.041f * i), a + Up * (.041f * i + .042f), r, r, Shade(Fibre), Cord, 14, false);
                }
                Solid.Pole(a + Up * .25f, a + Up * .39f, .262f, .24f, Dark, Earth, 14);
            }
        }

        // Bulbous storage vessels with a pinched neck and a rolled clay lip.
        private void Jar(Vector3 foot, float size)
        {
            var clay = Shade(new Color("a85835"));
            var profile = new (float Y, float R)[]
            {
                (-.035f, .142f), (.074f, .212f), (.233f, .269f), (.327f, .262f),
                (.414f, .207f), (.468f, .138f), (.519f, .125f), (.543f, .159f), (.573f, .157f)
            };
            for (var i = 1; i < profile.Length; i++)
            {
                var a = profile[i - 1];
                var b = profile[i];
                Solid.Pole(foot + Up * (size * a.Y), foot + Up * (size * b.Y), a.R * size, b.R * size,
                    i is 3 or 8 ? clay.Darkened(.19f) : clay, Earth, 16, false);
            }
            Solid.Pole(foot + Up * (.431f * size), foot + Up * (.485f * size),
                .138f * size, .124f * size, new Color("2c170f"), Earth, 16);
        }

        private void Porch(Vector3 beam, Vector3 door, Vector3 forward, Vector3 across, float width)
        {
            // A partially rolled reed blind hangs inside, leaving a walkable opening.
            var left = R(0, 1) < .5f ? 1 : -1;
            var corner = beam + across * (left * (width - .11f)) - forward * .107f;
            var tone = Shade(new Color("bc8c51"), .21f);
            for (var i = 0; i < 16; i++)
            {
                var u = i / 15f;
                var a = corner - across * (left * width * 1.7f * u) +
                    forward * (.039f * Cos(i * 1.61f));
                var b = a - Up * (.134f + 1.13f * Exp(-5.24f * u) + R(0, .077f));
                Solid.Pole(a, b, .044f, .042f, Shade(tone), Reed, 6, false);
            }
            var cache = Ground(door - across * (left * (width + .53f)) + forward * .05f);
            Jar(cache, R(.78f, 1.2f));
            Jar(Ground(cache - across * (left * .397f) - forward * .266f), .67f);
        }

        private void Roundhouse(Vector3 p, float radius, float yaw, float walls)
        {
            const int count = 32;
            var eave = p + Up * walls;
            var roofRadius = radius + .47f;
            Vector3 Out(int i) => Axis(yaw + i * Tau / count);
            Vector3 Base(int i) => Ground(p + Out(i) * radius);
            Vector3 Top(int i) => eave + Out(i) * (radius - .057f);
            var adobe = Shade(new Color("c99763"));
            for (var i = 0; i < count; i++)
            {
                var a = Base(i);
                var b = Base(i + 1);
                var c = Top(i);
                var d = Top(i + 1);
                Solid.Pole(c, d, .082f, .08f, Dark, Wood, 6, false);
                if (i < 2 || i >= count - 2) continue;
                Solid.Sheet(a - Up * .17f, b - Up * .17f, c, d, Out(i) + Out(i + 1), adobe, Plaster);
                Pebble(a + Up * .103f, new Vector3(.27f, R(.2f, .32f), .249f), Shade(Flint, .28f));
                if (i % 3 == 0)
                {
                    Solid.Pole(a + Out(i) * .023f, c + Out(i) * .046f, .069f, .053f, Shade(Bark));
                    Bind(c - Up * .25f + Out(i) * .046f, Up, .075f, 2);
                }
            }
            var forward = Out(0);
            var across = Axis(yaw + Pi * .5f);
            var door = p + forward * (radius * .92f);
            var beam = eave + forward * (radius * .92f) - Up * .22f;
            var width = radius * .38f;
            foreach (var side in new[] { -1, 1 })
            {
                var x = across * (width * side);
                Solid.Pole(Ground(door + x) - Up * .132f, beam + x + Up * .27f, .119f, .092f, Bark);
                Bind(beam + x - Up * .169f, Up, .108f, 4);
                var foot = Ground(door + x);
                Solid.Sheet(foot, foot - forward * .7f, beam + x, beam + x - forward * .7f, across * -side, Dark, Earth);
            }
            var lintel = across * (width + .2f);
            Solid.Pole(beam - lintel, beam + lintel, .11f, .092f, Shade(Bark));
            var inset = forward * .69f;
            Solid.Sheet(door - lintel - inset - Up * .46f, door + lintel - inset - Up * .46f,
                beam - lintel - inset + Up * .4f, beam + lintel - inset + Up * .4f, forward, new Color("24190f"), Skin);
            for (var i = 0; i < 3; i++)
                Pebble(Ground(door + forward * (.2f + i * .37f)), new Vector3(.57f - .08f * i, .092f, .28f), Shade(Flint));

            Porch(beam, door, forward, across, width);
            var rise = radius * (R(.79f, .92f) + (radius - 1.7f) * .88f);
            var peak = eave + Up * rise;
            // Five overlapping courses of tied grass, with a thick, irregular cut edge.
            const int sheaves = 64;
            var straw = Shade(Straw, .21f);
            for (var layer = 0; layer < 5; layer++)
            {
                var t = layer * .2f;
                Vector3 Sheaf(int i, bool upper)
                {
                    var angle = Tau * (i + (layer % 2) * .46f) / sheaves + yaw;
                    var u = upper ? t + .236f : t;
                    var r = Lerp(roofRadius, .205f, u) + (upper ? 0 : .096f) + .022f * Sin(angle * 19);
                    var hem = .033f * Sin(angle * 19 + 3.6f * layer) + .036f * Cos(angle * 7 + layer);
                    var y = u * rise - .146f * Sin(u * Pi) + (upper ? .058f : -.04f + hem);
                    return eave + Axis(angle) * r + Up * y;
                }
                for (var i = 0; i < sheaves; i++)
                {
                    var a = Sheaf(i, false);
                    var b = Sheaf(i + 1, false);
                    var c = Sheaf(i, true);
                    var d = Sheaf(i + 1, true);
                    var flank = Axis(yaw + (i + .5f + .46f * (layer % 2)) * Tau / sheaves);
                    var normal = flank + Up * 1.16f;
                    // Track fibre direction across adjoining bundles instead of restarting
                    // the texture and lighting at each rectangular patch.
                    var tint = Shade(straw, .054f);
                    var u = (i + .46f * (layer % 2)) / sheaves;
                    var v = u + 1f / sheaves;
                    var n0 = Axis(yaw + u * Tau) + Up * 1.16f;
                    var n1 = Axis(yaw + v * Tau) + Up * 1.16f;
                    var start = Solid.Add(a, n0, tint, u, t, Thatch);
                    Solid.Add(b, n1, tint, v, t, Thatch);
                    Solid.Add(c, n0, tint, u, t + .236f, Thatch, 1);
                    Solid.Add(d, n1, tint, v, t + .236f, Thatch, 1);
                    Solid.Quad(start, start + 1, start + 2, start + 3);
                    if (layer == 3)
                    {
                        var band = normal.Normalized() * .024f;
                        Solid.Pole(a.Lerp(c, .31f) + band, b.Lerp(d, .31f) + band, .024f, .024f,
                            Dark.Lightened(.061f), Cord, 5, false);
                    }
                    var inside = -flank * (layer == 0 ? .58f : .147f) + Up * .08f;
                    Solid.Sheet(a, b, a + inside, b + inside, -Up, tint.Darkened(.45f), Reed);
                    for (var j = 0; j < (layer == 0 ? 4 : 2); j++)
                    {
                        var pos = R(.02f, .98f);
                        var hem = a.Lerp(b, pos);
                        var end = hem + flank * R(.01f, .084f) - Up * R(.02f, .134f);
                        var length = .32f + .45f * pos;
                        var ray = hem.Lerp(c.Lerp(d, pos), length) + normal * .013f;
                        var bladeWidth = (b - a) * (j % 2 == 0 ? .062f : .116f);
                        var highlight = j % 2 == 0 ? tint.Lightened(.094f) : tint.Darkened(.153f);
                        var point = Solid.Add(end, normal, highlight, 0, 0, Reed);
                        Solid.Add(ray - bladeWidth, normal, highlight, 0, .3f, Reed);
                        Solid.Add(ray + bladeWidth, normal, highlight, .034f, .3f, Reed);
                        Solid.Face(point, point + 1, point + 2);
                    }
                }
            }
            for (var i = 0; i < 6; i++)
            {
                var n = Axis(yaw + i * Tau / 6);
                Solid.Pole(peak - n * .34f - Up * .38f, peak + n * .224f + Up * R(.28f, .47f),
                    .053f, .033f, Shade(Bark));
            }
            Bind(peak + Up * .176f, Up, .142f, 4);
        }

        private void Barley()
        {
            void Fence(Vector3 a, Vector3 b, int count)
            {
                var last = Vector3.Zero;
                for (var i = 0; i <= count; i++)
                {
                    var foot = Ground(a.Lerp(b, i / (float)count));
                    var top = foot + Up * R(.66f, .87f) + Axis(R(0, Tau)) * .064f;
                    Solid.Pole(foot - Up * .11f, top, .049f, .035f, Shade(Bark));
                    if (i > 0)
                    {
                        foreach (var h in new[] { .225f, .506f })
                            Solid.Pole(last + Up * h, foot + Up * h, .032f, .023f, Shade(Bark), Wood, 6, false);
                        Bind(foot.Lerp(top, .7f), top - foot, .057f, 2);
                    }
                    last = foot;
                }
            }
            var a = At(9.91f, -5.45f);
            var b = At(14.3f, -5.45f);
            var c = At(14.3f, -1.8f);
            var d = At(9.91f, -1.8f);
            Fence(a, b, 6);
            Fence(b, c, 5);
            Fence(c, d, 6);
            Fence(d, At(9.91f, -4.09f), 3);
            for (var row = 0; row < 10; row++)
            {
                var x = 10.19f + row * .421f;
                for (var i = 0; i < 15; i++)
                {
                    var z = -5.268f + .219f * i;
                    var foot = At(x, z) + Up * .085f;
                    var end = At(x, z + .219f) + Up * .085f;
                    foreach (var sign in new[] { -1, 1 })
                        Solid.Sheet(At(x + .21f * sign, z), At(x + .21f * sign, z + .219f),
                            foot, end, Up + Vector3.Right * (.25f * sign), Shade(Dark), Earth);
                    for (var stalk = 0; stalk < 3; stalk++)
                    {
                        var n = Axis(R(0, Tau));
                        var root = foot + n * R(.015f, .113f) - Up * .07f;
                        var neck = root + n * R(.045f, .177f) + Up * R(.615f, .933f);
                        var tip = neck + n * .057f + Up * R(.113f, .173f);
                        var straw = Shade(new Color("bcad50"), .25f);
                        Solid.Pole(root, neck, .009f, .006f, straw, Grain, 3, false);
                        Solid.Pole(neck, tip, .027f, .011f, Shade(new Color("e6bd59")), Grain, 4, false);
                        var tangent = n.Cross(Up);
                        var leaf = root.Lerp(neck, .57f);
                        Solid.Sheet(leaf - tangent * .022f, leaf + tangent * .022f,
                            leaf - n * .18f + Up * .132f, leaf - n * .18f + Up * .132f + tangent * .004f,
                            Up + n * .27f, straw, Grain);
                        for (var j = -1; j < 2; j++)
                        {
                            var v = tip.Lerp(neck, .22f * (j + 1));
                            var k = Solid.Add(v, n, Straw, 0, 0, Grain);
                            Solid.Add(v + tangent * .013f, n, Straw, .013f, 0, Grain);
                            Solid.Add(tip + Up * .079f + tangent * (.041f * j), n, Straw, .01f, 1, Grain);
                            Solid.Face(k, k + 1, k + 2);
                        }
                    }
                }
            }
        }
    }
}
