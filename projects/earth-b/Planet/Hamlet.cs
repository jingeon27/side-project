using Godot;

namespace EarthB.Planet;

// Keep the buildings in one static mesh. Only the mill's sail assembly and the smoke move.
internal partial class Hamlet : Node3D
{
    private MeshInstance3D? sails;
    private StandardMaterial3D? lamplight;
    private const float Daylight = .32f;
    private float intensity = Daylight, rotationSpeed, targetSpeed;
    private CpuParticles3D? chimneys;

    public void Build(Func<float, float, float> ground, Vector3 center, int level, int seed)
    {
        foreach (var child in GetChildren()) child.QueueFree();
        sails = null;
        chimneys = null;
        var village = new Village(this, ground, center, seed);
        village.Build(Math.Clamp(level, 1, 4));
    }

    // One material for every pane and gate lantern, without per-lamp lights or shadow maps.
    public void LightWindows(float warmth)
    {
        var next = Mathf.Lerp(Daylight, 1.56f, Mathf.SmoothStep(0, 1, Math.Clamp(warmth, 0f, 1f)));
        if (Mathf.Abs(next - intensity) < .002f) return;
        intensity = next;
        if (lamplight != null) lamplight.EmissionEnergyMultiplier = next;
    }

    internal void Weather(HabitatConditions conditions)
    {
        var wind = conditions.Wind;
        // The mill is braked for storms. Leave some momentum when a gust dies away.
        var normal = new Vector2(-.426f, .905f);
        var cross = Mathf.Abs(wind.Dot(normal));
        targetSpeed = conditions.Severe ? 0 : 1.21f * Mathf.SmoothStep(.43f, 8, cross);
        if (chimneys == null) return;
        var drift = new Vector3(wind.X, 0, wind.Y).LimitLength(11);
        chimneys.Gravity = Vector3.Up * .042f + drift * .083f;
        chimneys.Direction = (Vector3.Up + drift * .096f).Normalized();
    }

    public override void _Process(double delta)
    {
        if (sails == null || !IsVisibleInTree()) return;
        var dt = (float)Math.Min(delta, .1);
        rotationSpeed = Mathf.MoveToward(rotationSpeed, targetSpeed, dt * .33f);
        sails.RotateObjectLocal(Vector3.Back, -rotationSpeed * dt);
    }

    private sealed class Village(Hamlet scene, Func<float, float, float> ground, Vector3 center, int seed)
    {
        private static readonly Color Oak = new("644331"), Walnut = new("462f27"), Plank = new("996844"),
            Cream = new("e6cfaa"), Stone = new("968878"), Mortar = new("655e56"), Slate = new("485761"),
            Clay = new("a94830"), Copper = new("a87345"), Iron = new("383738"), Linen = new("f0e2bd"),
            Amber = new("e3aa6b");
        private static readonly Color[] Roofs = { Clay, new("7c3d30"), new("a55c3c"), Slate, new("754335") };
        private static readonly Color[] Shutters = { new("47665d"), new("66734e"), new("854535"), new("41606e") };
        private readonly Random random = new(seed);
        private readonly Batch solid = new(), panes = new();
        private readonly Transform3D plan = new(new Basis(Vector3.Up, -.36f), center);
        private readonly List<Vector3> vents = new();

        public void Build(int level)
        {
            Mill();
            // Leave an unobstructed corridor in front of the sails and between opposing gables.
            Cottage(-5.9f, 1.1f, .36f, 0);
            Cottage(6.25f, -.95f, -.52f, 1);
            if (level >= 2)
            {
                Cottage(-2.7f, -6.45f, .38f, 2);
                Cottage(5.6f, 5.35f, -.42f, 3);
            }
            if (level >= 3)
            {
                Cottage(-7.55f, -4.55f, .64f, 4);
                Cottage(-5.1f, 6.5f, .61f, 5);
            }
            if (level >= 4) Cottage(3.35f, -6.95f, -.12f, 6);

            Well();
            solid.Pose = panes.Pose = Transform3D.Identity;
            var leftGate = new Vector2(-2.4f, 10.65f);
            var rightGate = new Vector2(1.55f, 10.35f);
            Fence(new(-9.5f, 5.5f), new(-7.25f, 8.7f), 3);
            Fence(new(-7.25f, 8.7f), leftGate, 4);
            Fence(rightGate, new(6.9f, 9.05f), 4);
            Fence(new(6.9f, 9.05f), new(9.6f, 5.8f), 3);
            Lantern(leftGate);
            Lantern(rightGate);
            Footpath();
            MarketShelter();
            solid.Place(scene, "Limestone and oak", textured: true);
            scene.lamplight = panes.Place(scene, "Lamplight", lit: true)?.MaterialOverride as StandardMaterial3D;
            if (scene.lamplight != null) scene.lamplight.EmissionEnergyMultiplier = scene.intensity;
            if (vents.Count != 0) Chimneys();
        }

