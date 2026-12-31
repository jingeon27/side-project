using Godot;
using System;
using System.Collections.Generic;

namespace EarthB.Planet;

// A small family in the clearing. Their motion is local scenery and never advances the world clock.
internal partial class WildDeer : Node3D
{
    private const int Head = 5, Jaw = 6, Ears = 7, Eyes = 9, Tail = 11, Legs = 12, Bones = Legs + 16;
    private const float Stride = .69f;
    private static readonly Vector3 Shoulder = new(0, .670f, .250f), Poll = new(0, 1.11f, .536f);
    private static readonly Vector3 TailBase = new(0, .754f, -.446f);
    private static Vector3 Ear(int side) => Poll + new Vector3(side * .054f, .064f, -.008f);
    private static Vector3 Eye(int side) => Poll + new Vector3(side * .075f, .004f, .096f);

    private enum Kind { Doe, Fawn, Buck }

    private enum Activity { Browse, Watch, Follow, Drink, Shelter, Escape, Return, Leave }

    private sealed class Deer(Kind kind, Vector2 start, float scale, float delay, float variation)
    {
        internal readonly Skeleton3D Rig = new() { Name = kind.ToString() };
        internal readonly Kind Type = kind;
        internal readonly float Size = scale, Delay = delay, Variation = variation;
        internal readonly Vector3[] Planted = new Vector3[4], Takeoff = new Vector3[4];
        internal Vector2 Position = start, Goal = start;
        internal float Phase, Grazing, Attention, Speed, Pause = 1.7f + variation * 3, Thirst = .36f + variation * .32f;
        internal float Yaw = kind == Kind.Fawn ? -1.08f : 1.13f, Look = kind == Kind.Fawn ? .38f : -.54f;
        internal bool Near, SeekingCover;
        internal bool Present = true, Wanted = true;
        internal float Sprint, Alarm;
        internal Vector2 Danger;
        internal Activity Task = kind == Kind.Doe ? Activity.Watch : Activity.Browse;
    }

    private readonly List<Deer> family = new();
    private Func<float, float, float> ground = null!;
    private float clock, rain, accumulated;

    internal float Feeding => family.Count == 0 ? 0 : family[0].Grazing;
    internal Vector3? FocusPosition => family.Count == 0 ? null : family[0].Rig.GlobalPosition;
    private HabitatConditions conditions;
    private Vector2? bank;
    private Random dice = null!;
    private ShaderMaterial coat = null!, fringe = null!;
    private float wetness;
    private FootContacts shadows = null!;
    private bool counted;
    private float lastAlarm = -10;
    private Vector2? wolfPosition;

    // Passing on a tangent lets a retreating hunter and a returning family cross
    // without walking through each other. Both parties obey the same separation.
    private static Vector2 Pass(Vector2 from, Vector2 goal, Vector2 obstacle, float radius)
    {
        var offset = obstacle - from;
        var distance = offset.Length();
        if (distance < .001f || distance > radius + 1.24f) return goal;
        var toward = offset / distance;
        var stride = goal - from;
        var ahead = stride.Dot(toward);
        if (ahead <= 0 || ahead < distance - radius && distance > radius) return goal;
        var tangent = toward.Orthogonal();
        var along = stride.Dot(tangent);
        var side = along < 0 ? -1 : 1;
        if (Mathf.Abs(along) * distance > radius * stride.Length()) return goal;
        return from + toward * Mathf.Clamp(distance - radius - .08f, -.57f, .83f) + tangent * (.87f * side);
    }

    internal Vector2 Passage(Vector2 from, Vector2 goal)
    {
        foreach (var animal in family)
            if (animal.Present) goal = Pass(from, goal, animal.Position, 1.41f);
        return goal;
    }

    internal void Observe(Vector2 hunter, bool crossing)
    {
        wolfPosition = hunter;
        if (crossing && Closest(hunter) is { } nearest && nearest.DistanceSquaredTo(hunter) < 7.3f)
            Threat(hunter, false);
    }

    internal Vector2? Closest(Vector2 position)
    {
        Vector2? point = null;
        var best = float.PositiveInfinity;
        foreach (var animal in family)
        {
            if (!animal.Present || !animal.Wanted || animal.Task == Activity.Return) continue;
            var d = position.DistanceSquaredTo(animal.Position);
            if (d >= best) continue;
            best = d;
            point = animal.Position;
        }
        return point;
    }

    // Hysteresis prevents seasonal fluctuations at a threshold from repeatedly
    // removing and re-creating a deer. Existing hoofprints fade on their own.
    internal void Grazers(float abundance)
    {
        foreach (var animal in family)
        {
            if (animal.Type == Kind.Doe) continue;
            var threshold = animal.Type == Kind.Fawn ? 19 : 38;
            var margin = !counted ? 0 : animal.Wanted ? -4 : 4;
            var wanted = abundance >= threshold + margin;
            if (wanted == animal.Wanted) continue;
            animal.Wanted = wanted;
            if (!counted && !wanted)
            {
                HideDeer(animal);
                continue;
            }
            // Enter and leave at the same woodland fringe, never on top of the doe.
            var edge = animal.Type == Kind.Buck ? new Vector2(9.68f, -8.77f) : new Vector2(11.2f, -5.27f);
            if (wanted && !animal.Present)
            {
                animal.Present = animal.Rig.Visible = true;
                animal.Position = edge;
                animal.Yaw = -1.04f;
                animal.Speed = animal.Sprint = animal.Grazing = 0;
                Array.Fill(animal.Planted, Vector3.Inf);
            }
            animal.Task = wanted ? Activity.Return : Activity.Leave;
            animal.Goal = wanted ? new Vector2(2.8f, 4.27f) : edge;
            animal.Pause = .63f;
        }
        counted = true;
    }

    private void HideDeer(Deer animal)
    {
        animal.Present = animal.Rig.Visible = false;
        var hidden = new FootSupport(0, 0, 0, Vector3.Down * 8, Basis.Identity);
        for (var i = 0; i < 4; i++)
            shadows.Place((int)animal.Type * 4 + i, hidden, .122f, .193f, 1, conditions);
    }

