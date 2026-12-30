using Godot;

namespace EarthB.Planet;

// The attachment is the atlas joint, +Z points down the muzzle. Sculpting dimensions are millimetres.
internal partial class DogHead : Node3D
{
    private readonly MeshInstance3D[] ears = new MeshInstance3D[2];
    private MeshInstance3D nose = null!;
    private ShaderMaterial eyes = null!;
    private static readonly StringName Close = "close_lids", Gaze = "gaze";
    private float lastBlink = -1;

    public void Build()
    {
        foreach (var child in GetChildren()) child.QueueFree();
        lastBlink = -1;
        var head = new Surface();
        head.Patch(80, 91, Skull, loop: true);
        head.Attach(this, "Cheeks and muzzle", DogCoat.Fur("ffffff", .0045f));

        var eyeSurface = new Surface();
        var strands = new Surface();
        var pinna = DogCoat.Fur("ffffff", .009f);
        for (var i = 0; i < 2; i++)
        {
            var side = i == 0 ? -1 : 1;
            var ear = new Surface();
            ear.Patch(40, 26, (u, v) => Ear(side, u, v), reverse: side > 0, loop: true);
            ears[i] = ear.Attach(this, side < 0 ? "Left pinna" : "Right pinna", pinna);
            ears[i].Position = new Vector3(side * .066f, .063f, .033f);
            eyeSurface.Patch(32, 16, (u, v) => Eye(side, u, v), reverse: side > 0);
            LipsAndWhiskers(strands, side);
        }
        eyes = new ShaderMaterial { Shader = new Shader { Code = Cornea } };
        eyeSurface.Attach(this, "Eyes", eyes, shadows: false);

        var leather = new Surface();
        leather.Patch(76, 29, Nose, reverse: true, loop: true);
        nose = leather.Attach(this, "Nose leather", Finish(.28f, .52f));
        nose.Position = new(0, .003f, .278f);
        strands.Tube(12, t => FrontPoint(0, -7 - 31 * t), t => 1.25f - .42f * t, new Color("432c21"));
        strands.Attach(this, "Lips and vibrissae", Finish(.65f, .23f), shadows: false);
        Animate(0, 0, 0);
    }

    public void Animate(float time, float sniff, float alert)
    {
        // Asymmetric ear twitches, a slower relaxed blink and two short breaths in a sniff.
        var closing = Mathf.Clamp(1 - Mathf.Abs((time + .74f * Mathf.Sin(time * .83f)) % 4.6f - 2.2f) / .115f, 0, 1);
        var blink = Mathf.SmoothStep(0, 1, closing) + sniff * .09f;
        if (Mathf.Abs(blink - lastBlink) > .001f)
        {
            eyes.SetShaderParameter(Close, Mathf.Min(.975f, blink));
            lastBlink = blink;
        }
        eyes.SetShaderParameter(Gaze, new Vector2(.092f * Mathf.Sin(time * 1.56f), .07f * alert - .12f * sniff));
        var breath = sniff * (.5f + .5f * Mathf.Sin(time * 28f)) * (.68f + .32f * Mathf.Sin(time * 8.1f));
        nose.Scale = new Vector3(1 + .047f * breath, 1 + .035f * breath, 1 + .025f * breath);
        for (var i = 0; i < 2; i++)
        {
            var twitch = Mathf.Pow(Mathf.Max(0, Mathf.Sin(time * (1.38f + i * .39f) + i * 3.1f)), 52);
            var side = i == 0 ? -1 : 1;
            ears[i].Rotation = new(.07f - .14f * alert + .09f * sniff + .14f * twitch,
                side * (.14f + .08f * twitch - .08f * alert), side * (-.09f + .135f * alert - .09f * twitch));
        }
    }

    private static StandardMaterial3D Finish(float roughness, float specular) => new()
    {
        VertexColorUseAsAlbedo = true,
        VertexColorIsSrgb = true,
        Roughness = roughness,
        MetallicSpecular = specular,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled
    };

