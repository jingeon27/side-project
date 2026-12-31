using Godot;
using static Godot.Mathf;

namespace EarthB.Planet;

// A local scene illustrates the population in a cell. It never changes the simulated world.
internal partial class Settlers : Node3D
{
    private const int Hips = 0, Chest = 1, Head = 2, Arms = 3, Legs = 9, Tool = 15, Cargo = 16, Eyes = 17, Collar = 18;
    private const float Stride = 1.05f, Stance = .56f;
    private static readonly Vector2 Fire = new(5.3f, -4.6f);
    private readonly List<Resident> people = new();
    private Func<float, float, float> height = null!;
    private ShaderMaterial? cloth;
    private FootContacts shadows = null!;
    private int stage;
    private float rain, dusk, pending, dampness, chill;
    private bool shelter, homeward;
    private HabitatConditions conditions;
    private Random dice = null!;

    internal int Count => people.Count;
    internal Vector3 PositionAt(int index) => people[index].Rig.Position;

    // Pick the closest visible body along the screen ray, including crouching workers.
    internal int Pick(Camera3D camera, Vector2 screen)
    {
        var result = -1;
        var nearest = float.PositiveInfinity;
        for (var i = 0; i < people.Count; ++i)
        {
            var resident = people[i];
            var feet = resident.Rig.Position;
            var distance = feet.DistanceSquaredTo(camera.Position);
            if (distance > nearest || camera.IsPositionBehind(feet)) continue;
            var size = resident.Size * (1.65f - .34f * resident.Working - .37f * resident.Crouch);
            var a = camera.UnprojectPosition(feet);
            var b = camera.UnprojectPosition(feet + Vector3.Up * size);
            var radius = Clamp(.18f * a.DistanceTo(b), 7, 52);
            var closest = Geometry2D.GetClosestPointToSegment(screen, a, b);
            if (screen.DistanceTo(closest) > radius) continue;
            result = i;
            nearest = distance;
        }
        return result;
    }

    internal string Activity(int index, bool en)
    {
        var person = people[index];
        string T(string ko, string english) => en ? english : ko;
        return person.Task switch
        {
            Errand.Shelter => person.Crouch > .2f ? T("대피 중", "Sheltering") : T("비바람을 피해 이동 중", "Seeking shelter"),
            Errand.ReturnFromCover => T("일터로 복귀 중", "Leaving shelter"),
            Errand.Forage when person.Working < .25f => T("일터로 이동 중", "Heading to work"),
            Errand.Forage when stage == 3 && person.Id == 3 => T("밭을 돌보는 중", "Tending crops"),
            Errand.Forage => T("먹을거리 채집 중", "Gathering food"),
            _ when person.WarmHands > .3f => T("불을 쬐는 중", "Warming up"),
            _ when person.Load > .25f => T("식량 운반 중", "Carrying food"),
            _ when person.Speed > .08f => T("거처로 이동 중", "Returning home"),
            _ => T("휴식 중", "Resting")
        };
    }

    internal Vector2 DogRest => stage >= 4 ? new Vector2(5.1f, -4.61f) : new Vector2(2.86f, -4.23f);
    internal Vector2? Carrier(Vector2 dog)
    {
        Vector2? best = null;
        var nearest = 56f;
        foreach (var person in people)
        {
            if (person.Load < .5f || person.Position.Y < -1f) continue;
            var distance = dog.DistanceSquaredTo(person.Position);
            if (distance >= nearest) continue;
            nearest = distance;
            best = person.Position + new Vector2(-.93f, .76f);
        }
        return best;
    }

    // Same local axes as Hamlet's rotated plan. Nobody cuts across the fences or well.
    private static Vector2 Yard(float x, float z) =>
        new Vector2(Landscape.TownX, Landscape.TownZ) + new Vector2(x, z).Rotated(.36f);
    private static Vector2 Gate(int id) => Yard(-1.65f + id * .62f, 11.24f);