    internal void Threat(Vector2 hunter, bool pursuing)
    {
        if (Closest(hunter) is not { } nearest) return;
        var distance = hunter.DistanceTo(nearest);
        if (distance > 7.65f) return;
        var escape = distance < (pursuing ? 4.86f : 3.12f) + .55f * conditions.Sky.Fog;
        var regroup = clock - lastAlarm > 2.42f;
        var direction = hunter.DirectionTo(family[0].Position);
        if (direction.LengthSquared() < .5f) direction = Vector2.Up;
        foreach (var animal in family)
        {
            if (!animal.Present || !animal.Wanted || animal.Task == Activity.Return) continue;
            animal.Alarm = 2.4f;
            animal.Danger = hunter;
            animal.Attention = Mathf.Max(animal.Attention, 1.17f);
            if (!escape || !regroup) continue;
            // Bunch on the mother's line while maintaining different escape lanes.
            var offset = animal.Type switch { Kind.Fawn => .23f, Kind.Buck => -.31f, _ => 0 };
            var best = float.NegativeInfinity;
            var spot = animal.Position;
            for (var j = 0; j < 11; j++)
            {
                var angle = offset + (j % 2 == 0 ? 1 : -1) * ((j + 1) / 2) * .48f;
                var away = direction.Rotated(angle);
                var candidate = animal.Position + away * (5.72f + .48f * animal.Variation);
                var home = new Vector2(0, 4.5f);
                var score = 3 * away.Dot(direction) - .095f * candidate.DistanceSquaredTo(home);
                if (score <= best || candidate.DistanceSquaredTo(hunter) < 22 ||
                    !MeadowTrail.Clear(animal.Position, candidate, ground)) continue;
                spot = candidate;
                best = score;
            }
            animal.Goal = spot;
            animal.Task = Activity.Escape;
            animal.Pause = 1.55f;
        }
        if (escape && regroup) lastAlarm = clock;
    }

    internal void Weather(HabitatConditions weather)
    {
        conditions = weather;
        rain = weather.Rain;
    }

    internal void Build(Func<float, float, float> height, int seed)
    {
        foreach (var node in GetChildren()) node.QueueFree();
        family.Clear();
        counted = false;
        wolfPosition = null;
        lastAlarm = -10;
        ground = height;
        clock = accumulated = 0;
        dice = new Random(seed);
        bank = MeadowTrail.Bank(height, .82f);
        wetness = 0;
        coat = new ShaderMaterial { Shader = new Shader { Code = Pelt } };
        fringe = new ShaderMaterial { Shader = coat.Shader };
        fringe.SetShaderParameter("fringe", true);
        coat.NextPass = fringe;
        family.Add(new Deer(Kind.Doe, new(-1.15f, 6.90f), 1, 0, dice.NextSingle()));
        family.Add(new Deer(Kind.Fawn, new(1.14f, 6.28f), .65f, 4.16f, dice.NextSingle()));
        family.Add(new Deer(Kind.Buck, new(-3.52f, 5.18f), 1.06f, 7.54f, dice.NextSingle()));
        shadows = new FootContacts(this, family.Count * 4);
        foreach (var animal in family)
        {
            var rig = animal.Rig;
            AddChild(rig);
            var skin = new Skin();
            for (var i = 0; i < Bones; i++)
            {
                rig.AddBone($"Joint_{i}");
                rig.SetBoneRest(i, Transform3D.Identity);
                skin.AddBind(i, Transform3D.Identity);
            }
            rig.AddChild(new MeshInstance3D
            {
                Mesh = new Sculpt(animal.Type).Build(), MaterialOverride = coat,
                Skeleton = new NodePath(".."), Skin = skin, ExtraCullMargin = 1.25f
            });
            Pose(animal, null, 0);
        }
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        accumulated += (float)delta;
        var camera = GetViewport().GetCamera3D();
        if (camera != null && camera.Position.LengthSquared() > 32 * 32 && accumulated < 1f / 20) return;
        var dt = Mathf.Min(.09f, accumulated);
        accumulated = 0;
        clock += dt;
        var damp = Mathf.MoveToward(wetness, rain, dt * (rain > wetness ? .39f : .051f));
        if (wetness != damp)
        {
            wetness = damp;
            coat.SetShaderParameter("wet", damp);
            fringe.SetShaderParameter("wet", damp);
        }
        foreach (var animal in family)
        {
            if (!animal.Present) continue;
            if (!animal.Wanted && animal.Position.DistanceSquaredTo(animal.Goal) < .014f) HideDeer(animal);
            else Pose(animal, camera, dt);
        }
    }

    private float Floor(Deer animal, Vector3 point)
    {
        var p = animal.Rig.Transform * point;
        return (ground(p.X, p.Z) + .055f * conditions.Pack - animal.Rig.Position.Y) / animal.Size;
    }

    private static Transform3D Around(Vector3 pivot, Vector3 target, Basis basis) => new(basis, target - basis * pivot);