    // Coronal sections from the occiput to the nose, every 20 mm.
    // Half-width, crown, height of the cheekbone, underside of the mandible.
    private static readonly Vector4[] Sections =
    {
        new(.5f, 24, 23, 22), new(64, 91, 21, -45), new(90, 116, 20, -67),
        new(106, 128, 21, -81), new(116, 135, 19, -90), new(121, 135, 17, -94),
        new(123, 131, 14, -94), new(120, 124, 12, -90), new(111, 113, 10, -84),
        new(98, 99, 8, -78), new(84, 77, 4, -76), new(68, 50, -4, -73),
        new(62, 29, -10, -73), new(58, 21, -13, -71), new(56, 18, -16, -70),
        new(54, 16, -17, -68), new(50, 15, -18, -64), new(38, 13, -16, -54),
        new(.25f, -5, -6, -7)
    };

    private static Vector4 Section(float z)
    {
        var index = Mathf.Clamp((z + 60) / 20, 0, Sections.Length - 1);
        var k = Math.Min((int)index, Sections.Length - 2);
        return Sections[k].CubicInterpolate(Sections[k + 1], Sections[Math.Max(0, k - 1)],
            Sections[Math.Min(Sections.Length - 1, k + 2)], index - k);
    }

    private static float Spread(Vector4 section, float h) =>
        section.X * (1 + .15f * h * h) * Mathf.Sqrt(Mathf.Max(0, 1 - h * h));

    private static float WidthAt(float z, float y)
    {
        var s = Section(z);
        return Spread(s, (y - s.Z) / (y > s.Z ? s.Y - s.Z : s.Z - s.W));
    }

    private static float Bell(float x) => Mathf.Exp(-x * x);

    // These displacements are also sampled by the eyelids, lip line and whisker roots.
    private static float Relief(float x, float y, float z)
    {
        var lateral = Mathf.Abs(x);
        var orbit = Bell((lateral - 64) / 24);
        var brow = 4.5f * Bell((y - 61) / 12) - 3.5f * Bell((y - 39) / 15);
        var cheek = 4.4f * Bell((lateral - 70) / 24) * Bell((y - 9) / 23);
        var muzzle = 3.4f * Bell((lateral - 23) / 15) - 3.1f * Bell(x / 5);
        return z + (orbit * brow + cheek) * Bell((z - 155) / 38)
            + muzzle * Bell((y + 25) / 23) * Mathf.SmoothStep(243, 286, z);
    }

    private static Vector3 FrontPoint(float x, float y)
    {
        var low = 72f;
        var high = 300f;
        for (var i = 0; i < 15; i++)
        {
            var mid = (low + high) / 2;
            if (WidthAt(mid, y) > Mathf.Abs(x)) low = mid;
            else high = mid;
        }
        return new(x, y, Relief(x, y, low));
    }

    private static readonly Color Nape = new("ca8846"), Golden = new("bd793f"), Tan = new("d59a59"),
        Cream = new("f5deb8"), Biscuit = new("e6b172"), Sable = new("79401f"), Liner = new("4d2c20"),
        Concha = new("854b38"), Pinna = new("cb8967"), Leather = new("28201f"),
        Ridge = new("443834"), Nostril = new("080607");