        private Color Weathered(Color color, float variation = .1f)
        {
            var v = 1 + (float)(random.NextDouble() * 2 - 1) * variation;
            return new Color(color.R * v, color.G * v, color.B * v);
        }

        private Vector3 Surface(Vector2 point)
        {
            var p = plan * new Vector3(point.X, 0, point.Y);
            return new(p.X, ground(p.X, p.Z), p.Z);
        }

        // The lowest edge of each foundation is buried. The top clears the highest corner.
        private bool Lot(float x, float z, float yaw, float w, float d, out float depth)
        {
            var basis = plan.Basis * new Basis(Vector3.Up, yaw);
            var site = Surface(new(x, z));
            var low = site.Y;
            var high = site.Y;
            for (var i = -1; i <= 1; i++)
                for (var j = -1; j <= 1; j++)
                {
                    var p = site + basis * new Vector3(i * w, 0, j * d);
                    var h = ground(p.X, p.Z);
                    low = Math.Min(low, h);
                    high = Math.Max(high, h);
                }
            depth = high - low + .32f;
            site.Y = high + .14f;
            solid.Pose = panes.Pose = new Transform3D(basis, site);
            return low > .4f;
        }

        private void Cottage(float x, float z, float yaw, int index)
        {
            var w = 1.67f + (index % 3) * .11f;
            var d = 1.76f + (index % 2) * .28f;
            if (!Lot(x, z, yaw, w, d, out var depth)) return;
            var frame = solid.Pose;
            var tall = index is 1 or 2 or 6;
            var eave = tall ? 4.05f : 2.69f;
            var rise = w * (tall ? .86f : .94f);
            var render = Weathered(Cream, .07f);
            var shutter = Shutters[index % Shutters.Length];
            var roof = Roofs[index % Roofs.Length];
            solid.Box(new(0, (.42f - depth) / 2, 0), new(2 * w + .09f, depth + .42f, 2 * d + .09f), Mortar);
            solid.Box(new(0, eave / 2 + .19f, 0), new(w * 2, eave - .38f, d * 2), render);

            for (var face = 0; face < 4; face++)
            {
                var half = face % 2 == 0 ? w : d;
                var front = face % 2 == 0 ? d : w;
                solid.Pose = panes.Pose = frame * new Transform3D(new Basis(Vector3.Up, face * Mathf.Pi / 2), Vector3.Zero);
                for (var row = 0; row < 3; row++)
                {
                    var unit = 2 * half / 6;
                    for (var k = 0; k < 6; k++)
                    {
                        var u = (k + .5f) * unit - half;
                        solid.Box(new(u, .28f - row * .285f, front + .034f),
                            new(unit - .014f, .262f, .068f), Weathered(Stone, .17f));
                    }
                }
                foreach (var u in new[] { -half + .04f, half - .04f })
                    solid.Box(new(u, eave / 2, front + .012f), new(.145f, eave + .1f, .13f), Walnut);
                foreach (var h in new[] { .47f, eave - .06f })
                    solid.Box(new(0, h, front + .025f), new(2 * half + .12f, .155f, .145f), Oak);
                if (face == 0)
                {
                    Door(front, .84f, 1.91f);
                    solid.Block(new(0, 2.14f, front + .34f), new(.68f, 0, 0), new(0, .062f, .014f),
                        new(0, -.09f, .36f), Walnut);
                    for (var tile = -3; tile <= 3; tile++)
                        solid.Block(new(tile * .196f, 2.218f, front + .34f), new(.094f, 0, 0),
                            new(0, .024f, .006f), new(0, -.097f, .385f), Weathered(roof));
                }
                else solid.Box(new(0, eave / 2, front + .012f), new(.13f, eave, .105f), Oak);
                for (var side = -1; side <= 1; side += 2)
                {
                    Window(side * half * .604f, 1.46f, front, .62f, .94f, shutter);
                    if (face == 0) WindowBox(side * half * .604f, front);
                    if (!tall) continue;
                    Window(side * half * .53f, 3.13f, front, .67f, .87f, shutter);
                    solid.Beam(new(side * (half - .08f), 3.78f, front + .055f),
                        new(side * (half - .56f), 2.47f, front + .055f), .105f, Oak);
                }
                if (tall)
                {
                    solid.Box(new(0, 2.31f, front + .038f), new(half * 2 + .22f, .2f, .17f), Walnut);
                    solid.Box(new(0, 3.15f, front + .03f), new(.13f, 1.65f, .115f), Oak);
                }
                if (face % 2 != 0) continue;
                var peak = new Vector3(0, eave + rise, front);
                solid.Triangle(new(-w, eave, front), new(w, eave, front), peak, render);
                foreach (var side in new[] { -1, 1 })
                {
                    solid.Beam(new(side * w, eave, front + .05f), peak + Vector3.Back * .05f, .14f, Walnut);
                    solid.Beam(new(side * .38f, eave, front + .045f),
                        new(side * .98f, eave + rise * .45f, front + .045f), .108f, Oak);
                }
                Window(0, eave + .55f, front, .53f, .64f, shutter, false);
            }
            solid.Pose = panes.Pose = frame;
            Roof(w, d, eave, rise, roof);
            var stack = new Vector3(index % 2 == 0 ? .92f : -.92f, eave + rise + .55f, -.67f);
            solid.Box(stack - Vector3.Up * .87f, new(.5f, 1.76f, .54f), Weathered(Stone));
            for (var j = 0; j < 4; j++)
                solid.Box(stack - Vector3.Up * (j * .195f), new(.52f, .14f, .56f), Weathered(Clay));
            solid.Box(stack + Vector3.Up * .12f, new(.68f, .125f, .72f), Mortar);
            solid.Box(stack + Vector3.Up * .19f, new(.37f, .025f, .38f), Iron);
            if (index is 0 or 1 or 3 or 5) vents.Add(frame * (stack + Vector3.Up * .2f));
            Barrel(new(-w * .72f, -.12f, d + .49f));
        }