    private void ChooseGround(Deer animal, bool shelter)
    {
        animal.SeekingCover = shelter;
        var mother = family[0];
        var young = animal.Type == Kind.Fawn;
        var companion = young ? new Vector2(1.05f, .41f) : new Vector2(-1.66f, -1.17f);
        if (mother.Position.X < -4) companion = young ? new(.75f, .94f) : new(1.18f, -1.25f);
        var center = mother.Position + companion;
        var task = Activity.Browse;
        if (shelter)
        {
            var windward = conditions.Wind.Normalized();
            center = new Vector2(-5.19f, 4.14f) + windward * .48f;
            if (animal != mother) center += young ? new Vector2(.81f, .56f) : new Vector2(.32f, -1.31f);
            task = Activity.Shelter;
        }
        else if (animal != mother && (animal.Position.DistanceTo(mother.Position) > (young ? 2.35f : 4.8f)
            || mother.Task == Activity.Drink)) task = Activity.Follow;
        else if (animal == mother && bank.HasValue && animal.Thirst >= 1 && conditions.Sky.Temperature > 1)
        {
            center = bank.Value;
            task = Activity.Drink;
        }
        else
        {
            if (animal == mother)
            {
                // Moist grass is closer to the bank in dry spells. Avoid returning to the last bite.
                center = new Vector2(-3.9f + 4.3f * conditions.Soil, 5.5f);
                if (bank != null && animal.Thirst > .85f && animal.Position.X > -4f) center.X = -4.1f;
            }
            var lookout = animal.Type == Kind.Buck ? .54f : .16f;
            if (dice.NextSingle() < lookout + conditions.Sky.Fog * .16f) task = Activity.Watch;
        }

        animal.Pause = 1.35f + dice.NextSingle() * 3.1f;
        animal.Goal = animal.Position;
        animal.Task = Activity.Watch;
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var spread = task switch
            {
                Activity.Drink or Activity.Shelter => 0,
                Activity.Follow => .36f,
                _ => animal == mother ? 2.75f : young ? .68f : 1.24f
            };
            var candidate = center + Vector2.FromAngle(dice.NextSingle() * Mathf.Tau) * ((.42f + .58f * dice.NextSingle()) * spread);
            if (task != Activity.Drink && candidate.DistanceSquaredTo(animal.Position) < .14f && !shelter) continue;
            var occupied = false;
            foreach (var other in family)
                if (other != animal && other.Present && candidate.DistanceSquaredTo(other.Goal) < .8f) occupied = true;
            if (occupied || !MeadowTrail.Clear(animal.Position, candidate, ground))
            {
                if (shelter) return;
                if (task == Activity.Drink)
                {
                    // Approach the shore through the open glade, never over the tree at the inlet.
                    center = new Vector2(-2, 6);
                    task = Activity.Follow;
                }
                continue;
            }
            animal.Task = task;
            animal.Goal = candidate;
            animal.Pause += task == Activity.Drink ? 3.6f : task == Activity.Browse ? 2 : 0;
            return;
        }
    }

    private float Move(Deer animal, float dt)
    {
        var shelter = conditions.Severe || conditions.Dusk > .83f || conditions.Sky.Temperature < -12;
        var young = animal.Type == Kind.Fawn;
        var lagging = young && animal.Position.DistanceSquaredTo(family[0].Position) > 6.25f;
        var arrived = animal.Position.DistanceSquaredTo(animal.Goal) < .0031f;
        if (arrived && animal.Task == Activity.Drink && animal.Grazing > .79f)
            animal.Thirst = Mathf.Max(0, animal.Thirst - .45f * dt);
        else animal.Thirst = Mathf.Min(1.2f, animal.Thirst + dt * conditions.Thirst * .022f);
        if (arrived && animal.Attention <= 0) animal.Pause -= dt;
        var traveling = animal.Task is Activity.Leave or Activity.Return or Activity.Escape;
        if (traveling ? animal.Wanted && arrived && animal.Pause <= 0 :
            shelter != animal.SeekingCover || animal.Pause <= 0 && animal.Task != Activity.Shelter ||
            !shelter && lagging && animal.Task != Activity.Follow && animal.Task != Activity.Watch)
            ChooseGround(animal, shelter);

        var pace = (lagging ? 1.11f : shelter ? .84f : .53f + .085f * animal.Variation) * conditions.Traction;
        var fleeing = animal.Task == Activity.Escape;
        if (fleeing) pace = (young ? 3.04f : 3.37f) * conditions.Traction;
        else if (animal.Task is Activity.Leave or Activity.Return) pace = 1.57f * conditions.Traction;
        else if (animal.Attention > 1.82f) pace *= .24f;
        // Yield when the grazing route intersects another animal. Offset the approach, never
        // the final drinking point, so the muzzle still reaches the measured shore.
        var waypoint = animal.Goal;
        var toGoal = waypoint - animal.Position;
        if (toGoal.LengthSquared() > 1)
        {
            var direction = toGoal.Normalized();
            var lateral = direction.Orthogonal();
            foreach (var other in family)
            {
                if (other == animal || !other.Present) continue;
                var separation = animal.Position - other.Position;
                var ahead = -separation.Dot(direction);
                if (ahead is <= 0 or > 1.45f || Mathf.Abs(lateral.Dot(separation)) > .72f) continue;
                var side = lateral.Dot(separation) < 0 ? -1 : 1;
                var bypass = animal.Position + direction * .58f + lateral * (.81f * side);
                if (MeadowTrail.Clear(animal.Position, bypass, ground)) waypoint = bypass;
            }
        }
        if (wolfPosition is { } hunter) waypoint = Pass(animal.Position, waypoint, hunter, 1.38f);
        var lastYaw = animal.Yaw;
        var step = MeadowTrail.Approach(ref animal.Position, waypoint, ref animal.Yaw, ref animal.Speed,
            pace, dt, fleeing ? 5.45f : 2.04f, animal.Task == Activity.Drink);
        var pivot = .24f * Mathf.Abs(Mathf.AngleDifference(lastYaw, animal.Yaw)) * animal.Size;
        animal.Sprint = Mathf.SmoothStep(.8f, 2.85f, animal.Speed);
        var stride = Stride * animal.Size * (1 + 1.11f * animal.Sprint + (young ? .26f : 0) * animal.Sprint);
        animal.Phase = (animal.Phase + (step + pivot) / stride) % 1;
        return Mathf.SmoothStep(.01f, .43f, Mathf.Max(animal.Speed, pivot / Mathf.Max(.001f, dt)));
    }

    private void Pose(Deer animal, Camera3D? camera, float dt)
    {
        var rig = animal.Rig;
        var t = clock * (.953f + .083f * animal.Variation) + animal.Delay;
        var walk = Move(animal, dt);
        var drinking = animal.Task == Activity.Drink && Mathf.Cos(animal.Yaw + Mathf.Pi / 2) > .96f;
        var graze = animal.Position.DistanceSquaredTo(animal.Goal) < .004f &&
            (animal.Task == Activity.Browse || drinking) ? 1 - walk : 0;
        var point = animal.Position;
        var basis = new Basis(Vector3.Up, animal.Yaw).Scaled(Vector3.One * animal.Size);
        rig.Transform = new Transform3D(basis, new Vector3(point.X, ground(point.X, point.Y) + .055f * conditions.Pack, point.Y));

        // A close observer interrupts grazing, but a stationary viewer soon becomes familiar.
        var bearing = animal.Type == Kind.Fawn ? .54f : -.73f;
        if (camera != null)
        {
            var eye = rig.ToLocal(camera.GlobalPosition) - Poll;
            var distance = eye.Length() * animal.Size;
            if (!animal.Near && distance < 4.4f)
            {
                animal.Near = true;
                animal.Attention = 2.55f;
            }
            else if (distance > 5.4f) animal.Near = false;
            bearing = Mathf.Atan2(eye.X, eye.Z);
        }
        animal.Alarm = Mathf.Max(0, animal.Alarm - dt);
        if (animal.Alarm > 0)
        {
            var danger = animal.Danger - animal.Position;
            bearing = Mathf.AngleDifference(animal.Yaw, Mathf.Atan2(danger.X, danger.Y));
        }
        animal.Attention = Mathf.Max(0, animal.Attention - dt);
        var alert = Mathf.SmoothStep(0, .73f, animal.Attention);
        var eating = graze * (1 - alert);
        animal.Grazing = dt == 0 ? eating : Mathf.MoveToward(animal.Grazing, eating, dt * (1.39f + .45f * alert));
        var pulse = animal.Phase * Mathf.Tau;
        var sway = .012f * walk * Mathf.Sin(pulse);
        var bob = (.013f + .021f * animal.Sprint) * walk * Mathf.Sin(2 * pulse);
        var bound = .084f * animal.Sprint * Mathf.Max(0, Mathf.Sin(pulse - .76f));
        var fore = Floor(animal, new Vector3(0, 0, .285f));
        var rear = Floor(animal, new Vector3(0, 0, -.322f));
        var hips = new Transform3D(Basis.Identity, new Vector3(-sway, rear - bob + bound, 0));
        var kneel = drinking ? Mathf.Clamp(fore + rig.Position.Y / animal.Size - .1f, 0, .19f) : 0;
        var chest = new Transform3D(Basis.Identity, new Vector3(sway,
            fore + bob + bound - (.045f + kneel) * animal.Grazing + .003f * Mathf.Sin(3.02f * t), .025f * animal.Grazing));
        var spine = new Basis(Vector3.Right, -Mathf.Atan2(chest.Origin.Y - hips.Origin.Y, .607f));
        rig.SetBonePose(0, hips);
        rig.SetBonePose(1, Around(new Vector3(0, .71f, 0),
            new Vector3(0, .71f + (chest.Origin.Y + hips.Origin.Y) * .5f, 0), spine));
        rig.SetBonePose(2, chest);
        var flick = Mathf.Pow(Mathf.Max(0, Mathf.Cos(t * 1.91f)), 14);
        rig.SetBonePose(Tail, Around(TailBase, hips * TailBase,
            Basis.FromEuler(new Vector3(.69f * flick + .78f * animal.Sprint, .53f * flick * Mathf.Sin(17 * t), 0))));
        HeadPose(animal, chest, bearing, alert, t, dt);
        for (var leg = 0; leg < 4; leg++) LegPose(animal, leg, leg < 2 ? chest : hips, walk);
    }

    private void HeadPose(Deer animal, Transform3D chest, float bearing, float alert, float t, float dt)
    {
        var rig = animal.Rig;
        var eating = animal.Grazing;
        var watch = Mathf.Max(alert, animal.Task == Activity.Watch ? .66f : .11f);
        watch *= 1 - Mathf.SmoothStep(1.84f, 2.86f, Mathf.Abs(bearing));
        var scan = .245f * Mathf.Sin(1.05f * t) + .085f * Mathf.Sin(2.76f * t);
        var gaze = Mathf.Lerp(scan, Mathf.Clamp(bearing, -1.32f, 1.32f), watch);
        animal.Look = Mathf.Lerp(animal.Look, Mathf.Lerp(gaze, .13f * Mathf.Sin(t * 2.31f), eating),
            1 - Mathf.Exp(-5.6f * dt));
        var nod = .039f * Mathf.Sin(2.47f * t) - .092f * watch;
        var tilt = nod + .78f * eating;
        var root = chest * Shoulder;
        var reach = Poll - Shoulder;
        var headScale = animal.Type == Kind.Fawn ? 1.14f : 1;
        var mouth = new Vector3(0, -.125f, .267f).Rotated(Vector3.Right, tilt) * headScale;
        var drinking = animal.Task == Activity.Drink;
        var bite = drinking ? -.024f + .014f * Mathf.Sin(5.1f * t) : .011f * Mathf.Sin(t * 9) + .007f * Mathf.Sin(4.73f * t);
        var surface = drinking ? -rig.Position.Y / animal.Size : Floor(animal, new Vector3(0, 0, .814f));
        var height = surface + .049f + bite - mouth.Y;
        var pitch = (Mathf.Atan2(reach.Y, reach.Z) -
            Mathf.Asin(Mathf.Clamp((height - root.Y) / reach.Length(), -.91f, .91f))) * eating + nod * .42f;
        var bend = new Vector3(pitch, .47f * animal.Look, 0);
        var neck = Around(Shoulder, root, Basis.FromEuler(bend));
        var head = Around(Poll, neck * Poll, Basis.FromEuler(new Vector3(tilt, animal.Look,
            .063f * watch * Mathf.Sin(t * 2))).Scaled(Vector3.One * headScale));
        rig.SetBonePose(3, Around(Shoulder, root, Basis.FromEuler(.54f * bend)));
        rig.SetBonePose(4, neck);
        rig.SetBonePose(Head, head);
        var chin = Poll + new Vector3(0, -.056f, .057f);
        var chewing = .5f + .5f * Mathf.Sin(t * (drinking ? 5.1f : 10.5f) + .7f * Mathf.Sin(t));
        rig.SetBonePose(Jaw, head * Around(chin, chin, new Basis(Vector3.Right, (.016f + .059f * eating) * chewing)));
        var blink = Mathf.SmoothStep(0, 1, 1 - Mathf.Abs((t + .21f * Mathf.Sin(t)) % 4.61f - 2.34f) / .127f);
        var wind = conditions.Wind;
        var facing = Vector2.FromAngle(Mathf.Pi * .5f - animal.Yaw - animal.Look);
        var exposure = Mathf.SmoothStep(1, 11, -wind.Dot(facing));
        var squint = conditions.Sky.Precipitation * (.11f + .23f * exposure);
        for (var i = 0; i < 2; i++)
        {
            var sign = i == 0 ? -1 : 1;
            var ear = Ear(sign);
            var twitch = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * (1.63f + i * .28f) + i * 3.15f)), 32);
            var listening = watch * Mathf.Clamp(bearing - animal.Look, -.84f, .84f);
            var rotation = new Vector3(-.21f * rain - .18f * exposure + .16f * twitch,
                sign * (.16f * Mathf.Sin(t * 2 + i) - .59f * twitch) + .34f * listening,
                sign * (.12f * watch - .22f * eating - .16f * twitch));
            rig.SetBonePose(Ears + i, head * Around(ear, ear, Basis.FromEuler(rotation)));
            var eye = Eye(sign);
            var opening = Mathf.Max(.045f, 1 - .955f * blink - squint);
            rig.SetBonePose(Eyes + i, head * Around(eye, eye, Basis.Identity.Scaled(new Vector3(1, opening, 1))));
        }
    }

    // Four-beat walking gait. Each planted hoof keeps its meadow coordinates on bends.
    // The upper two segments solve in opposite directions at the elbow and stifle.
    private void LegPose(Deer animal, int index, Transform3D trunk, float walk)
    {
        var rig = animal.Rig;
        var front = index < 2;
        var x = index % 2 == 0 ? -.085f : .085f;
        var root = new Vector3(x, front ? .679f : .700f, front ? .284f : -.321f);
        var joint = new Vector3(x, front ? .498f : .467f, front ? .204f : -.202f);
        var ankle = new Vector3(x, front ? .257f : .292f, front ? .269f : -.381f);
        var hoof = new Vector3(x, .033f, front ? .288f : -.347f);
        var phase = (animal.Phase + (.5f - .37f * animal.Sprint) * (index % 2)
            + (front ? 0 : .24f + .236f * animal.Sprint)) % 1;
        var swing = Mathf.Clamp((phase - .63f + .33f * animal.Sprint) / (.37f + .33f * animal.Sprint), 0, 1);
        var lift = Mathf.Sin(Mathf.Pi * swing) * walk;
        if (clock == 0 || !animal.Planted[index].IsFinite())
        {
            // Stagger the resting stance so the two forelegs do not line up in profile.
            var stagger = index switch { 0 => -.037f, 1 => .061f, 2 => -.044f, _ => .036f };
            animal.Planted[index] = animal.Takeoff[index] = rig.Transform * (hoof + stagger * Vector3.Back);
        }
        if (swing == 0) animal.Takeoff[index] = animal.Planted[index];
        else if (walk > 0)
        {
            var ahead = Mathf.Min((1.315f - .165f * animal.Sprint - phase) * Stride * walk * animal.Size * (1 + 1.11f * animal.Sprint) *
                Mathf.SmoothStep(0, .35f, animal.Speed), animal.Position.DistanceTo(animal.Goal));
            var landing = rig.Transform * hoof + Vector3.Back.Rotated(Vector3.Up, animal.Yaw) * ahead;
            animal.Planted[index] = animal.Takeoff[index].Lerp(landing, Mathf.SmoothStep(0, 1, swing));
        }
        var foot = rig.Transform.AffineInverse() * animal.Planted[index];
        foot.X = Mathf.Clamp(foot.X, hoof.X - .056f, hoof.X + .056f);
        foot.Z = Mathf.Clamp(foot.Z, hoof.Z - .22f - .091f * animal.Sprint, hoof.Z + .22f + .091f * animal.Sprint);
        var support = FootSupport.Sample(ground, rig.Transform, foot, .025f, .059f, .026f, conditions.Pack);
        shadows.Place((int)animal.Type * 4 + index, support, .122f, .193f, lift, conditions);
        foot.Y = hoof.Y + support.Height - .004f + (.092f + .062f * animal.Sprint + .028f * conditions.Pack) * lift;
        var reach = foot.Z - hoof.Z;
        var wrist = foot + ankle - hoof;
        wrist.Z -= .27f * reach + (front ? -.065f : .038f) * lift;
        var shoulder = trunk * root;
        shoulder.Z += .26f * reach;
        var span = wrist - shoulder;
        var d = span.Length();
        var top = root.DistanceTo(joint);
        var bottom = joint.DistanceTo(ankle);
        var extension = Mathf.Max(1, (d + .004f) / (top + bottom));
        top *= extension;
        bottom *= extension;
        var along = (top * top - bottom * bottom + d * d) / (2 * d);
        var depth = Mathf.Sqrt(Mathf.Max(0, top * top - along * along));
        var knee = shoulder + along * span.Normalized() + (front ? -depth : depth) * span.Cross(Vector3.Right).Normalized();
        var bone = Legs + index * 4;
        rig.SetBonePose(bone, Segment(root, joint, shoulder, knee));
        rig.SetBonePose(bone + 1, Segment(joint, ankle, knee, wrist));
        rig.SetBonePose(bone + 2, Segment(ankle, hoof, wrist, foot));
        var turn = new Vector3(support.Pitch * (1 - lift) + .47f * lift, 0, support.Roll * (1 - lift));
        rig.SetBonePose(bone + 3, Around(hoof, foot, Basis.FromEuler(turn)));
    }

    private static Transform3D Segment(Vector3 a, Vector3 b, Vector3 start, Vector3 end)
    {
        var axis = (b - a).Normalized();
        var extra = axis * (start.DistanceTo(end) / a.DistanceTo(b) - 1);
        var length = new Basis(Vector3.Right + axis.X * extra, Vector3.Up + axis.Y * extra, Vector3.Back + axis.Z * extra);
        var rotation = new Basis(new Quaternion(axis, (end - start).Normalized()));
        return Around(a, start, rotation * length);
    }

    // Sections are measured in millimetres in the rest pose. Adjacent sections also
    // interpolate skin weights, so a knee or a turning neck keeps a single silhouette.
    private readonly record struct Section(float Y, float Z, float Width, float Depth, float Bone = 0)
    {
        internal Vector4 Shape => new(Y, Z, Width, Depth);
    }

    private readonly record struct Vertex(Vector3 Point, Color Color, int Bone, int Next, float Blend,
        float Spots = 0, float Gloss = 0);

    private sealed class Sculpt(Kind kind)
    {
        private static readonly Color Milk = new("f9e9ce"), Biscuit = new("dfb37e"), Soot = new("39271f"),
            Velvet = new("482d25"), Ink = new("1c1718"), Ebony = new("120f10");
        private readonly Color back = new(kind == Kind.Buck ? "67412c" : "874928");
        private readonly Color flank = new(kind == Kind.Buck ? "9b633c" : kind == Kind.Fawn ? "c8783b" : "b96834");
        private readonly List<Vector3> positions = new(), normals = new();
        private readonly List<Vector2> uv = new(), finish = new();
        private readonly List<Color> colors = new();
        private readonly List<int> bones = new(), indices = new();
        private readonly List<float> weights = new();

        // The moving shoulder, neck and rib cage share one gradient across the brisket.
        private Color Brisket(Vector3 p, Color coat)
        {
            var coverage = Mathf.SmoothStep(.128f, .286f, p.Z) * (1 - Mathf.SmoothStep(.691f, .867f, p.Y));
            var throat = Mathf.SmoothStep(.216f, .43f, p.Z);
            var ruff = flank.Lerp(Biscuit, throat).Lerp(Milk, .61f * throat * throat);
            return coat.Lerp(ruff, coverage);
        }

        internal ArrayMesh Build()
        {
            var spots = kind == Kind.Fawn ? 1f : kind == Kind.Doe ? .30f : .13f;
            Loft(40, 0, 0, 0, Vector3.Up, (p, s) =>
            {
                var coat = flank.Lerp(back, Mathf.SmoothStep(.11f, .98f, s));
                var edge = -p.Z + .024f * s + .013f * Mathf.Sin(p.Y * 34 + 8 * p.X);
                var rump = Mathf.SmoothStep(.427f, .509f, edge) * (1 - Mathf.SmoothStep(.25f, .72f, s));
                var trim = Mathf.SmoothStep(.403f, .467f, edge) * (1 - rump);
                var spine = Mathf.SmoothStep(.85f, 1, s) * (1 - Mathf.SmoothStep(.02f, .2f, p.Z));
                coat = coat.Darkened(.23f * trim + .16f * spine);
                return Brisket(p, coat.Lerp(Milk, Mathf.Max(.93f * rump, Mathf.SmoothStep(.54f, .94f, -s))));
            }, spots,
                new(682, -522, 1, 1), new(682, -501, 74, 94), new(680, -454, 131, 155),
                new(685, -374, 156, 176), new(690, -297, 157, 172), new(694, -200, 144, 157, .31f),
                new(682, -105, 136, 156, .75f), new(659, -18, 146, 176, 1), new(644, 76, 159, 193, 1.36f),
                new(638, 178, 160, 208, 1.72f), new(640, 264, 153, 204, 2), new(646, 332, 133, 181, 2),
                new(657, 390, 92, 133, 2), new(669, 423, 46, 72, 2), new(678, 436, 1, 1, 2));
            Loft(32, 0, 0, 0, new Vector3(0, .54f, -.842f),
                (p, s) => Brisket(p, flank.Lerp(back, Mathf.SmoothStep(.13f, .89f, s))
                    .Lerp(Biscuit, Mathf.SmoothStep(.1f, .81f, -s))
                    .Lerp(Milk, Mathf.SmoothStep(.62f, .91f, -s) * Mathf.SmoothStep(.705f, .955f, p.Y))), 0,
                new(602, 179, 85, 108, 2), new(659, 231, 146, 186, 2), new(724, 279, 144, 183, 2.23f),
                new(795, 320, 127, 164, 2.87f), new(871, 357, 104, 135, 3.32f),
                new(955, 397, 83, 105, 3.91f), new(1025, 449, 72, 87, 4), new(1084, 506, 69, 78, 4.54f),
                new(1112, 541, 67, 74, 4.93f), new(1113, 571, 50, 47, 5));
            Loft(18, Tail, 0, 0, Vector3.Back, (_, s) => back.Lerp(Milk, Mathf.SmoothStep(-.75f, .36f, s)), 0,
                new(783, -424, 12, 13), new(766, -474, 34, 37), new(719, -518, 40, 37),
                new(675, -536, 30, 27), new(639, -542, 2, 2));
            for (var leg = 0; leg < 4; leg++) Leg(leg, spots);
            Face();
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

        private void Leg(int index, float spots)
        {
            var x = index % 2 == 0 ? -85 : 85;
            var front = index < 2;
            var first = Legs + index * 4;
            var parent = front ? 2 : 0;
            Color Hair(Vector3 p, float s)
            {
                var coat = flank.Lerp(Biscuit, 1 - Mathf.SmoothStep(.12f, .53f, p.Y));
                var stocking = Mathf.SmoothStep(.39f, .92f, s) * (1 - Mathf.SmoothStep(.3f, .56f, p.Y));
                coat = coat.Lerp(back, .74f * stocking).Lerp(Soot, 1 - Mathf.SmoothStep(.035f, .13f, p.Y));
                return coat.Lerp(Brisket(p, coat), Mathf.SmoothStep(.393f, .572f, p.Y));
            }
            if (front)
                Loft(22, first, parent, x, Vector3.Back, Hair, spots,
                    new(776, 194, 21, 48, -1), new(704, 242, 69, 108, -.72f), new(636, 256, 72, 109, -.42f),
                    new(570, 228, 61, 86, -.14f), new(508, 207, 48, 65, .38f), new(465, 214, 37, 51, .79f),
                    new(395, 237, 28, 40, 1), new(310, 259, 21, 29, 1), new(258, 268, 24, 32, 1.52f),
                    new(211, 268, 18, 23, 2), new(137, 266, 15, 19, 2), new(94, 258, 19, 23, 2.1f),
                    new(67, 268, 17, 22, 2.43f), new(35, 288, 22, 26, 3));
            else
                Loft(24, first, parent, x, Vector3.Back, Hair, spots,
                    new(803, -337, 26, 61, -1), new(744, -332, 67, 122, -.83f), new(674, -318, 83, 148, -.45f),
                    new(609, -295, 82, 144, -.2f), new(529, -243, 70, 117, .03f), new(472, -224, 57, 92, .41f),
                    new(414, -253, 44, 79, .92f), new(345, -329, 32, 60, 1), new(299, -376, 27, 39, 1.47f),
                    new(268, -383, 23, 29, 1.81f), new(218, -376, 19, 24, 2), new(140, -368, 16, 21, 2),
                    new(92, -374, 21, 25, 2.08f), new(66, -364, 18, 20, 2.48f), new(34, -346, 21, 24, 3));
            var z = front ? 288 : -347;
            for (var side = -1; side <= 1; side += 2)
            {
                Loft(12, first + 3, 0, x + side * 13, Vector3.Back, (p, _) => Soot.Lerp(Ink,
                    1 - Mathf.SmoothStep(.007f, .048f, p.Y)), 0,
                    new(48, z - 5, 7, 15), new(39, z + 2, 12, 28), new(20, z + 11, 13, 39),
                    new(5, z + 17, 12, 42), new(1, z + 18, 8, 35), new(0, z + 18, 1, 1));
            }
        }

        private void Face()
        {
            static float Bell(float x) => Mathf.Exp(-x * x);
            Color Mask(Vector3 p, float s)
            {
                var brows = Bell((p.Z - .096f) / .049f) * Bell((p.Y - .012f) / .033f);
                var tear = Bell((p.Z - .124f) / .028f) * Bell((p.Y + .016f) / .014f);
                var blaze = Mathf.SmoothStep(.5f, .98f, s) * Mathf.SmoothStep(.042f, .17f, p.Z);
                var white = Mathf.SmoothStep(.12f, .242f, p.Z) * Mathf.SmoothStep(-.34f, .31f, -s);
                return flank.Lerp(back, .53f * Mathf.SmoothStep(-.12f, .86f, s)).Lerp(Soot, .52f * blaze)
                    .Lerp(Biscuit, .94f * brows).Lerp(Velvet, .85f * tear).Lerp(Milk, white);
            }
            Loft(40, Head, 0, 0, Vector3.Up, Mask, 0,
                new(10, -62, 1, 1), new(9, -45, 51, 63), new(8, -7, 79, 87), new(6, 28, 89, 99),
                new(1, 57, 91, 98), new(-7, 87, 85, 90), new(-24, 116, 74, 73),
                new(-50, 157, 57, 58), new(-76, 199, 47, 46), new(-93, 237, 44, 35),
                new(-101, 257, 37, 27), new(-104, 272, 18, 14), new(-105, 275, 1, 1));
            Loft(26, Jaw, 0, 0, Vector3.Up, (p, s) =>
                Milk.Lerp(Biscuit, Mathf.SmoothStep(.013f, .122f, .168f - p.Z))
                    .Lerp(Velvet, Mathf.SmoothStep(.05f, .52f, s)), 0,
                new(-53, 10, 37, 24), new(-65, 67, 70, 39), new(-83, 119, 58, 33), new(-106, 165, 44, 24),
                new(-127, 214, 38, 19), new(-132, 248, 33, 15), new(-130, 264, 1, 1));
            Oval(Poll + new Vector3(0, -.093f, .260f), new(.043f, .025f, .022f), Vector3.Back, Head, Ink, .72f);
            for (var i = 0; i < 2; i++)
            {
                var side = i == 0 ? -1 : 1;
                var eye = Eye(side);
                var face = new Vector3(side * .744f, .043f, .667f).Normalized();
                var lid = Eyes + i;
                Oval(eye, new(.032f, .021f, .011f), face, lid, Velvet, .18f);
                Oval(eye + .004f * face, new(.027f, .0179f, .011f), face, lid, Ebony, .94f);
                Oval(eye + .0118f * face, new(.016f, .0138f, .0048f), face, lid, new Color("67432a"), .91f);
                Oval(eye + .0153f * face, new(.0154f, .0074f, .0024f), face, lid, new Color("0b0908"), 1);
                Oval(eye + .0166f * face + new Vector3(0, .0065f, .004f),
                    new(.0035f, .0028f, .0016f), face, lid, new Color("fcf8e9"), 1);
                Oval(Poll + new Vector3(side * .024f, -.092f, .276f), new(.0102f, .006f, .003f),
                    new Vector3(side * .51f, .09f, .85f), Head, Ebony, .22f);
                FacialHair(eye, face, side);
                Pinna(i, side);
                if (kind == Kind.Buck) Antler(side);
            }
        }

        private void FacialHair(Vector3 eye, Vector3 face, int side)
        {
            // Tapered lashes and sensory hairs are part of the same skinned surface as the face.
            void Strand(Vector3 root, Vector3 direction, float radius, Color color)
            {
                var tangent = direction.Normalized();
                var u = tangent.Cross(Vector3.Up).Normalized();
                var v = tangent.Cross(u);
                Patch(5, 3, (angle, t) =>
                {
                    var cross = u * Mathf.Cos(angle) + v * Mathf.Sin(angle);
                    var bend = Vector3.Down * (.14f * direction.Length() * t * t);
                    var point = root + direction * t + bend + cross * (radius * (1 - .93f * t));
                    return new Vertex(point, color, Head, Head, 0, 0, .12f);
                });
            }
            var lateral = Vector3.Up.Cross(face).Normalized();
            for (var k = -3; k <= 3; k++)
            {
                var root = eye + .003f * face + lateral * (.006f * k)
                    + Vector3.Up * (.017f - .00043f * k * k);
                Strand(root, face * .014f + lateral * (.0021f * k) + Vector3.Up * .008f, .00108f, Velvet);
            }
            for (var k = 0; k < 7; k++)
            {
                var root = Poll + new Vector3(side * .038f, -.097f + .003f * (k % 2), .205f + .007f * k);
                var direction = new Vector3(side * (.045f - .002f * k), .007f - .0033f * k, -.018f + .008f * k);
                Strand(root, direction, .00073f, k % 3 == 0 ? Milk : Velvet);
            }
        }

        private void Pinna(int index, int side)
        {
            var basePoint = Ear(side);
            var up = new Vector3(side * .63f, .78f, -.134f).Normalized();
            var across = new Vector3(side * .24f, 0, 1).Cross(up).Normalized();
            var forward = up.Cross(across);
            var inner = new Color("b77a61");
            Patch(28, 23, (angle, t) =>
            {
                var a = Mathf.Cos(angle);
                var b = Mathf.Sin(angle);
                var envelope = .014f + Mathf.Pow(Mathf.Sin(Mathf.Pi * (.074f + .925f * t)), .81f);
                var width = .053f * envelope * (1.13f - .35f * t);
                var fold = Mathf.Exp(-Mathf.Pow((a + side * .46f) * 5, 2)) * Mathf.Sin(Mathf.Pi * t);
                var cup = envelope * (.015f * b + .024f * a * a + .006f * fold);
                var p = basePoint + up * (.202f * t) + across * (width * a) + forward * (cup - .039f * t * t);
                var shade = inner.Darkened(.34f * (1 - t)).Lerp(Biscuit, .54f * fold);
                var lining = shade.Lerp(Milk, Mathf.SmoothStep(.25f, .84f, Mathf.Abs(a)));
                var color = back.Lerp(lining, Mathf.SmoothStep(-.15f, .22f, b));
                color = color.Lerp(Velvet, Mathf.Max(Mathf.SmoothStep(.84f, 1, t), Mathf.SmoothStep(.94f, 1, Mathf.Abs(a))));
                var bone = Ears + index;
                return new Vertex(p, color, bone, bone, 0);
            });
        }

        private void Antler(int side)
        {
            Vector3 Branch(float x, float y, float z)
            {
                var crown = Mathf.SmoothStep(98, 365, y);
                return Poll + .001f * new Vector3(side * (x + 13 * crown), y - 8 * crown * side, z + 12 * crown * side);
            }
            var basePoint = Branch(41, 78, 24);
            var fork = Branch(75, 214, -9);
            var tip = Branch(94, 278, -36);
            Tine(basePoint, Branch(54, 142, 22), fork, .014f, .011f);
            Tine(fork, Branch(86, 246, -23), tip, .011f, .008f);
            Tine(tip, Branch(102, 318, -42), Branch(98, 365, -12), .008f, .0006f);
            Tine(Branch(65, 176, 8), Branch(70, 212, 67), Branch(60, 247, 90), .009f, .0006f);
            Tine(Branch(88, 262, -30), Branch(107, 283, -74), Branch(117, 317, -106), .008f, .0006f);
            Oval(basePoint + .018f * Vector3.Up, new(.021f, .013f, .022f), Vector3.Back, Head, back, .12f);
        }

        private void Tine(Vector3 a, Vector3 b, Vector3 c, float start, float end)
        {
            var horn = new Color("795139");
            Patch(12, 13, (angle, t) =>
            {
                var axis = (b - a).Lerp(c - b, t).Normalized();
                var u = axis.Cross(Vector3.Right).Normalized();
                var v = axis.Cross(u);
                var point = a.Lerp(b, t).Lerp(b.Lerp(c, t), t);
                var radius = Mathf.Lerp(start, end, t) * (1 + .071f * Mathf.Sin(angle * 6 + t));
                var p = point + radius * (u * Mathf.Cos(angle) + v * Mathf.Sin(angle));
                return new Vertex(p, horn.Lerp(Biscuit, Mathf.SmoothStep(.003f, .011f, .012f - radius)), Head, Head, 0, 0, .19f);
            });
        }

        private void Oval(Vector3 center, Vector3 radius, Vector3 facing, int bone, Color color, float gloss)
        {
            var n = facing.Normalized();
            var u = Vector3.Up.Cross(n).Normalized();
            var v = n.Cross(u);
            Patch(20, 12, (angle, t) =>
            {
                var latitude = (t - .5f) * (Mathf.Pi - .002f);
                var rim = u * (radius.X * Mathf.Cos(angle)) + v * (radius.Y * Mathf.Sin(angle));
                var p = center + Mathf.Cos(latitude) * rim + n * (radius.Z * Mathf.Sin(latitude));
                return new Vertex(p, color, bone, bone, 0, 0, gloss);
            });
        }

        private void Loft(int sides, int first, int anchor, float x, Vector3 axis,
            Func<Vector3, float, Color> dye, float spots, params Section[] profile)
        {
            var origin = first is Head or Jaw ? Poll : Vector3.Zero;
            Patch(sides, 4 * (profile.Length - 1), (angle, t) =>
            {
                var k = t * (profile.Length - 1);
                var i = Math.Min((int)k, profile.Length - 2);
                var a = profile[i];
                var b = profile[i + 1];
                var shape = a.Shape.CubicInterpolate(b.Shape, profile[Math.Max(0, i - 1)].Shape,
                    profile[Math.Min(profile.Length - 1, i + 2)].Shape, k - i);
                var offset = first < Legs ? x : x * (1 - .19f * Mathf.SmoothStep(476, 683, shape.X));
                var s = Mathf.Sin(angle);
                var p = .001f * (new Vector3(offset + shape.Z * Mathf.Cos(angle), shape.X, shape.Y) + axis * (shape.W * s));
                var w = Mathf.Lerp(a.Bone, b.Bone, k - i);
                var lo = Mathf.FloorToInt(w);
                var bone = lo < 0 ? anchor : first + lo;
                var weight = w - lo;
                var markings = spots * Mathf.SmoothStep(.52f, .604f, p.Y) * (1 - Mathf.SmoothStep(.748f, .821f, p.Y))
                    * Mathf.SmoothStep(-.455f, -.355f, p.Z) * (1 - Mathf.SmoothStep(.126f, .306f, p.Z));
                return new Vertex(p + origin, dye(p, s), bone, weight == 0 ? bone : first + lo + 1, weight,
                    markings, first >= Legs && p.Y <= .048f ? .34f : 0);
            });
        }

        // Each ring wraps onto itself so its normals are continuous across the seam. Store
        // the coat coordinates in the bind pose to keep the spots attached during motion.
        private void Patch(int sides, int steps, Func<float, float, Vertex> sample)
        {
            var first = positions.Count;
            for (var row = 0; row <= steps; row++)
                for (var col = 0; col < sides; col++)
                {
                    var vertex = sample(Mathf.Tau * col / sides, (float)row / steps);
                    var p = vertex.Point;
                    positions.Add(p);
                    colors.Add(vertex.Color);
                    uv.Add(new Vector2(p.Z + .36f * p.X, p.Y + .17f * p.X));
                    finish.Add(new Vector2(vertex.Spots, vertex.Gloss));
                    bones.Add(vertex.Bone); bones.Add(vertex.Next); bones.Add(0); bones.Add(0);
                    weights.Add(1 - vertex.Blend); weights.Add(vertex.Blend); weights.Add(0); weights.Add(0);
                }
            for (var row = 0; row <= steps; row++)
            {
                var start = first + row * sides;
                for (var col = 0; col < sides; col++)
                {
                    var k = start + col;
                    var next = start + (col + 1) % sides;
                    var around = positions[next] - positions[start + (col + sides - 1) % sides];
                    var along = positions[row < steps ? k + sides : k] - positions[row == 0 ? k : k - sides];
                    normals.Add(around.Cross(along).Normalized());
                    if (row == 0) continue;
                    indices.Add(k - sides); indices.Add(k); indices.Add(next - sides);
                    indices.Add(next - sides); indices.Add(k); indices.Add(next);
                }
            }
        }
    }

    private const string Pelt = """
        shader_type spatial;
        render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
        uniform bool fringe = false;
        uniform float wet = 0.;

        float grain(vec2 cell) {
            vec3 p = fract(cell.xyx * vec3(.1031, .11369, .13787));
            p += dot(p, p.yzx + 19.19);
            return fract((p.x + p.y)*p.z);
        }

        void vertex() {
            if (fringe && UV2.y < .01) {
                VERTEX += .0045 * (1. - .65 * wet) * (NORMAL + vec3(0., -.32, -.23));
            }
        }

        void fragment() {
            float coat = 1. - smoothstep(.01, .16, UV2.y);
            float edge = 1. - clamp(abs(dot(normalize(NORMAL), VIEW)), 0., 1.);
            vec2 lay = vec2(UV.x + .42 * UV.y, UV.y);
            float hair = grain(floor(lay * vec2(265., 540.)));
            float detail = 1. - smoothstep(2.1, 7.7, length(VERTEX));
            if (fringe && (detail < .32 || coat < .85 || edge < .87 - .26 * detail || hair < .68)) discard;
            vec3 base = pow(max(COLOR.rgb, vec3(0.)), vec3(2.2));
            if (UV2.x > .001) {
                vec2 field = UV * vec2(11.2, 15.7);
                field.y += .65 * sin(7.5 * UV.x);
                field.x += .49 * mod(floor(field.y), 2.);
                vec2 cell = floor(field);
                vec2 offset = vec2(grain(cell), grain(cell + 4.7)) - .5;
                vec2 d = (fract(field) - .5 - .28 * offset) * vec2(1.18, 1.);
                float radius = mix(.143, .251, grain(cell + 8.43));
                float spot = 1. - smoothstep(radius - .068, radius + .06, length(d) + .05 * (hair - .5));
                base = mix(base, vec3(.96, .844, .63), spot * UV2.x * (.52 + .48 * grain(cell + 1.3)));
            }
            float tuft = grain(floor(lay * vec2(67., 158.)));
            base *= 1. + coat * (.095 * (tuft - .5) + .18 * detail * (hair - .5));
            ALBEDO = base * (1. - .23 * wet * coat);
            ROUGHNESS = mix(.83 - .28 * wet, .135, UV2.y);
            SPECULAR = mix(.18, .65, UV2.y);
            BACKLIGHT = base * coat * (.04 + .21 * pow(edge, 3.));
            RIM = .14 * coat * edge;
            RIM_TINT = .86;
        }
        """;
}