    private static Vector2 Cover(int id, int stage) => stage switch
    {
        1 => id == 0 ? new(2.36f, -6.57f) : new(3.06f, -6.17f),
        4 => Yard(-1.98f + id * .62f, 4.16f + .14f * id),
        _ => id <= 1 ? new(2.36f + .7f * id, -6.57f + .4f * id)
            : new(5.31f + .66f * (id - 2), -9.68f)
    };

    private enum Errand { Forage, Deliver, Shelter, ReturnFromCover }

    private readonly record struct Route(Vector2 Home, Vector2 Work, float Start);

    // Each lane stays on its own side of the fire, with the barley field on the east.
    private static Route Lane(int i, int age) => age == 4 ?
        new(Yard(-1.7f + i * .62f, 6.7f), new Vector2(1.3f + i * 2.03f, i % 2 == 0 ? 1.71f : 2.85f), .35f + i * .11f) : i switch
    {
        0 => new(new(3.65f, -4.4f), new(1.65f, 2.14f), .56f),
        1 => new(new(4.28f, -3.45f), new(4.17f, 2.85f), .93f),
        2 => new(new(7.03f, -3.5f), new(6.44f, 2.23f), .48f),
        3 => age == 3 ? new(new(7.09f, -5.54f), new(9.79f, -4.75f), 1)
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
        public Vector2 Work = lane.Work;
        public Vector2? Via;
        public Errand Task;
        public float Load, WarmHands, Crouch;
        public readonly Vector3[] Contacts = new Vector3[2], LiftOff = new Vector3[2];
        public bool Planted;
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
        dice = new Random(seed ^ 0x3751);
        cloth = Landscape.Shader("settlercloth");
        cloth.SetShaderParameter("wet", rain);
        shadows = new FootContacts(this, Math.Min(stage + 1, 5) * 2);
        var skin = new Skin();
        for (var j = 0; j <= Collar; j++) skin.AddBind(j, Transform3D.Identity);
        for (var i = 0; i < Math.Min(stage + 1, 5); i++)
        {
            var route = Lane(i, stage);
            if (height(route.Home.X, route.Home.Y) < .35f || height(route.Work.X, route.Work.Y) < .35f) continue;
            var size = (i % 2 == 0 ? 1.015f : .948f) + dice.NextSingle() * .042f;
            var person = new Resident(i, route, size, .82f + dice.NextSingle() * .23f, dice.NextSingle() * 11);
            if (stage == 4) person.Position = Gate(i).Lerp(route.Work, route.Start);
            var rig = person.Rig;
            AddChild(rig);
            for (var j = 0; j <= Collar; j++)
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

    internal void Weather(HabitatConditions weather)
    {
        conditions = weather;
        rain = weather.Rain;
        dusk = weather.Dusk;
        if (weather.Severe || rain > .46f || weather.Sky.Temperature < -14) shelter = true;
        else if (rain < .23f && weather.Sky.Precipitation < .28f) shelter = false;
        if (shelter || dusk > .78f || weather.Heat > .92f) homeward = true;
        else if (dusk < .55f && weather.Heat < .76f) homeward = false;
    }

    private void Begin(Resident p, Errand next)
    {
        p.Task = next;
        p.Wait = 0;
        p.Via = null;
        if (next is Errand.Shelter or Errand.ReturnFromCover)
        {
            if (stage < 4) p.Via = p.Id < 2 ? new Vector2(3.53f + p.Id * .24f, -5.2f)
                : new Vector2(7.2f + .34f * (p.Id - 2), -7.13f);
            return;
        }
        if (stage == 4) p.Via = Gate(p.Id);
        if (next != Errand.Forage || p.Id == 3 && stage == 3) return;
        // New patches along the damp margin after a dry spell. Keep the farmer inside the gate.
        var margin = (conditions.Soil - .7f) * .97f;
        var patch = p.Lane.Work + new Vector2((dice.NextSingle() - .5f) * 1.44f + margin,
            (dice.NextSingle() - .5f) * 2.34f + .63f * conditions.Soil);
        p.Work = height(patch.X, patch.Y) > .4f ? patch : p.Lane.Work;
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree() || people.Count == 0) return;
        pending += (float)delta;
        var camera = GetViewport().GetCamera3D();
        if (camera != null && camera.Position.LengthSquared() > 36 * 36 && pending < 1f / 24) return;
        var dt = Min(.1f, pending);
        pending = 0;
        var moisture = Max(rain, conditions.Sky.Precipitation * .41f);
        var damp = MoveToward(dampness, moisture, dt * (dampness < moisture ? .46f : .043f));
        if (damp != dampness) cloth?.SetShaderParameter("wet", damp);
        dampness = damp;
        var cold = Max(conditions.Pack, 1 - SmoothStep(-6, 10, conditions.Sky.Temperature));
        chill = MoveToward(chill, cold, dt * .71f);
        foreach (var person in people) Animate(person, dt);
    }

    private void Animate(Resident p, float dt)
    {
        p.Time += dt;
        if (homeward && p.Task == Errand.Forage) Begin(p, Errand.Deliver);
        var lane = p.Lane;
        var destination = p.Task switch
        {
            Errand.Forage => p.Work,
            Errand.Shelter => Cover(p.Id, stage),
            _ => lane.Home
        };
        if (p.Via is { } waypoint && waypoint.DistanceSquaredTo(p.Position) < .028f) p.Via = null;
        var offset = (p.Via ?? destination) - p.Position;
        var distance = offset.Length();
        var arrived = distance < .045f && p.Via == null;
        var harvesting = p.Task == Errand.Forage;
        var inside = p.Task == Errand.Shelter;
        var atFire = arrived && !harvesting && !inside && stage < 4;
        if (arrived)
        {
            if (p.Wait <= 0) p.Wait = (harvesting ? 4.16f : 2.72f) + dice.NextSingle() * 3.35f;
            p.Wait -= dt;
            var load = harvesting && p.Id is 1 or 2 ? 1 : 0;
            p.Load = MoveToward(p.Load, load, dt * (harvesting ? .27f : .75f));
            if (inside && !shelter) Begin(p, Errand.ReturnFromCover);
            else if (!inside && !harvesting && shelter && p.Load < .1f) Begin(p, Errand.Shelter);
            else if (p.Wait <= 0 && !inside && !homeward)
                Begin(p, harvesting ? Errand.Deliver : Errand.Forage);
        }

        var facing = offset;
        if (arrived)
        {
            if (harvesting) facing = p.Id == 3 ? new(1, .11f) : new(p.Id % 2 == 0 ? .61f : -.63f, 1);
            else if (inside) facing = new Vector2(.27f, 1) - conditions.Wind.LimitLength(1) * .45f;
            else facing = stage < 4 ? Fire - p.Position : Yard(2.05f, 5.32f) - p.Position;
        }
        var desired = Atan2(facing.X, facing.Y);
        var lastYaw = p.Yaw;
        p.Yaw = RotateToward(p.Yaw, desired, dt * 2.85f);
        var pivot = .12f * Abs(AngleDifference(lastYaw, p.Yaw));
        var target = arrived ? 0 : Min(distance * 3.5f, p.Pace * conditions.Traction * (1 + rain * .32f - .11f * p.Load));
        target *= SmoothStep(.52f, .98f, Cos(desired - p.Yaw));
        p.Speed = MoveToward(p.Speed, target, dt * 2.8f);
        var advance = arrived ? 0 : Min(distance, p.Speed * dt);
        if (advance > 0)
        {
            var direction = offset / distance;
            var move = direction;
            foreach (var other in people)
            {
                if (other == p) continue;
                var separation = p.Position - other.Position;
                if (separation.LengthSquared() >= .71f || separation.Dot(direction) > 0) continue;
                var lateral = direction.Orthogonal();
                var side = lateral.Dot(separation) < 0 ? -1 : 1;
                move += lateral * (side * .83f * (1 - SmoothStep(.36f, .84f, separation.Length())));
            }
            p.Position += move.Normalized() * advance;
        }
        p.Phase = (p.Phase + (advance + pivot) / (Stride * p.Size)) % 1;
        var labor = arrived && harvesting && !homeward;
        var warm = atFire && !shelter && (conditions.Cold || dusk > .45f || p.Id == 0);
        p.WarmHands = MoveToward(p.WarmHands, warm ? 1 : 0, dt * 1.17f);
        p.Crouch = MoveToward(p.Crouch, arrived && (inside || atFire && homeward) ? 1 : 0, dt * 1.37f);
        p.Working = MoveToward(p.Working, labor ? 1 : 0, dt * 2.05f);
        var yaw = new Basis(Vector3.Up, p.Yaw).Scaled(Vector3.One * p.Size);
        var root = new Vector3(p.Position.X, height(p.Position.X, p.Position.Y) + .055f * conditions.Pack, p.Position.Y);
        p.Rig.Transform = new Transform3D(yaw, root);

        var walking = SmoothStep(0, .66f, Max(p.Speed, pivot / Max(.001f, dt)));
        var wave = Cos(Tau * (p.Phase - .035f)) * walking;
        var rhythm = .5f - .5f * Cos(p.Time * (2.33f + .12f * p.Id));
        var gather = p.Id is 1 or 2 or 3 ? p.Working * (.33f + .67f * rhythm) : 0;
        var carrying = p.Id is 1 or 2 ? p.Load : 0;
        var lean = .055f + .068f * walking + .16f * rain + .84f * gather + .096f * carrying + .076f * chill +
            .2f * p.Crouch + .09f * p.WarmHands;
        var breathing = .004f * Sin(p.Time * 2.64f);
        var rise = -.018f - .035f * wave * wave - .254f * gather - .287f * p.Crouch;
        var shift = new Vector3(.026f * Sin(Tau * p.Phase) * walking, rise, -.09f * gather - .123f * p.Crouch);
        var hips = Pivot(new(0, .9f, 0), new Vector3(0, .9f, 0) + shift, new Basis(Vector3.Up, .083f * wave));
        var spine = new Vector3(0, .991f, 0);
        var chest = Pivot(spine, hips * spine + Vector3.Up * breathing,
            Basis.FromEuler(new(lean, -.106f * wave, -.034f * wave + .015f * Sin(p.Time))));
        var atlas = new Vector3(0, 1.479f, .022f);
        var looking = .31f * Sin(.9f * p.Time) + .13f * Sin(1.78f * p.Time) - .13f * wave;
        var wind = conditions.Wind;
        var headwind = Max(0, -wind.Dot(new Vector2(Sin(p.Yaw), Cos(p.Yaw)))) / 12;
        var pitch = .065f + .21f * rain + .095f * dusk + .78f * gather + .053f * Sin(1.63f * p.Time)
            + Min(.21f, headwind * .086f) + .066f * chill;
        var head = Pivot(atlas, chest * atlas, Basis.FromEuler(new(pitch, looking, .045f * Sin(p.Time * 1.21f))));
        p.Rig.SetBonePose(Hips, hips);
        p.Rig.SetBonePose(Chest, chest);
        p.Rig.SetBonePose(Head, head);
        var blink = 1 - SmoothStep(.013f, .119f, Abs(PosMod(p.Time + .51f * Sin(p.Time * .83f), 4.17f + p.Id * .23f) - 2));
        var opening = Max(.055f, 1 - .95f * blink - .18f * rain - Min(.16f, headwind * .1f));
        var eyes = new Vector3(0, 1.579f, .093f);
        p.Rig.SetBonePose(Eyes, head * Pivot(eyes, eyes, Basis.Identity.Scaled(new Vector3(1, opening, 1))));
        // The folds sit inside the shoulder wrap in warm air and stand up against the wind.
        var collar = new Vector3(0, 1.427f, 0);
        var wrap = .14f + .86f * Max(chill, dampness * .75f);
        p.Rig.SetBonePose(Collar, chest * Pivot(collar, collar,
            Basis.Identity.Scaled(new Vector3(.86f + .14f * wrap, wrap, .86f + .14f * wrap))));
        if (p.Id is 1 or 2)
        {
            var basePoint = new Vector3(0, 1.317f, -.21f);
            var growth = .02f + .98f * SmoothStep(0, 1, carrying);
            p.Rig.SetBonePose(Cargo, chest * Pivot(basePoint, basePoint,
                Basis.Identity.Scaled(new Vector3(.72f + .28f * growth, growth, .8f + .2f * growth))));
        }
        for (var side = 0; side < 2; side++)
        {
            Leg(p, side, hips, walking);
            Arm(p, side, chest, wave, gather, rhythm);
        }
        p.Planted = true;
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
        // Keep one sole fixed in world space while the pelvis advances, including on bends.
        var lift = Sin(Pi * swing) * walking;
        var x = .094f * side;
        var hip = new Vector3(x, .9f, 0);
        var knee = new Vector3(x, .484f, 0);
        var ankle = new Vector3(x, .088f, 0);
        var rig = p.Rig.Transform;
        var atRest = new Vector3(x + side * .018f, 0, side * .052f);
        if (!p.Planted) p.Contacts[i] = p.LiftOff[i] = rig * atRest;
        else if (swing <= 0) p.LiftOff[i] = p.Contacts[i];
        else if (walking > 0)
        {
            var stride = Stride * (1 + .5f * Stance - phase) * SmoothStep(.03f, .69f, p.Speed);
            var landing = rig * new Vector3(atRest.X, 0, stride);
            p.Contacts[i] = p.LiftOff[i].Lerp(landing, SmoothStep(0, 1, swing));
        }
        var foot = rig.AffineInverse() * p.Contacts[i];
        foot.X = Clamp(foot.X, atRest.X - .073f, atRest.X + .073f);
        foot.Z = Clamp(foot.Z, -.315f, .318f);
        var support = FootSupport.Sample(height, rig, foot, .058f, .168f, .049f, conditions.Pack);
        shadows.Place(2 * p.Id + i, support, .202f, .347f, lift, conditions);
        foot.Y = support.Height + .083f + (.11f + .052f * conditions.Pack) * lift;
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
        var roll = .31f * lift * Cos(Pi * swing) + support.Pitch * (1 - lift);
        var turn = new Vector3(roll, side * .08f, support.Roll * (1 - lift));
        p.Rig.SetBonePose(bone + 2, Pivot(ankle, foot, Basis.FromEuler(turn)));
    }

    private void Arm(Resident p, int i, Transform3D chest, float wave, float gather, float rhythm)
    {
        var side = i * 2 - 1;
        var shoulder = new Vector3(side * .211f, 1.396f, 0);
        var elbow = new Vector3(side * .221f, 1.087f, .012f);
        var wrist = new Vector3(side * .224f, .835f, .024f);
        var grips = i == 1 && (p.Id == 0 || p.Id == 3);
        var swing = .42f * wave * side;
        var gesture = .26f * p.Working * rhythm;
        var upper = grips ? .22f + .09f * swing + .67f * gather : swing + .12f + gesture + .36f * gather;
        var fore = grips ? 1.39f - .52f * gather : upper + .31f + .37f * gesture + .11f * Sin(p.Time * 2.3f);
        if (!grips)
        {
            upper = Lerp(upper, .08f + .28f * (1 - rhythm), gather);
            fore = Lerp(fore, .12f + .48f * (1 - rhythm), gather);
            fore = Lerp(fore, 1.28f, chill * (1 - p.Working) * .41f);
            upper = Lerp(upper, .68f + rhythm * .057f, p.WarmHands);
            fore = Lerp(fore, 1.66f + .15f * rhythm, p.WarmHands);
        }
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
        // A carried pole has to tip forward as the knees bend, otherwise its end buries in the soil.
        var tip = p.Rig.Transform * (grasp + new Vector3(0, 0, -.935f * Sin(inclination)));
        var reach = grasp.Y - (height(tip.X, tip.Z) - p.Rig.Position.Y) / p.Size;
        inclination = Min(inclination, -Acos(Clamp((reach - .017f) / .94f, .1f, 1)));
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
            var wool = mantle.Lerp(accent, .46f);
            Form(Collar, wool, [new(1417, 145, 123), new(1443, 131, 112), new(1463, 116, 103),
                new(1477, 122, 114), new(1496, 101, 93), new(1503, 79, 72)], folds: 5, sides: 24);
            Form(Collar, wool.Darkened(.21f), [new(1464, 121, 111), new(1471, 124, 115)], folds: 4, sides: 24);
            // Paired hems and a contrasting cord reinforce the otherwise smooth cloth silhouette.
            Form(Hips, tunic.Darkened(.23f), [new(hem + 10, 207, 173), new(hem + 17, 208, 173)],
                folds: 8, sides: 28, skirt: true);
            Form(Hips, accent.Darkened(.12f), [new(hem + 34, 205, 173), new(hem + 38, 204, 171)],
                folds: 8, sides: 28, skirt: true);
            for (var stitch = -5; stitch <= 5; stitch++)
            {
                var angle = stitch * .214f;
                Cord(Hips, accent, 2.2f,
                    new(158 * Sin(angle - .037f), 1010, 119 * Cos(angle - .037f)),
                    new(157 * Sin(angle + .034f), 1014, 119 * Cos(angle + .034f)));
            }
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
            var lips = skin.Lerp(new Color("782e25"), .67f);
            Cord(Head, lips, 2.7f, new(-20, 1521, 92), new(-7, 1522, 96), new(0, 1521, 97),
                new(7, 1522, 96), new(20, 1521, 92));
            Cord(Head, lips.Lightened(.12f), 2.6f, new(-15, 1518, 93), new(0, 1517, 97), new(15, 1518, 93));
            foreach (var sign in new[] { -1, 1 })
            {
                Form(Head, skin, [new(1540, 5, 6, -3, sign * 77), new(1567, 12, 17, -2, sign * 79),
                    new(1589, 7, 10, 0, sign * 79)], sides: 10);
                Cord(Head, skin.Darkened(.26f), 3, new(sign * 85, 1559, 6),
                    new(sign * 89, 1578, 0), new(sign * 83, 1582, -5));
                Cord(Head, skin.Darkened(.53f), 2.4f, new(sign * 6, 1546, 115), new(sign * 12, 1547, 112));
                var eye = sign * 32;
                var white = new Color("c7b2a0");
                var inner = new Vector3(sign * 20, 1578, 98);
                var outer = new Vector3(sign * 44, 1579, 86);
                Cord(Eyes, white, 4.2f, inner, new(eye, 1579, 94), outer);
                Form(Eyes, new Color(id == 4 ? "59422e" : "41291d"), [new(1573, 3, 3, 97, eye),
                    new(1579, 6.1f, 4.6f, 97, eye), new(1585, 3, 2, 97, eye)], sides: 12);
                Cord(Eyes, Ink, 3.65f, new(eye, 1577, 99), new(eye, 1581, 99));
                Cord(Eyes, Bone, 1.26f, new(eye - 2, 1580, 102), new(eye - 2, 1581.5f, 102));
                Cord(Eyes, Ink, 1.68f, inner, new(eye, 1585, 96), outer);
                Cord(Eyes, skin.Darkened(.4f), 1.1f, inner, new(eye, 1574, 96), outer);
                Cord(Head, hair, 3.6f, new(sign * 16, 1595, 99), new(sign * 35, 1599, 92), new(sign * 49, 1595, 80));
            }
            Form(Head, hair, [new(1628, 86, 103, -3), new(1644, 90, 107, -3),
                new(1682, 78, 96, -6), new(1710, 54, 65, -7), new(1722, 2, 2, -8)],
                folds: 4, drop: 52, sides: 28, hairline: true);
            foreach (var side in new[] { -1, 1 })
                Cord(Head, hair, 8, new(side * 63, 1638, 64), new(side * 76, 1607, 43),
                    new(side * 76, 1572, 33));
            HairLocks();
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
                Beard();
            }
            if (age >= 3 && id is 2 or 3)
            {
                Form(Head, Reed, [new(1626, 194, 198), new(1634, 196, 201), new(1670, 112, 124),
                    new(1704, 104, 112), new(1751, 77, 80), new(1758, 1, 1)], folds: 2, sides: 28);
                Form(Head, Hide, [new(1673, 115, 125), new(1696, 111, 120)], sides: 24);
            }
        }