        private void Window(float x, float y, float z, float width, float height, Color shutter, bool shutters = true)
        {
            solid.Box(new(x, y, z + .048f), new(width + .13f, height + .14f, .105f), Walnut);
            var across = Vector3.Right * (width * .5f);
            panes.Panel(new(x, y - height * .19f, z + .12f), across, Vector3.Up * (height * .31f), Amber);
            panes.Panel(new(x, y + height * .31f, z + .12f), across, Vector3.Up * (height * .19f), new Color("789199"));
            solid.Box(new(x, y, z + .132f), new(.054f, height, .041f), Oak);
            solid.Box(new(x, y + height * .12f, z + .132f), new(width, .048f, .043f), Oak);
            solid.Box(new(x, y - height / 2 - .066f, z + .092f), new(width + .21f, .1f, .235f), Plank);
            if (!shutters) return;
            foreach (var side in new[] { -1, 1 })
            {
                var leaf = x + side * (width * .65f + .1f);
                solid.Box(new(leaf, y, z + .049f), new(width * .33f, height + .03f, .08f), shutter);
                foreach (var h in new[] { -.31f, .31f })
                    solid.Box(new(leaf, y + h * height, z + .091f), new(width * .34f, .046f, .032f), Oak);
            }
        }

        private void WindowBox(float x, float z)
        {
            solid.Box(new(x, .881f, z + .22f), new(.87f, .182f, .211f), Walnut);
            solid.Box(new(x, .94f, z + .22f), new(.92f, .067f, .23f), Plank);
            for (var i = 0; i < 9; i++)
            {
                var h = .064f + random.NextSingle() * .095f;
                var root = new Vector3(x - .37f + i * .092f, .977f, z + .204f + .066f * (i % 2));
                solid.Round(root, h, .077f, .042f, Weathered(new Color("47642d"), .22f), 5);
                if (i % 2 == 0) solid.Round(root + Vector3.Up * h, .071f, .05f, .031f,
                    i % 4 == 0 ? new Color("c53b34") : new Color("f0bc83"), 5);
            }
        }