    private static Sample Skull(float u, float v)
    {
        var z = -60 + 360 * v;
        var s = Section(z);
        var h = Mathf.Cos(u * Mathf.Tau);
        var x = Spread(s, h) * (u < .5f ? 1 : -1);
        var y = s.Z + h * (h > 0 ? s.Y - s.Z : s.Z - s.W);
        var lateral = Mathf.Abs(x);
        var baseCoat = Nape.Lerp(Golden, Mathf.SmoothStep(10, 93, z))
            .Lerp(Tan, 1 - Mathf.SmoothStep(2, 88, y));
        // The cream cheek sweeps back from the muzzle under the darker eye mask.
        var cheekEdge = 24 * Bell((lateral - 99) / 36) * Bell((z - 92) / 81);
        var jaw = 1 - Mathf.SmoothStep(-27, 8, y - cheekEdge);
        var mask = Mathf.SmoothStep(138, 201, z) * (1 - Mathf.SmoothStep(-8, 17, y));
        var color = baseCoat.Lerp(Cream, Mathf.Max(jaw, mask));
        var eyeArea = Bell((lateral - 64) / 29) * Bell((z - 144) / 43);
        color = color.Lerp(Sable, .89f * eyeArea * Bell((y - 39) / 21));
        var brow = Bell((lateral - 55) / 16) * Bell((y - 68 + (lateral - 55) * .21f) / 11);
        color = color.Lerp(Cream, .93f * brow * Bell((z - 142) / 44));
        color = color.Lerp(Cream, .68f * Bell((lateral - 74) / 29) * Bell((y - 12) / 14) * Bell((z - 151) / 25));
        color = color.Lerp(Biscuit, .57f * Bell(x / 19) * Bell((y - 64) / 44) * Bell((z - 146) / 47));
        color = color.Lerp(Sable, .43f * Mathf.SmoothStep(245, 289, z) * Mathf.SmoothStep(-31, 0, y));
        return new(new(x, y, Relief(x, y, z)), color);
    }

    private static Sample Ear(int side, float u, float v)
    {
        // The pinna curves inward to a recessed concha then tips forward at the apex.
        var rim = Mathf.Sin(u * Mathf.Tau);
        var facing = Mathf.Cos(u * Mathf.Tau);
        var taper = Mathf.Pow(1 - v, .58f) * (1 + .23f * Mathf.Sin(v * Mathf.Pi));
        var width = 47 * taper + .18f;
        var bend = v * v * v * v;
        var x = 26 * v + 10 * Mathf.Sin(v * Mathf.Pi) + rim * width;
        var y = 168 * v - 27 * bend - 10 * rim * taper;
        var bowl = facing > 0 ? 6 * facing + 19 * rim * rim * Mathf.Sqrt(facing) : 22 * facing;
        var z = -19 * v + 51 * bend + (.44f + .56f * taper) * bowl * (1 - bend) - rim * width * .28f;
        var inner = Mathf.SmoothStep(.25f, .86f, facing) * Mathf.SmoothStep(.055f, .28f, v)
            * (1 - Mathf.SmoothStep(.76f, .97f, v));
        var back = Nape.Lerp(Sable, .22f + .62f * v);
        var lining = Concha.Lerp(Pinna, Mathf.SmoothStep(.18f, .7f, v));
        var rimLight = .68f * Bell((facing - .43f) / .25f) * Bell((v - .46f) / .4f);
        var color = back.Lerp(Biscuit, rimLight).Lerp(lining, inner);
        return new(new(side * x, y, z), color);
    }

    private static Sample Eye(int side, float u, float v)
    {
        var across = 2 * u - 1;
        var up = 2 * v - 1;
        var aperture = Mathf.Sqrt(Mathf.Max(.0004f, 1 - across * across)) * (1 - .21f * across * across);
        var x = side * (61 + 19.2f * across);
        var y = 39 + 3.8f * across + up * aperture * 12.5f;
        var skin = FrontPoint(x, y);
        // The cornea faces partly sideways, so the eye remains visible in profile.
        var dome = (1 - up * up) * aperture * aperture;
        skin.X += side * (.85f + 4.7f * dome);
        skin.Z += 1.05f + 4.1f * dome;
        return new(skin, Colors.White, new(side * across, up));
    }