        private void HairLocks()
        {
            var swept = id is 1 or 3;
            for (var i = 0; i < 32; i++)
            {
                var angle = Tau * i / 32;
                var front = Cos(angle);
                var root = new Vector3(51 * Sin(angle - .22f), 1704, 62 * Cos(angle - .22f) - 6);
                var ridge = new Vector3(78 * Sin(angle - .09f), 1679, 97 * Cos(angle - .09f) - 6);
                var temple = new Vector3(87 * Sin(angle), 1640 + 3 * Sin(i * 2.16f), 105 * front - 3);
                var level = 1625 - 51 * (1 - front) + 6 * Sin(3 * angle + id) + 4 * Sin(7 * angle + .9f);
                var tip = new Vector3(81 * Sin(angle + .12f), level, 101 * Cos(angle + .12f) - 1);
                var shade = hair.Lightened(.035f + .06f * (.5f + .5f * Sin(i * 5.12f)));
                if (swept) tip.Y += 6;
                Cord(Head, shade, i % 3 == 0 ? 3.6f : 2.45f, root, ridge, temple, tip);
            }
            if (!swept) return;
            // Loop a pair of strands around the gathered knot.
            for (var i = 0; i < 2; i++)
            {
                var loop = new Vector3[19];
                for (var s = 0; s < loop.Length; s++)
                {
                    var a = Tau * s / (loop.Length - 1);
                    loop[s] = new(55 * Sin(a), 1703 + i * 12 + 5 * Cos(a * 3), -75 + 52 * Cos(a));
                }
                Cord(Head, hair.Lightened(.095f), 3.1f, loop);
            }
        }