        private void Door(float z, float width, float height)
        {
            solid.Box(new(0, height / 2, z + .088f), new(width + .22f, height + .15f, .17f), Walnut);
            for (var i = 0; i < 6; i++)
                solid.Box(new((i - 2.5f) * width / 6, height / 2, z + .18f),
                    new(width / 6 - .01f, height, .082f), Weathered(Plank));
            foreach (var y in new[] { .36f, height - .33f })
                solid.Box(new(-width * .25f, y, z + .224f), new(width * .48f, .055f, .04f), Iron);
            solid.Box(new(width * .32f, .95f, z + .23f), new(.092f, .095f, .09f), Copper);
            solid.Box(new(0, -.105f, z + .31f), new(width + .32f, .26f, .57f), Stone);
            solid.Box(new(0, -.29f, z + .67f), new(width + .48f, .29f, .33f), Mortar);
        }

        private void Roof(float w, float d, float eave, float rise, Color color)
        {
            var top = new Vector3(0, eave + rise + .09f, 0);
            foreach (var sign in new[] { -1, 1 })
            {
                var fall = new Vector3(sign * (w + .25f), -rise - .26f, 0);
                var across = Vector3.Back * -sign;
                var outwards = fall.Cross(across).Normalized();
                var length = 2 * d + .59f;
                var start = top - across * (length / 2);
                solid.Quad(start, start + fall, start + fall + across * length, start + across * length, Walnut);
                solid.Beam(start + fall, start + fall + across * length, .14f, Walnut);
                solid.Beam(start, start + fall, .14f, Oak);
                solid.Beam(start + across * length, start + across * length + fall, .14f, Oak);

                var rows = Mathf.CeilToInt(fall.Length() / .33f);
                var span = length / Mathf.CeilToInt(length / .265f);
                for (var j = 0; j < rows; j++)
                {
                    var a = start + fall * ((float)j / rows) + outwards * .035f;
                    var b = start + fall * ((j + 1.03f) / rows) + outwards * .09f;
                    for (var k = -(j % 2) * span / 2; k < length - .01f; k += span)
                    {
                        var left = across * (Math.Max(k, 0) + .004f);
                        var right = across * (Math.Min(k + span, length) - .004f);
                        var tile = Weathered(color, .135f);
                        solid.Quad(a + left, b + left, b + right, a + right, tile);
                        solid.Quad(b + left, b + left - outwards * .063f, b + right - outwards * .063f,
                            b + right, tile.Darkened(.24f));
                    }
                }
            }
            solid.Beam(top + Vector3.Forward * (d + .37f), top + Vector3.Back * (d + .37f), .225f, color.Darkened(.13f));
        }