    // Specular tear film, warm radial iris, limbal ring and a moving upper lid over the curved socket.
    private const string Cornea = """
        shader_type spatial;
        render_mode cull_disabled, specular_schlick_ggx;
        uniform float close_lids = 0.;
        uniform vec2 gaze = vec2(0.);
        void vertex() {
            VERTEX.z -= close_lids * .004 * (1. - UV.x*UV.x) * (1. - UV.y*UV.y);
        }
        void fragment() {
            float top = 1. - 1.44*close_lids;
            float bottom = -1. + .56*close_lids;
            if (UV.y > top || UV.y < bottom) discard;
            float arc = sqrt(max(.0,1.-UV.x*UV.x)) * (1.-.21*UV.x*UV.x);
            vec2 p = vec2(1.51*UV.x,arc*UV.y) - gaze;
            float radius = length(p);
            float a = atan(p.y,p.x);
            float striae = .87+.08*sin(42.*a+radius*2.)+.05*sin(93.*a);
            vec3 iris = mix(vec3(.034,.013,.005),vec3(.123,.049,.018),smoothstep(.51,.88,radius))*striae;
            vec3 c = mix(vec3(.004,.002,.002),iris,smoothstep(.65,.72,radius));
            c = mix(c,vec3(.018,.009,.007),smoothstep(.85,1.,radius));
            float lid = smoothstep(.0,.19,min(top-UV.y,UV.y-bottom)) * (1.-smoothstep(.83,1.,abs(UV.x)));
            ALBEDO = mix(vec3(.009,.005,.004),c*(1.-.39*UV.y),lid);
            vec2 shine = (p-vec2(-.24,.32))*vec2(.85,1.25);
            // Keep the skylight on the upper cornea. A hard sun streak can hide a pupil at game scale.
            float sky = smoothstep(.15, .83, p.y) * (1. - smoothstep(.64, .98, radius));
            EMISSION = (vec3(.052,.075,.105)*sky + vec3(.9,.94,1.) * exp(-dot(shine,shine)*44.)) * lid;
            SPECULAR = .115;
            ROUGHNESS = mix(.5,.365,lid);
        }
        """;

    private static Sample Nose(float u, float v)
    {
        var theta = u * Mathf.Tau;
        var phi = .004f + 1.92f * v;
        var up = Mathf.Cos(theta) * Mathf.Sin(phi);
        var lateral = Mathf.Sin(theta) * Mathf.Sin(phi);
        var x = 35.5f * lateral * (1 + .23f * up);
        var y = 20.5f * up + 2 * lateral * lateral;
        var lobe = Mathf.Abs(x);
        var slot = (y - 1.7f + .24f * (lobe - 16)) / 5.4f;
        var d = Mathf.Sqrt(Mathf.Pow((lobe - 16.5f) / 9.2f, 2) + slot * slot);
        var slit = Bell((y + 2.1f + .35f * (lobe - 25)) / 1.55f) * Mathf.SmoothStep(18, 26, lobe);
        var nostril = Mathf.Max(1 - Mathf.SmoothStep(.62f, 1.04f, d), slit);
        var z = 33f * Mathf.Cos(phi) - 6.1f * nostril - 1.9f * Bell(x / 2.4f) + 1.28f * Bell((d - 1.12f) / .26f);
        var grain = .5f + .5f * Mathf.Sin(x * 3.3f + Mathf.Sin(y * 2.8f)) * Mathf.Sin(y * 3.7f - x);
        var leather = Leather.Lerp(Ridge, grain * .49f + .15f * up);
        return new(new(x, y, z), leather.Lerp(Nostril, nostril));
    }

    private static Vector3 SidePoint(int side, float y, float z)
    {
        var x = WidthAt(z, y) * side;
        return new(x, y, Relief(x, y, z));
    }

    private static void LipsAndWhiskers(Surface surface, int side)
    {
        Vector3 Lip(float t) => SidePoint(side,
            -31 - 7 * Mathf.SmoothStep(0, .54f, t) - 2.8f * Mathf.Sin(t * Mathf.Pi), 142 + 127 * t);
        surface.Tube(32, Lip, t => .93f + 1.25f * Bell((t - .2f) / .32f), Liner);
        var corner = Lip(1);
        surface.Tube(18, t => FrontPoint(corner.X * (1 - t), -38 - 3 * Mathf.Sin(t * Mathf.Pi)),
            t => 1.1f + .5f * t, Liner);

        var lightHair = new Color("f2e5d4");
        var darkHair = new Color("856453");
        for (var row = 0; row < 2; row++)
            for (var i = 0; i < 5; i++)
            {
                var start = SidePoint(side, -11 - row * 11 - 2.6f * Mathf.Sin(i * 1.4f), 209 + 13 * i + row * 5);
                var direction = new Vector3(side * (54 - 2 * i), 6 - 10 * row, -37 + i * 14);
                surface.Tube(3, t => start + direction * (.052f * t), t => 1.5f * (1 - .7f * t), Liner);
                surface.Tube(7, t => start + direction * t - Vector3.Up * (9 * t * t),
                    t => .64f - .55f * t, (row + i) % 3 == 0 ? darkHair : lightHair);
            }
        for (var i = 0; i < 3; i++)
        {
            var start = FrontPoint(side * (59 + i * 6), 62 + 2 * i);
            var direction = new Vector3(side * (16 + i * 5), 17 - i * 3, 21 - i * 2);
            surface.Tube(6, t => start + direction * t + Vector3.Up * (3 * Mathf.Sin(Mathf.Pi * t)),
                t => .4f - .34f * t, Biscuit);
        }
    }

