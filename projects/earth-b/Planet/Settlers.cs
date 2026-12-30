using Godot;
using static Godot.Mathf;

namespace EarthB.Planet;

// A local scene illustrates the population in a cell. It never changes the simulated world.
internal partial class Settlers : Node3D
{
    private const int Hips = 0, Chest = 1, Head = 2, Arms = 3, Legs = 9, Tool = 15;
    private const float Stride = 1.05f, Stance = .56f;
    private static readonly Vector2 Fire = new(5.3f, -4.6f);
    private readonly List<Resident> people = new();
    private Func<float, float, float> height = null!;
    private ShaderMaterial? cloth;
    private int stage;
    private float rain, dusk, pending;
    private bool shelter;

    private readonly record struct Route(Vector2 Home, Vector2 Work, float Start);

    // Each lane stays on its own side of the fire, with the barley field on the east.
    private static Route Lane(int i, int age) => i switch
    {
        0 => new(new(3.65f, -4.4f), new(1.65f, 2.14f), .56f),
        1 => new(new(4.68f, -2.78f), new(4.17f, 2.85f), .93f),
        2 => new(new(7.03f, -3.5f), new(6.44f, 2.23f), .48f),
        3 => age == 3 ? new(new(7.09f, -5.54f), new(9.48f, -3.7f), 1)
            : new(new(9.45f, -5.1f), new(9.48f, -.7f), .72f),
        _ => new(new(7.8f, -7.72f), new(8.05f, -.81f), .26f)
    };

    private sealed class Resident(int id, Route lane, float size, float pace, float offset)
    {
        public readonly Skeleton3D Rig = new() { Name = $"Resident {id + 1}" };
        public readonly int Id = id;
        public readonly Route Lane = lane;
        public readonly float Size = size, Pace = pace;
        public Vector2 Position = lane.Home.Lerp(lane.Work, lane.Start);
        public bool Outbound = true;
        public float Time = offset, Phase = (offset * .17f) % 1;
        public float Yaw = (lane.Work - lane.Home).AngleTo(Vector2.Down);
        public float Wait = lane.Start == 1 ? 7.3f : 0, Speed, Working;
    }

    internal void Build(Func<float, float, float> height, int stage, int seed)
    {
        foreach (var child in GetChildren()) child.QueueFree();
        people.Clear();
        this.height = height;
        this.stage = stage;
        pending = 0;
        cloth = null;
        SetProcess(stage > 0);
        if (stage <= 0) return;
        var random = new Random(seed ^ 0x3751);
        cloth = Landscape.Shader("settlercloth");
        cloth.SetShaderParameter("wet", rain);
        var skin = new Skin();
        for (var j = 0; j <= Tool; j++) skin.AddBind(j, Transform3D.Identity);
        for (var i = 0; i < Math.Min(stage + 1, 5); i++)
        {
            var route = Lane(i, stage);
            if (height(route.Home.X, route.Home.Y) < .35f || height(route.Work.X, route.Work.Y) < .35f) continue;
            var size = (i % 2 == 0 ? 1.015f : .948f) + random.NextSingle() * .042f;
            var person = new Resident(i, route, size, .82f + random.NextSingle() * .23f, random.NextSingle() * 11);
            var rig = person.Rig;
            AddChild(rig);
            for (var j = 0; j <= Tool; j++)
            {
                rig.AddBone($"Joint {j}");
                rig.SetBoneRest(j, Transform3D.Identity);
            }
            rig.AddChild(new MeshInstance3D
            {
                Mesh = new Figure(i, stage).Build(),
                MaterialOverride = cloth,
                Skeleton = new NodePath(".."),
                Skin = skin,
                ExtraCullMargin = 1.2f
            });
            people.Add(person);
            Animate(person, 0);
        }
    }