        private void Mill()
        {
            if (!Lot(0, 0, -.08f, 2.05f, 2.05f, out var depth)) return;
            var frame = solid.Pose;
            solid.Round(new(0, -depth, 0), depth + .17f, 2.18f, 2.14f, Mortar, 28);
            solid.Round(Vector3.Zero, 7.5f, 2.105f, 1.175f, Cream, 32);

            // Separate wedge-shaped courses follow the pitch of the lower stone tower.
            static Vector3 Wall(float angle, float h)
            {
                var r = 2.16f - .125f * h;
                return new Vector3(Mathf.Sin(angle) * r, h, Mathf.Cos(angle) * r);
            }
            for (var row = 0; row < 11; row++)
            {
                var y = row * .299f;
                for (var i = 0; i < 20; i++)
                {
                    var a = (i + .5f * (row % 2)) * Mathf.Tau / 20;
                    var b = a + Mathf.Tau / 20 - .009f;
                    solid.Quad(Wall(a, y), Wall(b, y), Wall(b, y + .281f), Wall(a, y + .281f),
                        Weathered(new Color("ae9c81"), .16f));
                }
            }
            // Recess the vertical doorway into the sloping masonry and follow the taper upstairs.
            solid.Box(new(0, .98f, 1.91f), new(1.34f, 2.02f, .51f), Stone);
            solid.Box(new(0, 2.035f, 1.965f), new(1.52f, .16f, .59f), Mortar);
            Door(2.14f, 1.03f, 1.9f);
            Barrel(new(-1.13f, 0, 2.3f));
            Barrel(new(-1.78f, 0, 1.91f));

            for (var n = 0; n < 6; n++)
            {
                var yaw = new Basis(Vector3.Up, n * Mathf.Tau / 6);
                var slope = new Basis(Vector3.Right, -Mathf.Atan((2.105f - 1.175f) / 7.5f));
                solid.Pose = panes.Pose = frame * new Transform3D(yaw * slope, yaw * new Vector3(0, 4.73f, 1.51f));
                Window(0, 0, 0, .55f, .96f, Shutters[0], false);
            }
            solid.Pose = panes.Pose = frame;
            solid.Round(new(0, 3.11f, 0), .19f, 2.3f, 2.34f, Oak, 24);
            for (var n = 0; n < 24; n++)
            {
                var a = Mathf.Tau * n / 24;
                var b = Mathf.Tau * (n + 1) / 24;
                var p = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var q = new Vector3(Mathf.Sin(b), 0, Mathf.Cos(b));
                solid.Beam(p * 1.83f + Vector3.Up * 2.47f, p * 2.26f + Vector3.Up * 3.13f, .105f, Walnut);
                solid.Beam(p * 2.22f + Vector3.Up * 3.23f, p * 2.22f + Vector3.Up * 4, .078f, Walnut);
                foreach (var y in new[] { 3.56f, 3.98f })
                    solid.Beam(p * 2.22f + Vector3.Up * y, q * 2.22f + Vector3.Up * y, .088f, Oak);
            }
            solid.Round(new(0, 5.82f, 0), .1f, 1.47f, 1.45f, Oak, 24);
            solid.Round(new(0, 7.04f, 0), .24f, 1.37f, 1.53f, Walnut, 24);
            // Four overlapping courses give the dark timber cap a curved silhouette.
            solid.Round(new(0, 7.25f, 0), .48f, 1.72f, 1.54f, Slate, 24);
            solid.Round(new(0, 7.69f, 0), .47f, 1.59f, 1.24f, Slate.Lightened(.055f), 24);
            solid.Round(new(0, 8.12f, 0), .43f, 1.32f, .85f, Slate, 24);
            solid.Round(new(0, 8.51f, 0), .57f, .91f, .085f, Slate.Lightened(.065f), 24);
            solid.Round(new(0, 9.04f, 0), .28f, .13f, .04f, Copper, 12);

            var axle = new Vector3(0, 7.72f, 2.88f);
            solid.Pose = frame * new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2), axle - Vector3.Back * 1.7f);
            solid.Round(Vector3.Zero, 1.73f, .33f, .234f, Walnut, 16);
            solid.Pose = frame;