    private readonly record struct Sample(Vector3 Point, Color Color, Vector2 Uv = default);

    // A single indexed surface per independently moving part. Shared normals continue through the seam.
    private sealed class Surface
    {
        private readonly List<Vector3> points = new(), normals = new();
        private readonly List<Color> colors = new();
        private readonly List<Vector2> uv = new();
        private readonly List<int> indices = new();

        public void Patch(int columns, int rows, Func<float, float, Sample> at, bool reverse = false, bool loop = false)
        {
            var start = points.Count;
            var stride = columns + 1;
            for (var j = 0; j <= rows; j++)
                for (var i = 0; i <= columns; i++)
                {
                    var sample = at(i / (float)columns, j / (float)rows);
                    points.Add(sample.Point);
                    colors.Add(sample.Color);
                    uv.Add(sample.Uv);
                }
            for (var j = 0; j <= rows; j++)
                for (var i = 0; i <= columns; i++)
                {
                    var k = start + j * stride + i;
                    var left = i == 0 ? loop ? k + columns - 1 : k : k - 1;
                    var right = i == columns ? loop ? k - columns + 1 : k : k + 1;
                    var du = points[right] - points[left];
                    var dv = points[j == rows ? k : k + stride] - points[j == 0 ? k : k - stride];
                    normals.Add((reverse ? du.Cross(dv) : dv.Cross(du)).Normalized());
                    if (i == columns || j == rows) continue;
                    var b = reverse ? k + stride : k + 1;
                    var d = reverse ? k + 1 : k + stride;
                    indices.Add(k); indices.Add(b); indices.Add(d);
                    indices.Add(d); indices.Add(b); indices.Add(k + stride + 1);
                }
        }

        public void Tube(int count, Func<float, Vector3> center, Func<float, float> radius, Color color)
        {
            var path = new Vector3[count + 1];
            for (var i = 0; i <= count; i++) path[i] = center(i / (float)count);
            Patch(6, count, (u, t) =>
            {
                var i = Mathf.RoundToInt(t * count);
                var axis = (path[Math.Min(i + 1, count)] - path[Math.Max(i - 1, 0)]).Normalized();
                var x = axis.Cross(Mathf.Abs(axis.Y) > .87f ? Vector3.Right : Vector3.Up).Normalized();
                var radial = x * Mathf.Cos(u * Mathf.Tau) + axis.Cross(x) * Mathf.Sin(u * Mathf.Tau);
                return new Sample(path[i] + radius(t) * radial, color);
            }, reverse: true, loop: true);
        }

        public MeshInstance3D Attach(Node3D node, string name, Material material, bool shadows = true)
        {
            using var data = new Godot.Collections.Array();
            data.Resize((int)Mesh.ArrayType.Max);
            var metres = points.ToArray();
            for (var i = 0; i < metres.Length; i++) metres[i] *= .001f;
            data[(int)Mesh.ArrayType.Vertex] = metres;
            data[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            data[(int)Mesh.ArrayType.Color] = colors.ToArray();
            data[(int)Mesh.ArrayType.TexUV] = uv.ToArray();
            data[(int)Mesh.ArrayType.Index] = indices.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
            var part = new MeshInstance3D { Name = name, Mesh = mesh, MaterialOverride = material };
            if (!shadows) part.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            node.AddChild(part);
            return part;
        }
    }
}