    internal void Weather(float rain, float dusk)
    {
        if (rain != this.rain) cloth?.SetShaderParameter("wet", rain);
        this.rain = Clamp(rain, 0, 1);
        this.dusk = Clamp(dusk, 0, 1);
        if (rain > .47f || dusk > .72f) shelter = true;
        else if (rain < .2f && dusk < .54f) shelter = false;
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || people.Count == 0) return;
        pending += (float)delta;
        var camera = GetViewport().GetCamera3D();
        if (camera != null && camera.Position.LengthSquared() > 36 * 36 && pending < 1f / 24) return;
        var dt = Min(.1f, pending);
        pending = 0;
        foreach (var person in people) Animate(person, dt);
    }

    private void Animate(Resident p, float dt)
    {
        p.Time += dt;
        if (shelter && p.Outbound)
        {
            p.Outbound = false;
            p.Wait = 0;
        }
        var lane = p.Lane;
        var offset = (p.Outbound ? lane.Work : lane.Home) - p.Position;
        var distance = offset.Length();
        var arrived = distance < .045f;
        if (arrived && p.Wait <= 0)
            p.Wait = 3.3f + p.Id * .37f + (p.Outbound ? 1.7f : 0) + Sin(p.Time);
        if (arrived && !shelter)
        {
            p.Wait -= dt;
            if (p.Wait <= 0) p.Outbound = !p.Outbound;
        }

        var facing = offset;
        if (arrived)
        {
            if (p.Outbound) facing = p.Id == 3 ? new(1, .27f) : new(p.Id % 2 == 0 ? .61f : -.63f, 1);
            else facing = stage < 4 ? Fire - p.Position : new Vector2(7.72f, -9.6f) - p.Position;
        }
        var desired = Atan2(facing.X, facing.Y);
        p.Yaw = RotateToward(p.Yaw, desired, dt * 2.85f);
        var target = arrived ? 0 : Min(distance * 3.5f, p.Pace * (1 + rain * .27f));
        target *= SmoothStep(.52f, .98f, Cos(desired - p.Yaw));
        p.Speed = MoveToward(p.Speed, target, dt * 2.8f);
        var advance = arrived ? 0 : Min(distance, p.Speed * dt);
        if (advance > 0) p.Position += offset * (advance / distance);
        p.Phase = (p.Phase + advance / (Stride * p.Size)) % 1;
        var labor = arrived && p.Outbound && !shelter;
        p.Working = MoveToward(p.Working, labor ? 1 : 0, dt * 2.05f);
        var yaw = new Basis(Vector3.Up, p.Yaw).Scaled(Vector3.One * p.Size);
        var root = new Vector3(p.Position.X, height(p.Position.X, p.Position.Y), p.Position.Y);
        p.Rig.Transform = new Transform3D(yaw, root);

        var walking = SmoothStep(0, .66f, p.Speed);
        var wave = Cos(Tau * (p.Phase - .035f)) * walking;
        var rhythm = .5f - .5f * Cos(p.Time * (2.33f + .12f * p.Id));
        var gather = p.Id is 1 or 3 ? p.Working * (.39f + .61f * rhythm) : 0;
        var lean = .055f + .068f * walking + .16f * rain + .78f * gather;
        var breathing = .004f * Sin(p.Time * 2.64f);
        var rise = -.018f - .035f * wave * wave - .156f * gather;
        var shift = new Vector3(.026f * Sin(Tau * p.Phase) * walking, rise, -.09f * gather);
        var hips = Pivot(new(0, .9f, 0), new Vector3(0, .9f, 0) + shift, new Basis(Vector3.Up, .083f * wave));
        var spine = new Vector3(0, .991f, 0);
        var chest = Pivot(spine, hips * spine + Vector3.Up * breathing,
            Basis.FromEuler(new(lean, -.106f * wave, -.034f * wave + .015f * Sin(p.Time))));
        var atlas = new Vector3(0, 1.479f, .022f);
        var looking = .31f * Sin(.9f * p.Time) + .13f * Sin(1.78f * p.Time) - .13f * wave;
        var pitch = .065f + .28f * rain + .11f * dusk + .78f * gather + .053f * Sin(1.63f * p.Time);
        var head = Pivot(atlas, chest * atlas, Basis.FromEuler(new(pitch, looking, .045f * Sin(p.Time * 1.21f))));
        p.Rig.SetBonePose(Hips, hips);
        p.Rig.SetBonePose(Chest, chest);
        p.Rig.SetBonePose(Head, head);
        for (var side = 0; side < 2; side++)
        {
            Leg(p, side, hips, walking);
            Arm(p, side, chest, wave, gather, rhythm);
        }
    }

    private static Transform3D Pivot(Vector3 joint, Vector3 target, Basis rotation) =>
        new(rotation, target - rotation * joint);

    private static Transform3D Segment(Vector3 a, Vector3 b, Vector3 start, Vector3 end)
    {
        var turn = new Basis(new Quaternion((b - a).Normalized(), (end - start).Normalized()));
        return Pivot(a, start, turn * new Basis(Vector3.Right, Vector3.Up * (start.DistanceTo(end) / a.DistanceTo(b)), Vector3.Back));
    }

    private void Leg(Resident p, int i, Transform3D hips, float walking)
    {
        var side = 2 * i - 1;
        var phase = (p.Phase + i * .5f) % 1;
        var swing = Clamp((phase - Stance) / (1 - Stance), 0, 1);
        // While planted, the ankle travels exactly the opposite distance to the pelvis.
        var travel = Stride * (.5f * Stance - phase + SmoothStep(0, 1, swing));
        var lift = Sin(Pi * swing) * walking;
        var x = .094f * side;
        var hip = new Vector3(x, .9f, 0);
        var knee = new Vector3(x, .484f, 0);
        var ankle = new Vector3(x, .088f, 0);
        var foot = new Vector3(x + side * .018f, 0, Lerp(side * .052f, travel, walking));
        var world = p.Rig.Transform * foot;
        var floor = height(world.X, world.Z);
        foot.Y = (floor - p.Rig.Position.Y) / p.Size + .088f + .11f * lift;
        var start = hips * hip;
        var span = foot - start;
        var length = span.Length();
        var reach = Max(1, (length + .003f) / .812f);
        var a = .416f * reach;
        var b = .396f * reach;
        var along = (a * a - b * b + length * length) / (2 * length);
        var bend = Sqrt(Max(0, a * a - along * along));
        var joint = start + span.Normalized() * along + span.Cross(Vector3.Right).Normalized() * bend;
        var bone = Legs + 3 * i;
        p.Rig.SetBonePose(bone, Segment(hip, knee, start, joint));
        p.Rig.SetBonePose(bone + 1, Segment(knee, ankle, joint, foot));
        var toe = p.Rig.Transform * (new Vector3(x, 0, foot.Z + .16f));
        var slope = -Atan2(height(toe.X, toe.Z) - floor, .16f * p.Size);
        var roll = .31f * lift * Cos(Pi * swing) + slope * (1 - lift);
        p.Rig.SetBonePose(bone + 2, Pivot(ankle, foot, Basis.FromEuler(new(roll, side * .08f, 0))));
    }

    private void Arm(Resident p, int i, Transform3D chest, float wave, float gather, float rhythm)
    {
        var side = i * 2 - 1;
        var shoulder = new Vector3(side * .211f, 1.396f, 0);
        var elbow = new Vector3(side * .221f, 1.087f, .012f);
        var wrist = new Vector3(side * .224f, .835f, .024f);
        var grips = i == 1 && (p.Id == 0 || p.Id == 3);
        var swing = .42f * wave * side;
        var gesture = (p.Id == 2 ? .9f : .26f) * p.Working * rhythm;
        var upper = grips ? .22f + .09f * swing + .67f * gather : swing + .12f + gesture + .36f * gather;
        var fore = grips ? 1.39f - .52f * gather : upper + .31f + .37f * gesture + .11f * Sin(p.Time * 2.3f);
        var a = Pivot(shoulder, chest * shoulder, Basis.FromEuler(new(-upper, 0, side * .088f)));
        var b = Pivot(elbow, a * elbow, Basis.FromEuler(new(-fore, -.12f * side, 0)));
        var hand = Pivot(wrist, b * wrist, Basis.FromEuler(new(-fore * .87f, -.16f * side, 0)));
        var bone = Arms + 3 * i;
        p.Rig.SetBonePose(bone, a);
        p.Rig.SetBonePose(bone + 1, b);
        p.Rig.SetBonePose(bone + 2, hand);
        if (!grips) return;
        var grasp = hand * (wrist + new Vector3(0, -.066f, .018f));
        var inclination = -.08f - .08f * wave - .49f * gather;
        var cant = p.Id == 0 ? -.16f : 0;
        p.Rig.SetBonePose(Tool, new Transform3D(Basis.FromEuler(new(inclination, 0, cant)), grasp));
    }

    // Garment and anatomy sections in millimetres, arranged from sole to crown.
    private readonly record struct Ring(float Y, float Width, float Depth, float Z = 0, float X = 0, float Blend = 0);
    private sealed class Figure(int id, int age)
    {
        private static readonly Color Hide = new("684733"), Leather = new("483126"), Flax = new("d9bc8c"),
            Bone = new("e3d3ad"), Reed = new("b88c4e"), Bark = new("775337"), Ink = new("291e18");
        private static readonly Color[] Skins = [new("ab6846"), new("c78255"), new("925638"), new("b97851"), new("d19569")];
        private static readonly Color[] Coats = [new("9e513a"), new("43716b"), new("75614b"), new("b28550"), new("506072")];
        private static readonly Color[] Hides = [new("875733"), new("b98754"), new("826449"), new("a16342"), new("71523f")];
        private readonly Color skin = Skins[id], hair = new(id switch { 1 => "38241c", 3 => "4b2f21", 4 => "74634e", _ => "29211b" });
        private readonly Color tunic = age <= 2 ? Hides[id] : Coats[id];
        private readonly int hem = id is 1 or 3 ? 672 : 775;
        private readonly List<Vector3> positions = new(), normals = new();
        private readonly List<Vector2> coordinates = new();
        private readonly List<Color> colors = new();
        private readonly List<int> triangles = new(), bones = new();
        private readonly List<float> weights = new();

        public ArrayMesh Build()
        {
            Dress();
            Face();
            for (var i = 0; i < 2; i++) Limbs(i);
            if (id is 1 or 2) Basket();
            if (id is 0 or 3) Staff();
            using var data = new Godot.Collections.Array();
            data.Resize((int)Mesh.ArrayType.Max);
            data[(int)Mesh.ArrayType.Vertex] = positions.ToArray();
            data[(int)Mesh.ArrayType.Normal] = normals.ToArray();
            data[(int)Mesh.ArrayType.Color] = colors.ToArray();
            data[(int)Mesh.ArrayType.TexUV] = coordinates.ToArray();
            data[(int)Mesh.ArrayType.Index] = triangles.ToArray();
            data[(int)Mesh.ArrayType.Bones] = bones.ToArray();
            data[(int)Mesh.ArrayType.Weights] = weights.ToArray();
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
            return mesh;
        }

        private void Dress()
        {
            var accent = age >= 3 ? Flax : tunic.Lightened(.17f);
            // A gathered tunic, split across the thighs below the belt.
            Form(Hips, tunic, [
                new(hem, 202, 172), new(hem + 16, 203, 169), new(861, 177, 138, -8),
                new(931, 165, 119, -7), new(1003, 143, 104, 0, 0, .72f),
                new(1078, 154, 106, 0, 0, 1), new(1180, 161, 117, 3, 0, 1),
                new(1290, 185, 136, 7, 0, 1), new(1385, 212, 112, 0, 0, 1),
                new(1416, 193, 96, -4, 0, 1), new(1451, 82, 75, 0, 0, 1)
            ], Chest, folds: 8, sides: 28, skirt: true);
            Form(Hips, accent, [new(hem + 17, 207, 173), new(hem + 28, 205, 172)], folds: 8, sides: 28, skirt: true);
            Form(Hips, Hide, [new(968, 159, 120), new(977, 157, 119), new(1024, 151, 114), new(1030, 152, 115)]);
            Form(Hips, Leather, [new(985, 160, 121), new(1002, 158, 119)]);
            Form(Hips, Reed, [new(978, 28, 8, 121), new(1012, 28, 8, 121)], sides: 8);
            Form(Hips, Leather, [new(985, 21, 5, 128), new(1005, 21, 5, 128)], sides: 8);

            // The shoulder wrap falls farther down the back, leaving room for the elbows.
            var mantle = age < 3 ? new Color(id == 1 ? "80543a" : "644734") : id == 1 ? new Color("c99c62") : tunic.Darkened(.2f);
            Form(Chest, mantle, [new(1320, 220, 148), new(1349, 238, 148), new(1400, 237, 126),
                new(1436, 168, 110), new(1464, 89, 79)], folds: age < 3 ? 9 : 5, drop: 42, sides: 28);
            Form(Chest, accent, [new(1429, 130, 105, 10), new(1458, 100, 95, 7), new(1471, 77, 68, 6)],
                folds: 4, drop: 6);
            Form(Chest, skin, [new(1410, 69, 72), new(1468, 57, 56, 9, 0, .34f), new(1540, 54, 59, 8, 0, 1)], Head);
            if (age < 3)
            {
                Cord(Chest, Leather, 5, new(-99, 1457, 51), new(-68, 1414, 122), new(18, 1367, 148),
                    new(85, 1424, 108), new(111, 1455, 54));
                Form(Chest, Bone, [new(1318, 2, 4, 157, 29), new(1351, 12, 8, 153, 20),
                    new(1373, 11, 7, 152, 19)], sides: 8);
            }
            if (id is 1 or 2)
            {
                foreach (var sign in new[] { -1, 1 })
                {
                    Cord(Chest, Hide, 13, new(sign * 133, 1443, -113), new(sign * 137, 1444, 78),
                        new(sign * 138, 1370, 123), new(sign * 134, 1298, 120), new(sign * 172, 1165, 0));
                }
            }
            else
            {
                Cord(Chest, Leather, 15, new(-158, 1424, -82), new(-135, 1448, 91),
                    new(-87, 1388, 151), new(-29, 1292, 146), new(47, 1175, 119), new(145, 1015, 64));
                Form(Hips, Hide, [new(803, 41, 43, 38, 182), new(834, 59, 78, 38, 182),
                    new(944, 56, 81, 38, 182), new(982, 28, 60, 38, 172)], folds: 2);
                Form(Hips, Leather, [new(909, 61, 86, 39, 182), new(959, 57, 84, 39, 182)]);
                Cord(Hips, Reed, 6, new(186, 960, 122), new(188, 887, 123));
            }
        }

        private void Face()
        {
            Form(Head, skin, [new(1478, 19, 32, 51), new(1489, 44, 54, 38), new(1518, 62, 72, 23),
                new(1543, 73, 83, 14), new(1576, 81, 94, 7), new(1598, 80, 96, 5),
                new(1636, 78, 95, 0), new(1669, 68, 82), new(1698, 48, 53), new(1709, 1, 1)], sides: 24);
            Form(Head, skin.Darkened(.05f), [new(1541, 9, 8, 100), new(1549, 17, 12, 105),
                new(1559, 12, 13, 107), new(1589, 7, 6, 98)], sides: 10);
            var lips = skin.Darkened(.32f);
            Cord(Head, lips, 3, new(-20, 1521, 92), new(0, 1519, 97), new(20, 1521, 92));
            foreach (var sign in new[] { -1, 1 })
            {
                Form(Head, skin, [new(1540, 5, 6, -3, sign * 77), new(1567, 12, 17, -2, sign * 79),
                    new(1589, 7, 10, 0, sign * 79)], sides: 10);
                var eye = sign * 32;
                Form(Head, Ink, [new(1574, 6, 3, 94, eye), new(1579, 13, 5, 93, eye),
                    new(1584, 6, 2, 94, eye)], sides: 10);
                Cord(Head, hair, 4, new(sign * 16, 1595, 99), new(sign * 35, 1599, 92), new(sign * 49, 1595, 80));
            }
            Form(Head, hair, [new(1628, 86, 103, -3), new(1644, 90, 107, -3),
                new(1682, 78, 96, -6), new(1710, 54, 65, -7), new(1722, 2, 2, -8)],
                folds: 4, drop: 52, sides: 28, hairline: true);
            foreach (var side in new[] { -1, 1 })
                Cord(Head, hair, 8, new(side * 63, 1638, 64), new(side * 76, 1607, 43),
                    new(side * 76, 1572, 33));
            if (id is 1 or 3)
            {
                Form(Head, hair, [new(1462, 18, 12, -94), new(1505, 31, 28, -89), new(1590, 57, 44, -74),
                    new(1660, 44, 52, -78), new(1699, 29, 36, -84)], folds: 5);
                Form(Head, Reed, [new(1490, 31, 26, -92), new(1505, 34, 30, -91)]);
                Form(Head, hair, [new(1658, 12, 29, -70), new(1695, 57, 56, -73),
                    new(1741, 42, 37, -72), new(1754, 4, 5, -72)], folds: 4);
            }
            if (id is 0 or 4)
            {
                Form(Head, hair, [new(1458, 19, 14, 61), new(1470, 45, 31, 61),
                    new(1499, 63, 54, 43), new(1513, 67, 67, 28)], folds: 3, drop: 5);
                Cord(Head, hair, 5, new(-26, 1524, 92), new(0, 1532, 100), new(26, 1524, 92));
            }
            if (age >= 3 && id is 2 or 3)
            {
                Form(Head, Reed, [new(1626, 194, 198), new(1634, 196, 201), new(1670, 112, 124),
                    new(1704, 104, 112), new(1751, 77, 80), new(1758, 1, 1)], folds: 2, sides: 28);
                Form(Head, Hide, [new(1673, 115, 125), new(1696, 111, 120)], sides: 24);
            }
        }

        private void Limbs(int i)
        {
            var side = i * 2 - 1;
            var x = side * 94;
            var leg = Legs + i * 3;
            var weave = age < 3 ? new Color("664431") : new Color("554b40");
            // End the leggings inside the tunic. A full thigh under the moving hem can pierce it in a stride.
            Form(leg + 1, weave, [new(157, 52, 55, 0, x), new(295, 63, 78, -13, x),
                new(418, 58, 61, 0, x, .1f), new(484, 64, 68, 4, x, .5f), new(560, 71, 83, 0, x, .95f),
                new(hem - 53, 77, 88, 0, x, 1), new(hem - 14, 74, 81, 0, x, 1),
                new(hem + 21, 46, 52, 0, x, 1), new(hem + 42, 5, 6, 0, x, 1)], leg, folds: 3);
            Form(leg + 1, Hide, [new(83, 51, 60, 0, x), new(113, 59, 67, 0, x),
                new(216, 62, 71, -8, x), new(242, 67, 75, -8, x)], folds: 2);
            for (var band = 0; band < 3; band++)
            {
                var y = 146 + 33 * band;
                Form(leg + 1, band == 1 ? Bark : Leather, [new(y, 66, 75, -6, x), new(y + 11, 66, 75, -6, x)]);
            }
            Form(leg + 2, Leather, [new(1, 51, 116, 55, x), new(14, 60, 124, 54, x),
                new(31, 58, 122, 52, x), new(55, 57, 110, 44, x), new(90, 52, 72, 9, x), new(113, 47, 55, 0, x)]);
            var upper = Arms + i * 3;
            var sleeve = age < 3 ? tunic.Darkened(.07f) : new Color("ceb58b");
            Form(upper + 1, sleeve, [new(1022, 55, 58, 16, side * 221), new(1063, 60, 64, 12, side * 221, .28f),
                new(1092, 57, 63, 12, side * 221, .54f), new(1161, 64, 67, 8, side * 220, 1),
                new(1290, 76, 78, 0, side * 215, 1), new(1379, 77, 87, 0, side * 203, 1),
                new(1420, 57, 62, 0, side * 192, 1), new(1431, 13, 11, 0, side * 182, 1)], upper, folds: 4);
            Form(upper + 1, tunic.Lightened(.16f), [new(1017, 58, 61, 16, side * 221),
                new(1044, 62, 63, 14, side * 221)], folds: 2);
            var palm = side * 224;
            Form(upper + 1, skin, [new(814, 27, 31, 25, palm, .8f), new(854, 30, 35, 23, palm, .25f),
                new(948, 42, 48, 20, palm), new(1038, 43, 47, 15, palm)], upper + 2);
            Form(upper + 1, Leather, [new(848, 33, 38, 24, palm), new(877, 36, 40, 22, palm)]);
            Form(upper + 2, skin, [new(729, 15, 25, 37, palm), new(757, 27, 42, 34, palm),
                new(795, 28, 42, 28, palm), new(837, 25, 30, 24, palm)], sides: 12);
            var closed = i == 1 && id is 0 or 3;
            for (var finger = 0; finger < 4; finger++)
            {
                var z = 8 + 17 * finger;
                var y = 685 + Abs(2 - finger) * 7;
                Cord(upper + 2, skin, 8.7f, new(palm + side * 8, 756, z),
                    new(palm + side * 6, closed ? 734 : 718, z + 3),
                    new(palm - side * (closed ? 25 : 9), closed ? 756 : y, z + 6));
            }
            Cord(upper + 2, skin, 12, new(palm - side * 12, 806, 49), new(palm - side * 29, 776, 58),
                new(palm - side * 23, 754, 55));
        }

        private void Basket()
        {
            Form(Chest, Reed, [new(1016, 112, 76, -173), new(1107, 137, 96, -188), new(1328, 159, 113, -201),
                new(1382, 164, 118, -206), new(1383, 150, 104, -206), new(1350, 145, 103, -205)], folds: 2, sides: 24);
            for (var row = 0; row < 8; row++)
            {
                var y = 1067 + 44 * row;
                var w = 135 + row * 5;
                var z = -181 - row * 3.63f;
                Form(Chest, row % 3 == 1 ? Flax : Bark,
                    [new(y, w, w * .72f, z), new(y + 9, w, w * .72f, z)], sides: 24);
            }
            Form(Chest, Hide, [new(1338, 143, 105, -206), new(1346, 1, 1, -206)]);
            for (var i = -3; i <= 3; i++)
            {
                var top = new Vector3(i * 42, 1500 + 63 * Cos(i * 2), -231 - 14 * i);
                Cord(Chest, age >= 3 ? Flax : Bark, 8, new(i * 26, 1311, -204), top);
                Cord(Chest, age >= 3 ? Reed : new Color("566234"), 16, top, top + new Vector3(i * 5, 70, -15));
            }
        }

        private void Staff()
        {
            Form(Tool, Bark, [new(-924, 14, 15), new(-705, 18, 17, 0, 4), new(45, 16, 15),
                new(342, 17, 16), new(id == 0 ? 827 : 378, 13, 13)], sides: 10);
            for (var j = 0; j < 6; j++)
                Form(Tool, j % 2 == 0 ? Flax : Hide, [new(-62 + j * 18, 18, 18), new(-46 + j * 18, 18, 18)], sides: 10);
            if (id == 0)
            {
                Form(Tool, Leather, [new(767, 23, 21), new(837, 22, 21)], sides: 10);
                Form(Tool, age < 3 ? new Color("787a72") : Bark,
                    [new(818, 20, 11), new(854, 36, 16), new(961, 2, 2, 6)], sides: 6);
            }
            else
            {
                Form(Tool, new Color("615e50"), [new(-943, 86, 24, 114), new(-913, 75, 62, 74),
                    new(-877, 45, 38, 20), new(-853, 29, 24)], sides: 8);
            }
        }

        private void Form(int joint, Color color, Ring[] rings, int next = -1, float folds = 0,
            float drop = 0, int sides = 16, bool skirt = false, bool hairline = false)
        {
            var grid = new Vector3[rings.Length * sides];
            for (var row = 0; row < rings.Length; row++)
            {
                var ring = rings[row];
                var fall = drop * Pow(1 - row / (float)(rings.Length - 1), 2);
                for (var i = 0; i < sides; i++)
                {
                    var angle = Tau * i / sides;
                    var front = Cos(angle);
                    var drape = folds * (.6f * Sin(7 * angle + ring.Y * .002f) + .4f * Sin(11 * angle));
                    var width = Max(.1f, ring.Width + drape);
                    var depth = Max(.1f, ring.Depth + drape);
                    var part = hairline && row < 2 ? (8 * Sin(3 * angle + id) + 5 * Sin(7 * angle + .9f)) / (row + 1) : 0;
                    grid[row * sides + i] = new(ring.X + Sin(angle) * width, ring.Y + (front - 1) * fall + part,
                        ring.Z + front * depth);
                }
            }
            var first = positions.Count;
            for (var row = 0; row < rings.Length; row++)
            {
                var ring = rings[row];
                for (var i = 0; i < sides; i++)
                {
                    var k = row * sides + i;
                    var p = grid[k];
                    var neighbor = next < 0 ? joint : next;
                    var blend = ring.Blend;
                    if (skirt && ring.Y < 900)
                    {
                        neighbor = Legs + (p.X < 0 ? 0 : 3);
                        blend = .78f * (1 - SmoothStep(683, 890, ring.Y));
                    }
                    var shade = .032f * (1 + Sin(i * 4.714f + row)) + .045f * (1 - Cos(Tau * i / sides));
                    var pigment = color.Darkened(shade);
                    pigment.A = folds > 0 ? 1 : 0;
                    Vertex(grid, first, k, sides, joint, neighbor, blend, pigment);
                }
            }
        }

        private void Cord(int joint, Color color, float radius, params Vector3[] path)
        {
            color.A = 0;
            const int sides = 7;
            var first = positions.Count;
            var grid = new Vector3[path.Length * sides];
            var a = Vector3.Right;
            for (var i = 0; i < path.Length; i++)
            {
                var axis = (path[Math.Min(i + 1, path.Length - 1)] - path[Math.Max(0, i - 1)]).Normalized();
                if (Abs(a.Dot(axis)) > .97f) a = Abs(axis.Y) < .9f ? Vector3.Up : Vector3.Back;
                var b = axis.Cross(a).Normalized();
                a = b.Cross(axis).Normalized();
                for (var j = 0; j < sides; j++)
                {
                    var angle = j * Tau / sides;
                    grid[i * sides + j] = path[i] + radius * (a * Cos(angle) + b * Sin(angle));
                }
            }
            for (var k = 0; k < grid.Length; k++) Vertex(grid, first, k, sides, joint, joint, 0, color);
        }

        // All accessories, fabric and exposed skin use one skinned surface per adult.
        private void Vertex(Vector3[] grid, int first, int k, int sides, int joint, int other, float blend, Color color)
        {
            var right = k % sides == sides - 1 ? k + 1 - sides : k + 1;
            var left = k % sides == 0 ? k - 1 + sides : k - 1;
            var around = grid[right] - grid[left];
            var along = grid[k + sides >= grid.Length ? k : k + sides] - grid[k < sides ? k : k - sides];
            positions.Add(.001f * grid[k]);
            coordinates.Add(.001f * new Vector2(grid[k].X + .63f * grid[k].Z, grid[k].Y));
            normals.Add(around.Cross(along).Normalized());
            colors.Add(color);
            bones.Add(joint); bones.Add(other); bones.Add(0); bones.Add(0);
            weights.Add(1 - blend); weights.Add(blend); weights.Add(0); weights.Add(0);
            if (k < sides) return;
            var a = first + k;
            var b = first + right;
            triangles.Add(a - sides); triangles.Add(a); triangles.Add(b - sides);
            triangles.Add(b - sides); triangles.Add(a); triangles.Add(b);
        }
    }
}
