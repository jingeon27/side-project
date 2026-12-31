using Godot;

namespace EarthB.Planet;

// A matriarch and her calf share a destination, not a path or a step cycle.
// All motion is local to the clearing, independent of the simulation tick.
internal partial class ElephantHerd : Node3D
{
    private const int Body = 0, Head = 1, Jaw = 2, Eyes = 3, Ears = 5, Tail = 9, Legs = 11;
    private const int Trunk = Legs + 4 * 3, Links = 22, Bundle = Trunk + Links + 1, Drops = 6, Bones = Bundle + 1 + Drops;
    private const float Link = .107f, Stride = 1.68f;
    private static readonly Vector3 Poll = new(0, 2.234f, 1.263f);
    private static Vector3 EarRoot(int side) => new(side * .446f, 2.46f, 1.344f);
    private static Vector3 EyeCenter(int side) => new(side * .384f, 2.296f, 1.891f);
    private static Vector3 RestNose(float joint) => new(0, 2.363f - Link * joint, 2.035f);
    private static Vector3 LegRoot(int index) => new(index % 2 == 0 ? -.421f : .421f, 1.661f, index < 2 ? .849f : -1.026f);
    private static Vector3 Foot(int index) => new(LegRoot(index).X, .058f, index < 2 ? .961f : -1.031f);
    private static Vector2 Forward(float angle) => new(Mathf.Sin(angle), Mathf.Cos(angle));

    private enum Activity { Browse, Forage, Water, Rest, Shelter }

    private sealed class Elephant(bool young, Vector2 start, float heading, float variation)
    {
        internal readonly Skeleton3D Rig = new() { Name = young ? "Calf" : "Matriarch" };
        internal readonly bool Young = young;
        internal readonly float Scale = young ? .535f : 1, Variation = variation;
        internal readonly Vector3[] Nose = new Vector3[Links + 1];
        internal readonly Vector3[] Drips = new Vector3[Drops];
        internal readonly float[] FallTime = new float[Drops];
        internal readonly Vector3[] Planted = new Vector3[4], Takeoff = new Vector3[4];
        internal Vector2 Position = start, Goal = start;
        internal Vector2? Bank;
        internal float Yaw = heading, Phase, Speed, Walking, Look, Attention;
        internal float Sip, Reach, Carry, FeedingTime, Fan, Sniff;
        internal bool Arrived;
    }

    private Elephant[] herd = [];
    private Func<float, float, float> ground = null!;
    private Func<float>? water;
    private ShaderMaterial skin = null!;
    private FootContacts shadows = null!;
    private Random dice = null!;
    private HabitatConditions conditions;
    private Activity activity;
    private float thirst, hold, clock, accumulated, dampness, watch, familySide;

    internal Vector3? FocusPosition => herd.Length == 0 ? null : herd[0].Rig.GlobalPosition;
    internal float Heading => herd.Length == 0 ? 0 : herd[0].Yaw;
    internal void Weather(HabitatConditions weather) => conditions = weather;

    internal void Build(Func<float, float, float> height, int seed, Func<float>? waterLevel = null)
    {
        foreach (var node in GetChildren()) node.QueueFree();
        ground = height;
        water = waterLevel;
        clock = accumulated = dampness = watch = 0;
        activity = Activity.Browse;
        thirst = .845f;
        hold = 5.8f;
        familySide = 1;
        dice = new Random(seed);
        skin = Landscape.Shader("elephant");
        herd = [
            new(false, new(-.93f, 2.26f), -.879f, dice.NextSingle()),
            new(true, new(1.12f, 3.99f), -.577f, dice.NextSingle())
        ];
        shadows = new FootContacts(this, herd.Length * 4);
        foreach (var animal in herd)
        {
            var rig = animal.Rig;
            AddChild(rig);
            var binding = new Skin();
            for (var i = 0; i < Bones; i++)
            {
                rig.AddBone($"Joint_{i}");
                rig.SetBoneRest(i, Transform3D.Identity);
                binding.AddBind(i, Transform3D.Identity);
            }
            rig.AddChild(new MeshInstance3D
            {
                Mesh = new Model(animal.Young).Build(),
                MaterialOverride = skin,
                Skeleton = new NodePath(".."),
                Skin = binding,
                ExtraCullMargin = 2.45f
            });
            Pose(animal, 0);
        }
    }