        private void Beard()
        {
            var length = id == 4 ? 37 : 14;
            Form(Head, hair, [new(1463 - length, 13, 10, 67), new(1473 - length * .5f, 37, 27, 64),
                new(1486, 53, 42, 55), new(1501, 62, 57, 41), new(1512, 65, 66, 29)], folds: 4, drop: 6);
            for (var i = -11; i <= 11; i++)
            {
                var angle = i * .125f;
                var x = Sin(angle);
                var z = Cos(angle);
                var lengthAtChin = length * (1 - x * x);
                var tint = hair.Lightened(.065f + .049f * Sin(i * 4.17f));
                Cord(Head, tint, 3.1f,
                    new(66 * x, 1509 + 32 * x * x, 30 + 65 * z),
                    new(59 * x, 1491 + 16 * x * x, 52 + 46 * z),
                    new(43 * x + 2 * Sin(i), 1462 - lengthAtChin + 4 * Sin(i * 1.84f), 58 + 21 * z));
            }
            foreach (var side in new[] { -1, 1 })
            {
                Cord(Head, hair, 5.1f, new(side * 4, 1533, 100), new(side * 19, 1530, 96),
                    new(side * 27, 1521, 90), new(side * 30, 1511, 88));
                Cord(Head, hair, 7, new(side * 76, 1579, 31), new(side * 71, 1547, 39),
                    new(side * 64, 1512, 47), new(side * 47, 1483, 69));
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
                Cord(Cargo, age >= 3 ? Flax : Bark, 8, new(i * 26, 1311, -204), top);
                Cord(Cargo, age >= 3 ? Reed : new Color("566234"), 16, top, top + new Vector3(i * 5, 70, -15));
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