            var rotor = new Batch();
            for (var i = 0; i < 4; i++)
            {
                rotor.Pose = new Transform3D(new Basis(Vector3.Back, i * Mathf.Pi / 2), Vector3.Zero);
                rotor.Beam(Vector3.Zero, new(0, 4.42f, 0), .15f, Walnut);
                rotor.Beam(new(.84f, 1.04f, .09f), new(1.02f, 4.42f, .13f), .06f, Oak);
                for (var rib = 0; rib <= 12; rib++)
                {
                    var t = rib / 12f;
                    var y = 1.04f + 3.38f * t;
                    rotor.Beam(new(-.22f, y, -.025f), new(.84f + .18f * t, y, .09f + .04f * t), .05f, Plank);
                }
                // The canvas billows between three vertical battens, with an exposed wooden tip.
                for (var strip = 0; strip < 3; strip++)
                {
                    var left = strip / 3f;
                    var right = (strip + 1) / 3f;
                    static Vector3 Sail(float u, float v) =>
                        new(.074f + u * (.736f + .155f * v), 1.31f + 2.82f * v,
                            .044f + .104f * u + .095f * Mathf.Sin(u * Mathf.Pi));
                    rotor.Quad(Sail(left, 0), Sail(right, 0), Sail(right, 1), Sail(left, 1), Weathered(Linen, .04f));
                    rotor.Beam(Sail(left, 0), Sail(left, 1), .029f, Plank);
                    rotor.Quad(Sail(left, .85f), Sail(right, .85f), Sail(right, .9f), Sail(left, .9f),
                        Clay.Darkened(.18f), .006f);
                }
            }
            rotor.Pose = new Transform3D(new Basis(Vector3.Right, Mathf.Pi / 2), Vector3.Forward * .21f);
            rotor.Round(Vector3.Zero, .43f, .38f, .32f, Walnut, 16);
            rotor.Round(new(0, .415f, 0), .055f, .34f, .33f, Copper, 16);
            rotor.Round(new(0, .465f, 0), .17f, .165f, .11f, Iron, 12);
            scene.sails = rotor.Place(scene, "Windmill sails");
            if (scene.sails != null) scene.sails.Transform = frame * new Transform3D(new Basis(Vector3.Back, .64f), axle);
        }

        private void Barrel(Vector3 location)
        {
            var point = solid.Pose * location;
            var y = ground(point.X, point.Z);
            if (y <= .4f) return;
            location.Y = y - solid.Pose.Origin.Y - .035f;
            solid.Round(location, .38f, .24f, .31f, Plank, 12);
            solid.Round(location + Vector3.Up * .38f, .39f, .31f, .24f, Plank, 12);
            foreach (var band in new[] { .11f, .39f, .665f })
            {
                var radius = band == .39f ? .32f : .277f;
                solid.Round(location + Vector3.Up * band, .039f, radius, radius, Iron, 12);
            }
        }

        private void Well()
        {
            if (!Lot(2.05f, 5.32f, -.34f, .98f, .88f, out var depth)) return;
            solid.Round(new(0, -depth, 0), depth + .58f, .83f, .78f, Stone, 14);
            solid.Round(new(0, .58f, 0), .05f, .675f, .675f, new Color("34474c"), 16);
            for (var i = 0; i < 14; i++)
            {
                var a = i * Mathf.Tau / 14;
                var radial = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                solid.Block(.756f * radial + Vector3.Up * .67f, radial.Cross(Vector3.Down) * .17f,
                    Vector3.Up * .103f, radial * .133f, Weathered(Stone));
            }
            foreach (var side in new[] { -1, 1 })
                solid.Box(new(.78f * side, 1.42f, 0), new(.155f, 1.74f, .16f), Oak);
            solid.Beam(new(-.96f, 1.78f, 0), new(1.05f, 1.78f, 0), .14f, Plank);
            solid.Beam(new(0, 1.78f, .08f), new(0, .64f, .08f), .031f, Walnut);
            solid.Beam(new(1.05f, 1.78f, 0), new(1.05f, 1.54f, 0), .065f, Iron);
            Roof(.94f, .67f, 2.26f, .54f, Clay);
        }

        private void Fence(Vector2 a, Vector2 b, int spans)
        {
            var previous = Surface(a);
            for (var i = 0; i <= spans; i++)
            {
                var p = Surface(a.Lerp(b, i / (float)spans));
                if (p.Y > .4f)
                {
                    solid.Box(p + Vector3.Up * .44f, new(.122f, 1.05f, .122f), Weathered(Oak));
                    if (i != 0 && previous.Y > .4f)
                        foreach (var h in new[] { .37f, .8f })
                            solid.Beam(previous + Vector3.Up * h, p + Vector3.Up * h, .092f, Weathered(Plank));
                }
                previous = p;
            }
        }

        private void Lantern(Vector2 gate)
        {
            var foot = Surface(gate);
            if (foot.Y <= .4f) return;
            Vector3 At(float y) => foot + Vector3.Up * y;
            solid.Box(At(1.28f), new(.108f, .81f, .108f), Oak);
            solid.Round(At(.89f), .105f, .122f, .095f, Iron, 8);
            solid.Round(At(1.62f), .114f, .082f, .19f, Iron, 8);
            panes.Round(At(1.73f), .398f, .143f, .19f, new Color("ffd89e"), 6);
            for (var i = 0; i < 6; i++)
            {
                var direction = Vector3.Back.Rotated(Vector3.Up, i * Mathf.Tau / 6);
                solid.Beam(At(1.73f) + direction * .143f, At(2.13f) + direction * .19f, .026f, Iron);
            }
            solid.Round(At(2.12f), .05f, .245f, .235f, Iron, 6);
            solid.Round(At(2.17f), .145f, .234f, .052f, Copper, 6);
            solid.Round(At(2.31f), .083f, .052f, .026f, Iron, 6);
        }

        private void Footpath()
        {
            for (var i = 0; i < 24; i++)
            {
                var z = 2.72f + .373f * i;
                var x = -.73f * Mathf.Sin((z - 2.72f) * .44f);
                for (var j = 0; j < 3; j++)
                {
                    var p = Surface(new(x + (j - 1) * .44f, z + .045f * (j % 2)));
                    if (p.Y <= .4f) continue;
                    var color = Weathered(new Color("bda384"), .085f);
                    solid.Box(p - Vector3.Up * .062f, new(.418f, .183f, .359f), color);
                }
            }
        }

        private void MarketShelter()
        {
            // The striped awning shares the open lane between the mill, the well and the front gate.
            Vector3 Roof(float x, float z)
            {
                var sag = .15f * Mathf.Sin(Mathf.Pi * (x + 2.6f) / 3.7f);
                var fold = .026f * Mathf.Cos((x + 2.6f) * Mathf.Tau * 10 / 3.7f);
                return Surface(new(x, z)) + Vector3.Up * (2.61f - .12f * (z - 3.3f) - sag + fold);
            }
            foreach (var x in new[] { -2.54f, 1.02f })
            {
                foreach (var z in new[] { 3.36f, 5.29f })
                {
                    var basePoint = Surface(new(x, z));
                    solid.Beam(basePoint - Vector3.Up * .13f, Roof(x, z), .088f, Oak);
                    solid.Round(basePoint - Vector3.Up * .04f, .2f, .134f, .113f, Stone, 8);
                }
                solid.Beam(Roof(x, 3.3f), Roof(x, 5.42f), .082f, Walnut);
            }
            for (var i = 0; i < 40; i++)
            {
                var a = -2.6f + 3.7f * i / 40;
                var b = -2.6f + 3.7f * (i + 1) / 40;
                var shade = i / 4 % 2 == 0 ? Linen : new Color("a5523b");
                var left = Roof(a, 5.44f);
                var right = Roof(b, 5.44f);
                solid.Quad(Roof(a, 3.25f), left, right, Roof(b, 3.25f), shade);
                solid.Quad(Roof(b, 3.25f), right, left, Roof(a, 3.25f), shade.Darkened(.21f));
                var hem = Vector3.Down * (.1f + .036f * Mathf.Sin(Mathf.Pi * (i % 4) / 4));
                solid.Quad(left, left + hem, right + hem, right, shade);
            }
        }

        private void Chimneys()
        {
            using var image = Image.CreateEmpty(48, 48, false, Image.Format.Rgba8);
            for (var y = 0; y < 48; y++)
                for (var x = 0; x < 48; x++)
                {
                    var d = new Vector2(x - 23.5f, y - 23.5f).Length() / 23.5f;
                    image.SetPixel(x, y, new Color(1, 1, 1, Mathf.Pow(Mathf.Max(0, 1 - d * d), 2)));
                }
            var smoke = new QuadMesh
            {
                Size = Vector2.One,
                Material = new StandardMaterial3D
                {
                    AlbedoTexture = ImageTexture.CreateFromImage(image),
                    VertexColorUseAsAlbedo = true,
                    Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
                    ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                    BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
                    BillboardKeepScale = true
                }
            };
            var size = new Curve();
            size.AddPoint(new(0, .26f));
            size.AddPoint(new(1, 1f));
            var fade = new Gradient
            {
                Offsets = new[] { 0f, .17f, .66f, 1f },
                Colors = new[] { new Color(.61f, .56f, .5f, .12f), new Color(.8f, .76f, .7f, .43f),
                    new Color(.85f, .84f, .81f, .2f), new Color(.84f, .86f, .88f, 0) }
            };
            scene.chimneys = new CpuParticles3D
            {
                EmissionShape = CpuParticles3D.EmissionShapeEnum.Points,
                EmissionPoints = vents.ToArray(),
                Mesh = smoke,
                Amount = 29 * vents.Count,
                Lifetime = 4.4f,
                Preprocess = 4.4f,
                Direction = new(.4f, 1, .08f),
                Gravity = new(.13f, .025f, 0),
                Spread = 11,
                InitialVelocityMin = .65f,
                InitialVelocityMax = .84f,
                ColorRamp = fade,
                ScaleAmountMin = 1.1f,
                ScaleAmountMax = 1.82f,
                ScaleAmountCurve = size,
                UseFixedSeed = true,
                Seed = (uint)random.Next(),
                Randomness = .4f,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Emitting = true
            };
            scene.AddChild(scene.chimneys);
        }
    }

    // Bake local construction coordinates, face normals and colors into indexed triangles.
    private sealed class Batch
    {
        private readonly List<Vector3> points = new(), normals = new();
        private readonly List<Color> colors = new();
        private readonly List<int> triangles = new();
        public Transform3D Pose = Transform3D.Identity;

        private void Vertex(Vector3 p, Vector3 normal, Color color)
        {
            points.Add(Pose * p);
            normals.Add(Pose.Basis * normal);
            colors.Add(color);
        }

        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            var n = (b - a).Cross(c - a).Normalized();
            var i = points.Count;
            Vertex(a, n, color); Vertex(b, n, color); Vertex(c, n, color);
            // Godot's visible side uses clockwise winding.
            triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 1);
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, float lift = 0)
        {
            var n = (b - a).Cross(c - a).Normalized();
            var offset = n * lift;
            var i = points.Count;
            Vertex(a + offset, n, color); Vertex(b + offset, n, color);
            Vertex(c + offset, n, color); Vertex(d + offset, n, color);
            triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 1);
            triangles.Add(i); triangles.Add(i + 3); triangles.Add(i + 2);
        }

        public void Panel(Vector3 p, Vector3 u, Vector3 v, Color color) =>
            Quad(p - u - v, p + u - v, p + u + v, p - u + v, color);

        public void Block(Vector3 p, Vector3 x, Vector3 y, Vector3 z, Color color)
        {
            Panel(p + z, x, y, color); Panel(p - z, -x, y, color);
            Panel(p + x, -z, y, color); Panel(p - x, z, y, color);
            Panel(p + y, x, -z, color); Panel(p - y, x, z, color);
        }

        public void Box(Vector3 p, Vector3 size, Color color) =>
            Block(p, Vector3.Right * (size.X / 2), Vector3.Up * (size.Y / 2), Vector3.Back * (size.Z / 2), color);

        public void Beam(Vector3 a, Vector3 b, float width, Color color)
        {
            var dy = b - a;
            var axis = dy.Normalized();
            var side = axis.Cross(Mathf.Abs(axis.Y) > .96f ? Vector3.Back : Vector3.Up).Normalized() * (width / 2);
            Block((a + b) / 2, side, dy / 2, side.Cross(axis), color);
        }

        public void Round(Vector3 bottom, float height, float radius, float crown, Color color, int sides)
        {
            var top = bottom + Vector3.Up * height;
            for (var i = 0; i < sides; i++)
            {
                var a = Mathf.Tau * i / sides;
                var b = Mathf.Tau * (i + 1) / sides;
                var left = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a));
                var right = new Vector3(Mathf.Sin(b), 0, Mathf.Cos(b));
                Quad(bottom + left * radius, bottom + right * radius, top + right * crown, top + left * crown, color);
                Triangle(top, top + left * crown, top + right * crown, color);
                Triangle(bottom, bottom + right * radius, bottom + left * radius, color);
            }
        }

        private static ImageTexture Patina()
        {
            using var noise = new FastNoiseLite { Seed = 508, Frequency = .071f, FractalOctaves = 5, FractalGain = .61f };
            using var field = noise.GetSeamlessImage(256, 256);
            field.Convert(Image.Format.L8);
            var pixels = field.GetData();
            for (var i = 0; i < pixels.Length; i++) pixels[i] = (byte)(171 + pixels[i] * 84 / 255);
            using var stone = Image.CreateFromData(256, 256, false, Image.Format.L8, pixels);
            stone.GenerateMipmaps();
            return ImageTexture.CreateFromImage(stone);
        }

        public MeshInstance3D? Place(Node3D parent, string name, bool lit = false, bool textured = false)
        {
            if (points.Count == 0) return null;
            var instance = new MeshInstance3D { Name = name };
            using var data = new Godot.Collections.Array();
            data.Resize((int)Mesh.ArrayType.Max);
            data[(int)Mesh.ArrayType.Vertex] = points.ToArray();
            data[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            data[(int)Mesh.ArrayType.Color] = colors.ToArray();
            data[(int)Mesh.ArrayType.Index] = triangles.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
            instance.Mesh = mesh;
            if (lit) instance.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            instance.MaterialOverride = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                VertexColorIsSrgb = true,
                CullMode = BaseMaterial3D.CullModeEnum.Disabled,
                Roughness = lit ? .28f : .88f,
                AlbedoTexture = textured ? Patina() : null,
                Uv1Triplanar = textured,
                Uv1Scale = Vector3.One * .31f,
                EmissionEnabled = lit,
                Emission = new Color("ff9746")
            };
            parent.AddChild(instance);
            return instance;
        }
    }
}