    public override void _Process(double delta)
    {
        if (herd.Length == 0 || !IsVisibleInTree()) return;
        accumulated += (float)delta;
        var eye = GetViewport().GetCamera3D();
        if (eye != null && eye.Position.LengthSquared() > 34 * 34 && accumulated < 1f / 20) return;
        var dt = Mathf.Min(.09f, accumulated);
        accumulated = 0;
        clock += dt;
        Decide(dt);
        foreach (var animal in herd)
        {
            Move(animal, dt);
            Pose(animal, dt);
        }
        var wet = Mathf.MoveToward(dampness, conditions.Rain, dt * (dampness < conditions.Rain ? .42f : .038f));
        if (wet != dampness)
        {
            dampness = wet;
            skin.SetShaderParameter("wetness", wet);
        }
    }

    // Search two separate strips of shoreline. A falling water table can expose a
    // shallow shelf, so choose a new standing point for every trip to the water.
    private Vector2? FindBank(Elephant animal)
    {
        var z = animal.Young ? 5.48f : 3.43f;
        var surface = water?.Invoke() ?? 0;
        var wet = -8f;
        var dry = -1f;
        if (ground(wet, z) >= surface || ground(dry, z) <= surface) return null;
        for (var i = 0; i < 12; i++)
        {
            var x = (wet + dry) * .5f;
            if (ground(x, z) > surface) dry = x;
            else wet = x;
        }
        var stand = new Vector2(dry + 2.12f * animal.Scale, z);
        var footLevel = ground(stand.X - animal.Scale * 1.22f, z);
        var grade = ground(stand.X + animal.Scale, z) - footLevel;
        return footLevel > surface && grade < 1.12f * animal.Scale ? stand : null;
    }

    private void Decide(float dt)
    {
        var adult = herd[0];
        var calf = herd[1];
        var danger = conditions.Severe || conditions.Cold;
        var settled = adult.Arrived && (activity != Activity.Water || calf.Arrived);
        if (settled && hold > 0) hold -= dt;
        if (activity != Activity.Water) thirst = Math.Min(1, thirst + conditions.Thirst * dt * .018f);
        else if (settled) thirst = Math.Max(0, thirst - dt * .115f);
        if (danger)
        {
            if (activity != Activity.Shelter)
            {
                // Put the adult upwind; keep the smaller body out of the worst gusts.
                activity = Activity.Shelter;
                var wind = conditions.Wind.LimitLength(1);
                adult.Goal = new Vector2(3.1f, 1.84f) - .77f * wind;
                adult.Arrived = false;
                hold = 4;
            }
            return;
        }
        if (hold > 0) return;
        if (activity != Activity.Water && thirst >= .85f)
        {
            adult.Bank = FindBank(adult);
            calf.Bank = FindBank(calf);
            if (adult.Bank is { } bank && calf.Bank is { } shallow)
            {
                activity = Activity.Water;
                adult.Goal = bank;
                calf.Goal = shallow;
                adult.Arrived = calf.Arrived = false;
                hold = 11.2f + 2.4f * dice.NextSingle();
                familySide = 1;
                return;
            }
        }
        if (activity == Activity.Forage)
        {
            activity = conditions.Dusk > .68f || dice.NextSingle() < .14f ? Activity.Rest : Activity.Browse;
            hold = (activity == Activity.Rest ? 10 : 6.4f) + 5.1f * dice.NextSingle();
            return;
        }
        var goal = new Vector2(2.5f, 2.65f);
        for (var trial = 0; trial < 9; trial++)
        {
            var p = new Vector2(-.8f + dice.NextSingle() * 6.72f, -2.45f + dice.NextSingle() * 10.14f);
            if (p.DistanceSquaredTo(adult.Position) < 9 || !MeadowTrail.Clear(adult.Position, p, ground)) continue;
            goal = p;
            break;
        }
        var direction = (goal - adult.Position).Normalized();
        familySide = direction.Orthogonal().Dot(calf.Position - adult.Position) > 0 ? 1 : -1;
        adult.Goal = goal;
        adult.Arrived = false;
        activity = Activity.Forage;
        hold = .58f;
    }

    private void Move(Elephant animal, float dt)
    {
        var toWater = activity == Activity.Water;
        var adult = herd[0];
        var pace = 1.05f;
        if (animal.Young)
        {
            var separation = animal.Position - adult.Position;
            var length = separation.Length();
            pace = Mathf.Lerp(1.04f, 1.75f, Mathf.SmoothStep(2.55f, 4.6f, length));
            if (!toWater)
            {
                var axis = Forward(adult.Yaw);
                var side = axis.Orthogonal() * familySide;
                var near = activity == Activity.Shelter;
                if (near && conditions.Wind.LengthSquared() > 1)
                    side = axis.Orthogonal() * (axis.Orthogonal().Dot(conditions.Wind) > 0 ? 1 : -1);
                var offset = near ? side * 1.59f :
                    side * (2.14f + .19f * Mathf.Sin(clock * .81f)) - axis * (.57f + .49f * Mathf.Cos(clock * .64f));
                var beside = adult.Position + offset;
                if (beside.DistanceSquaredTo(animal.Goal) > .75f || length > 3.3f || near)
                    animal.Goal = beside;
                if (ground(animal.Goal.X, animal.Goal.Y) < .18f) animal.Goal = adult.Position - axis * 2.74f;
            }
            // Keep the calf beside the flank rather than crossing the mother's legs on a turn.
            var nearest = adult.Position + Forward(adult.Yaw) * Mathf.Clamp(separation.Dot(Forward(adult.Yaw)), -.88f, 1.38f);
            var away = animal.Position - nearest;
            if (away.LengthSquared() < 1.44f * 1.44f)
            {
                animal.Position += away.Normalized() * Math.Min(dt * 1.34f, 1.44f - away.Length());
                if (!toWater) familySide = Forward(adult.Yaw).Orthogonal().Dot(away) > 0 ? 1 : -1;
            }
        }
        else if (animal.Position.DistanceSquaredTo(herd[1].Position) > 4.55f * 4.55f) pace *= .45f;

        var last = animal.Yaw;
        var step = MeadowTrail.Approach(ref animal.Position, animal.Goal, ref animal.Yaw, ref animal.Speed,
            pace * conditions.Traction, dt, animal.Young ? 1.28f : .634f, toWater);
        animal.Arrived = animal.Position.DistanceSquaredTo(animal.Goal) < .06f * .06f
            && (!toWater || Mathf.Cos(animal.Yaw + Mathf.Pi / 2) > .999f);
        if (animal.Arrived && !toWater && animal.Young)
        {
            // Face the same trail, except when checking the mother's position.
            var toward = adult.Position - animal.Position;
            var bearing = Mathf.Atan2(toward.X, toward.Y);
            var angle = Mathf.LerpAngle(adult.Yaw, bearing, activity == Activity.Rest ? .54f : .19f);
            animal.Yaw = Mathf.RotateToward(animal.Yaw, angle, .38f * dt);
        }
        var turning = Mathf.Abs(Mathf.AngleDifference(last, animal.Yaw));
        var motion = Mathf.Max(step / animal.Scale, 1.29f * turning);
        animal.Walking = Mathf.MoveToward(animal.Walking, Mathf.SmoothStep(.022f, .45f, motion / dt), dt * 4.8f);
        animal.Phase = (animal.Phase + motion / Stride) % 1;
        var other = herd[animal.Young ? 0 : 1].Position - animal.Position;
        var attention = Mathf.AngleDifference(animal.Yaw, Mathf.Atan2(other.X, other.Y));
        if (!animal.Young) watch = Mathf.SmoothStep(.63f, .96f, Mathf.Sin(clock * .77f + animal.Variation));
        animal.Attention = animal.Young ? .5f + .31f * Mathf.Sin(clock * .63f) : watch;
        var aim = Mathf.Clamp(attention, -.57f, .57f) * animal.Attention;
        animal.Look = Mathf.MoveToward(animal.Look, toWater ? 0 : aim, dt * .3f);
    }
}
