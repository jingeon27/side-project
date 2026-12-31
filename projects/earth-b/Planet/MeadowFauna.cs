using Godot;
using System;

namespace EarthB.Planet;

// Local scenery uses real time, independently of the simulation clock. The dog's rest pose
// uses metres, +Z towards the nose and Y=0 at the pads. All bones are in that same space.
internal partial class MeadowFauna : Node3D
{
    private const int Tail = 5, Limbs = 9, Bones = Limbs + 4 * 4;
    private const float Stride = .60f, HeadSize = 1.20f;
    private static readonly Vector3 Withers = new(0, .508f, .235f), Poll = new(0, .697f, .425f);
    private static readonly Vector3 TailRoot = new(0, .562f, -.306f);
    private Func<float, float, float> elevation = null!;
    private MeadowBirds? birds;
    private Skeleton3D? dog;
    private DogHead head = null!;
    private FootContacts shadows = null!;
    private Material fur = null!;
    private float saturation, lastWet;
    private readonly Vector3[] contacts = new Vector3[4], takeoffs = new Vector3[4];
    private enum Intent { Watch, Investigate, Escort, Drink, Rest, Stalk, Pursue, Withdraw }
    private Intent intent;
    private Vector2 garden, position, goal;
    private Vector2? water;
    private Random dice = null!;
    private HabitatConditions weather;
    private float pause, thirst, speed, noseDown, fatigue, rest, lapping;
    internal Settlers? Companions { get; set; }
    private bool nearby;
    private float noticedAt;
    private float rain, accumulated, clock, phase, yaw, headYaw, headPitch;

    private bool wolf;
    private WildDeer? prey;
    private float predators, grazers, huntDelay, pursuit, gait;
    private float Size => wolf ? 1.257f : 1;
    private float FurLength => wolf ? .019f : .015f;
    internal Vector3? DogPosition => wolf ? null : dog?.GlobalPosition;
    internal Vector3? WolfPosition => wolf ? dog?.GlobalPosition : null;
    internal float WolfHeading => yaw;

    // Keep local movement on its own clock. The cell's food web controls the
    // encounter rate and visible herd size without writing back a second kill.
    internal void PredatorPrey(WildDeer? deer, float predatorIndex, float grazerIndex)
    {
        prey = deer;
        predators = Mathf.Clamp(predatorIndex * .01f, 0, 1);
        grazers = Mathf.Clamp(grazerIndex * .01f, 0, 1);
        deer?.Grazers(grazerIndex);
    }

    internal float DogHeading => yaw;

    internal void Weather(HabitatConditions conditions)
    {
        weather = conditions;
        rain = conditions.Rain;
    }

    public void Populate(Func<float, float, float> ground, Vector3 center, int seed, bool dog = true, bool wolf = false)
    {
        foreach (var node in GetChildren()) node.QueueFree();
        elevation = ground;
        this.dog = null;
        head = null!;
        birds = new MeadowBirds();
        AddChild(birds);
        birds.Build(ground, seed);
        this.wolf = wolf && !dog;
        prey = null;
        predators = grazers = pursuit = gait = 0;
        huntDelay = 5.9f;
        if (!dog && !this.wolf) return;

        var rig = new Skeleton3D { Name = this.wolf ? "Grey wolf" : "Village dog" };
        this.dog = rig;
        shadows = new FootContacts(this, 4);
        AddChild(rig);
        var skin = new Skin();
        for (var i = 0; i < Bones; i++)
        {
            rig.AddBone($"Joint_{i}");
            rig.SetBoneRest(i, Transform3D.Identity);
            skin.AddBind(i, Transform3D.Identity);
        }
        fur = DogCoat.Fur("ffffff", FurLength, this.wolf, skinned: true);
        saturation = lastWet = 0;
        rig.AddChild(new MeshInstance3D
        {
            Mesh = new CoatMesh(this.wolf).Build(fur),
            Skeleton = new NodePath(".."),
            Skin = skin,
            ExtraCullMargin = 1.1f
        });
        head = new DogHead();
        rig.AddChild(head);
        head.Build(this.wolf);
        garden = new Vector2(center.X + 1.4f, center.Z + 3.58f);
        yaw = 1.04f;
        headYaw = -.52f;
        headPitch = -.035f;
        nearby = false;
        noticedAt = -3;
        dice = new Random(seed ^ 9227);
        position = goal = garden + new Vector2(-1, 1.57f);
        if (this.wolf)
        {
            garden = new Vector2(6.7f, 3.19f);
            position = goal = new Vector2(5.28f, 4.38f);
            yaw = -1.12f;
            headYaw = .135f;
        }
        water = this.wolf ? null : MeadowTrail.Bank(ground, .69f);
        pause = 1.71f;
        intent = Intent.Watch;
        thirst = .49f;
        speed = noseDown = fatigue = rest = lapping = 0;
        clock = phase = accumulated = 0;
        Pose(rig, null, 0);
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        accumulated += (float)delta;
        var camera = GetViewport().GetCamera3D();
        if (camera != null && camera.Position.LengthSquared() > 38 * 38 && accumulated < 1f / 24) return;
        var dt = Mathf.Min(.1f, accumulated);
        accumulated = 0;
        birds?.Fly(dt, weather);
        if (dog != null) Pose(dog, camera, dt);
    }

    private static Transform3D Pivot(Vector3 rest, Vector3 target, Basis rotation) =>
        new(rotation, target - rotation * rest);

    private void FindGoal(bool seekCover)
    {
        pause = 1.38f + 2.85f * dice.NextSingle();
        if (seekCover || fatigue > .86f)
        {
            intent = Intent.Rest;
            var spot = Companions?.DogRest ?? garden;
            goal = MeadowTrail.Clear(position, spot, elevation) ? spot : garden;
            pause += 5.4f;
            return;
        }

        if (water is { } shore && thirst >= 1 && weather.Sky.Temperature > 1)
        {
            if (MeadowTrail.Clear(position, shore, elevation))
            {
                goal = shore;
                intent = Intent.Drink;
                pause += 2.2f;
                return;
            }
            goal = new Vector2(-2, 6);
            intent = Intent.Watch;
            return;
        }
        if (Companions?.Carrier(position) is { } person && dice.NextSingle() < .63f &&
            MeadowTrail.Clear(position, person, elevation))
        {
            goal = person;
            intent = Intent.Escort;
            return;
        }

        // Pick up a scent across the wind. In hot weather take shorter excursions.
        intent = dice.NextSingle() < .74f ? Intent.Investigate : Intent.Watch;
        for (var i = 0; i < 6; i++)
        {
            var heading = Vector2.FromAngle(Mathf.Tau * dice.NextSingle());
            var distance = (1.5f + 2.3f * dice.NextSingle()) * (1 - .27f * weather.Heat);
            var point = garden + heading * distance - weather.Wind.LimitLength(5) * .14f;
            if (position.DistanceSquaredTo(point) < 1.7f || !MeadowTrail.Clear(position, point, elevation)) continue;
            goal = point;
            return;
        }
        goal = garden;
    }

    private float Hunt(float dt, bool stopped)
    {
        var target = prey?.Closest(position);
        var danger = weather.Severe || weather.Sky.Temperature < -21;
        var engaged = intent is Intent.Stalk or Intent.Pursue;
        var inRange = predators > .025f && grazers > .04f && !danger && target.HasValue;
        huntDelay -= dt * Mathf.Lerp(.32f, 1.85f, Mathf.SmoothStep(.045f, .52f, predators))
            * (.48f + .94f * Mathf.SmoothStep(.07f, .61f, grazers)) * (1 + .32f * weather.Dusk);
        if (inRange && !engaged && huntDelay <= 0 && fatigue < .8f)
        {
            intent = Intent.Stalk;
            pursuit = pause = 0;
            engaged = true;
        }
        if (engaged && inRange)
        {
            var point = target!.Value;
            var direction = point - position;
            var distance = direction.Length();
            pursuit += dt;
            if (intent == Intent.Stalk && distance < 4.55f)
            {
                intent = Intent.Pursue;
                pursuit = 0;
            }
            // Check the approach on a short cadence. Reuse the last safe waypoint
            // between samples instead of probing the whole glade every frame.
            pause -= dt;
            if (pause <= 0 || stopped)
            {
                pause = .23f;
                var stopShort = direction.Normalized() * 1.35f;
                var intercept = point - stopShort;
                if (MeadowTrail.Clear(position, intercept, elevation)) goal = intercept;
                else if (MeadowTrail.Clear(position, new Vector2(-1, 5.8f), elevation)) goal = new Vector2(-1, 5.8f);
            }
            var chase = intent == Intent.Pursue;
            prey!.Threat(position, chase);
            if (distance > 1.57f && pursuit < (chase ? 3.6f + predators * 1.8f : 8.6f) && fatigue < .95f)
                return (chase ? 2.93f : 1.12f) * Mathf.SmoothStep(1.38f, 2.95f, distance);
        }
        if (engaged || danger && intent != Intent.Rest)
        {
            intent = danger ? Intent.Rest : Intent.Withdraw;
            huntDelay = 14 + 11 * dice.NextSingle();
            goal = MeadowTrail.Clear(position, garden, elevation) ? garden : new Vector2(2.5f, 4.12f);
            pause = 3.8f;
        }
        if (stopped && !danger)
        {
            pause -= dt;
            if (pause <= 0)
            {
                intent = fatigue > .56f ? Intent.Rest : dice.NextSingle() < .46f ? Intent.Watch : Intent.Investigate;
                pause = 2.15f + dice.NextSingle() * 4.2f;
                var patrol = garden + Vector2.FromAngle(dice.NextSingle() * Mathf.Tau) * 2.54f;
                if (intent != Intent.Rest && MeadowTrail.Clear(position, patrol, elevation)) goal = patrol;
            }
        }
        return intent == Intent.Withdraw ? 1.42f : .91f;
    }

    private void Pose(Skeleton3D rig, Camera3D? camera, float dt)
    {
        clock += dt;
        saturation = Mathf.MoveToward(saturation, rain, dt * (rain > saturation ? .4f : .045f));
        if (Mathf.Abs(lastWet - saturation) > .018f || saturation == 0 && lastWet != 0)
        {
            lastWet = saturation;
            DogCoat.Wet(fur, FurLength, saturation);
            head.Wet(saturation);
        }
        var sheltered = weather.Severe || weather.Dusk > .84f || weather.Sky.Temperature < -8;
        var stopped = goal.DistanceSquaredTo(position) < .0031f;
        var resting = intent == Intent.Rest;
        var drinking = stopped && intent == Intent.Drink && Mathf.Cos(yaw + Mathf.Pi / 2) > .96f;
        thirst = Mathf.Clamp(thirst + dt * (drinking ? -.45f : weather.Thirst * (.015f + .009f * speed)), 0, 1.1f);
        fatigue = Mathf.Clamp(fatigue + dt * (resting && stopped ? -.18f : speed * (.026f + .03f * weather.Heat)), 0, 1);
        var greeting = wolf ? 0 : 1 - Mathf.SmoothStep(.68f, 1.39f, clock - noticedAt);
        float pace;
        if (wolf)
        {
            pace = Hunt(dt, stopped) * weather.Traction;
            if (intent is not (Intent.Stalk or Intent.Pursue)) fatigue = Mathf.Max(0, fatigue - .059f * dt);
        }
        else
        {
            if (stopped && !drinking && resting && !sheltered) pause = Mathf.Min(pause, 5.5f);
            if (stopped && (!sheltered || !resting)) pause -= dt;
            if (pause <= 0 || sheltered && !resting) FindGoal(sheltered);
            pace = (intent == Intent.Escort || sheltered ? 1.24f : .78f) * (1 - .75f * greeting) * weather.Traction;
        }
        var lastYaw = yaw;
        var waypoint = wolf && prey != null
            ? prey.Passage(position, goal) : goal;
        var step = MeadowTrail.Approach(ref position, waypoint, ref yaw, ref speed, pace, dt, 2.27f, intent == Intent.Drink);
        if (wolf) prey?.Observe(position, predators > .025f && intent is not (Intent.Stalk or Intent.Pursue));
        var pivot = .22f * Mathf.Abs(Mathf.AngleDifference(lastYaw, yaw));
        gait = wolf ? Mathf.SmoothStep(1.19f, 2.82f, speed) : 0;
        phase = (phase + (step + pivot) / (Stride * Size * (1 + .74f * gait))) % 1;
        var walk = Mathf.SmoothStep(.015f, .64f, Mathf.Max(speed, pivot / Mathf.Max(.001f, dt)));
        rest = Mathf.MoveToward(rest, resting && stopped ? 1 : 0, dt * .94f);
        lapping = Mathf.MoveToward(lapping, drinking ? 1 : 0, dt * 1.7f);
        var tracing = (intent == Intent.Investigate && stopped || drinking) ? 1 : 0;
        noseDown = Mathf.MoveToward(noseDown, tracing * (1 - greeting), dt * 1.62f);
        var sniff = noseDown;
        var alert = (1 - walk) * (1 - sniff) * (1 - rest);
        rig.Transform = new Transform3D(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * Size),
            new Vector3(position.X, elevation(position.X, position.Y) + .055f * weather.Pack, position.Y));

        var stride = Mathf.Tau * phase;
        var sway = walk * Mathf.Sin(stride) + .36f * alert * Mathf.Cos(.87f * clock);
        var rise = (.011f + .022f * gait) * walk * Mathf.Sin(2 * stride);
        var breath = (.004f + .002f * fatigue) * Mathf.Sin(clock * 3.08f + fatigue * 1.8f);
        var fore = Ground(rig, new Vector3(0, 0, .264f)) - .048f * rest;
        fore -= lapping * Mathf.Clamp(fore + rig.Position.Y - .05f, .036f, .17f);
        var rear = Ground(rig, new Vector3(0, 0, -.264f)) - .169f * rest;
        var pitch = -Mathf.Atan2(fore - rear, .528f);
        var hips = new Transform3D(Basis.Identity, new Vector3(-.012f * sway, rear - rise, 0));
        var ribs = Pivot(new Vector3(0, .55f, 0), new Vector3(0, .55f + (fore + rear) * .5f, 0),
            new Basis(Vector3.Right, pitch).Scaled(new Vector3(1 + 2 * breath, 1 + breath, 1)));
        var chest = new Transform3D(Basis.Identity, new Vector3(.012f * sway, fore + rise + breath - sniff * .028f, 0));
        rig.SetBonePose(0, hips);
        rig.SetBonePose(1, ribs);
        rig.SetBonePose(2, chest);
        Look(rig, chest, wolf ? null : camera, sniff, alert, rise, dt);
        for (var i = 0; i < 4; i++)
        {
            var wave = Mathf.Sin(5.4f * clock + 1.7f * Mathf.Sin(clock * .47f) - .29f * i);
            // A raised sickle tail. The plumed tip trails the base when wagging and drops during a sniff.
            var wag = wave * (.18f + .058f * i) * (.36f + .66f * alert + .63f * greeting) * (1 - .75f * rest);
            var rotation = Basis.FromEuler(new Vector3(-.22f * walk - .46f * sniff - .66f * rest + .042f * wave,
                .5f * wag, wag - .12f));
            if (wolf)
            {
                var trail = .144f * Mathf.Sin(2.36f * clock - .38f * i) + .097f * sway;
                rotation = Basis.FromEuler(new Vector3(.082f * walk + .358f * gait - .23f * rest,
                    .28f * trail, trail * (.73f + .19f * i)));
            }
            rig.SetBonePose(Tail + i, Pivot(TailRoot, hips * TailRoot, rotation));
            Leg(rig, i, i < 2 ? chest : hips, walk);
        }
    }

    private float Ground(Skeleton3D rig, Vector3 local)
    {
        var p = rig.Transform * local;
        return (elevation(p.X, p.Z) + .055f * weather.Pack - rig.Position.Y) / Size;
    }

    private void Look(Skeleton3D rig, Transform3D chest, Camera3D? camera, float sniff, float alert, float nod, float dt)
    {
        // Briefly acknowledge the observer, without turning the head backwards when
        // the camera crosses the tail. Ease out before returning to nose-led tracking.
        var targetYaw = .13f * Mathf.Sin(.98f * clock);
        var targetPitch = .035f * Mathf.Sin(2.2f * clock) + .096f * rest;
        if (camera != null)
        {
            var eye = rig.ToLocal(camera.GlobalPosition) - Poll;
            // React once when approached. Separate enter/leave distances avoid repeated
            // glances as the camera hovers around the edge of the dog's personal space.
            var distance = eye.LengthSquared();
            if (!nearby && distance < 4 * 4)
            {
                nearby = true;
                noticedAt = clock;
            }
            else if (distance > 5 * 5) nearby = false;
            var greeting = 1 - Mathf.SmoothStep(2, 2.43f, clock - noticedAt);
            var bearing = Mathf.Atan2(eye.X, eye.Z);
            var moment = (clock + .55f) % 5.72f;
            var glance = Mathf.SmoothStep(0, .48f, moment) * (1 - Mathf.SmoothStep(1.77f, 2.63f, moment));
            var attention = Mathf.Max(.95f * greeting, Mathf.Max(.79f * alert, .82f * glance))
                * (1 - Mathf.SmoothStep(1.8f, 2.7f, Mathf.Abs(bearing))) * (1 - sniff);
            var limit = 1.12f + .23f * greeting;
            targetYaw = Mathf.Lerp(targetYaw, Mathf.Clamp(bearing, -limit, limit), attention);
            var elevationAngle = Mathf.Atan2(eye.Y, new Vector2(eye.X, eye.Z).Length());
            targetPitch = Mathf.Lerp(targetPitch, -Mathf.Clamp(elevationAngle, -.24f, .27f), attention);
        }
        if (wolf && prey?.Closest(position) is { } quarry && intent is Intent.Stalk or Intent.Pursue or Intent.Watch)
        {
            var bearing = Mathf.AngleDifference(yaw, Mathf.Atan2(quarry.X - position.X, quarry.Y - position.Y));
            targetYaw = Mathf.Clamp(bearing, -.91f, .91f);
            targetPitch = .126f + .035f * Mathf.Sin(3.1f * clock);
        }
        var damping = 1 - Mathf.Exp(-5.6f * dt);
        headYaw = Mathf.Lerp(headYaw, targetYaw, damping);
        headPitch = Mathf.Lerp(headPitch, targetPitch, damping);
        var look = headYaw + .17f * sniff * Mathf.Sin(5 * clock);
        var tilt = headPitch + 1.9f * nod + .76f * sniff + .043f * lapping * Mathf.Sin(clock * 22);
        var anchor = chest * Withers;
        var noseFloor = Ground(rig, new Vector3(0, 0, .68f));
        var height = Mathf.Lerp(noseFloor, -rig.Position.Y, lapping) + .073f + .296f * HeadSize * Mathf.Sin(tilt)
            + .009f * Mathf.Sin(16 * clock);
        var reach = Poll - Withers;
        var down = Mathf.Atan2(reach.Y, reach.Z) - Mathf.Asin(Mathf.Clamp((height - anchor.Y) / reach.Length(), -.9f, .9f));
        var low = wolf ? (intent == Intent.Stalk ? .64f : .28f + .22f * gait) * (1 - sniff) : 0;
        var neck = Pivot(Withers, anchor, Basis.FromEuler(new Vector3(sniff * down + nod + low, .41f * look, 0)));
        var turn = Basis.FromEuler(new Vector3(tilt, look, alert * .103f * Mathf.Sin(1.75f * clock)));
        rig.SetBonePose(3, neck);
        rig.SetBonePose(4, Pivot(Poll, neck * Poll, turn));
        var scale = wolf ? new Vector3(1.114f, 1.08f, 1.162f) : Vector3.One * HeadSize;
        head.Transform = new Transform3D(turn.ScaledLocal(scale), neck * Poll);
        var pant = Mathf.Clamp(.86f * weather.Heat + .65f * fatigue, 0, 1) * (1 - sniff);
        if (wolf && intent == Intent.Stalk) pant = 0;
        head.Animate(clock, sniff, alert, pant, lapping, rest, rain);
    }

    // Four-beat walk. Solve elbow/stifle analytically between shoulder/hip and the grounded
    // carpus/hock. The foreleg folds back and the hind leg folds forward.
    private void Leg(Skeleton3D rig, int index, Transform3D trunk, float walk)
    {
        var front = index < 2;
        var x = (index % 2 == 0 ? -1 : 1) * .088f;
        var root = new Vector3(x, .52f, front ? .267f : -.242f);
        var joint = new Vector3(x, .335f, front ? .182f : -.14f);
        var ankle = new Vector3(x, front ? .111f : .172f, front ? .224f : -.329f);
        var paw = new Vector3(x, .044f, front ? .26f : -.301f);
        var cycle = (phase + (index % 2) * .5f + (front ? 0 : .23f + .27f * gait)) % 1;
        var swing = Mathf.Clamp((cycle - .62f + .164f * gait) / (.38f + .164f * gait), 0, 1);
        var lift = Mathf.Sin(Mathf.Pi * swing) * walk;
        var planted = Footfall(rig, index, paw, cycle, swing, walk);
        var support = FootSupport.Sample(elevation, rig.Transform, planted, .033f, .065f, .044f, weather.Pack);
        shadows.Place(index, support, .167f, .211f, lift, weather);
        planted.Y = paw.Y + support.Height - .007f + lift * (.067f + .036f * weather.Pack + .054f * gait);
        var reach = planted.Z - paw.Z;
        var wrist = planted + ankle - paw;
        wrist.Z -= .033f * lift + .057f * reach;
        var shoulder = trunk * root;
        shoulder.Z += (front ? .30f : .16f) * reach;
        var span = wrist - shoulder;
        var length = span.Length();
        var upper = joint.DistanceTo(root);
        var lower = ankle.DistanceTo(joint);
        // Let the shoulder blade travel at full extension. Keeping a little bend avoids a
        // backwards knee snap when the paw lands below the nominal ground plane.
        var stretch = Mathf.Max(1, (length + .003f) / (upper + lower));
        upper *= stretch;
        lower *= stretch;
        var along = (upper * upper - lower * lower + length * length) / (2 * length);
        var bend = Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
        var elbow = shoulder + span.Normalized() * along + span.Cross(Vector3.Right).Normalized() * (front ? -bend : bend);
        var bone = Limbs + 4 * index;
        rig.SetBonePose(bone, Segment(root, joint, shoulder, elbow));
        rig.SetBonePose(bone + 1, Segment(joint, ankle, elbow, wrist));
        rig.SetBonePose(bone + 2, Segment(ankle, paw, wrist, planted));
        var toeRoll = support.Pitch * (1 - lift) + .33f * lift * Mathf.Cos(Mathf.Pi * swing);
        rig.SetBonePose(bone + 3, Pivot(paw, planted, Basis.FromEuler(new Vector3(toeRoll, 0, support.Roll * (1 - lift)))));
    }

    private Vector3 Footfall(Skeleton3D rig, int index, Vector3 paw, float cycle, float swing, float walk)
    {
        // A stance paw stays at the same meadow coordinate even when the animal turns.
        // Limit the last half-stride at the shoreline so the front pads land on dry ground.
        if (clock == 0)
        {
            // Rest with the near forepaw forward and the opposite hip carrying more weight.
            var stagger = index switch { 0 => .047f, 1 => -.031f, 2 => -.041f, _ => .027f };
            contacts[index] = takeoffs[index] = rig.Transform * (paw + stagger * Vector3.Back);
        }
        if (swing == 0) takeoffs[index] = contacts[index];
        else if (walk > 0)
        {
            var ahead = Mathf.Min((1.31f - .082f * gait - cycle) * Stride * walk * Size * (1 + .74f * gait) * Mathf.SmoothStep(0, .45f, speed),
                goal.DistanceTo(position));
            var landing = rig.Transform * paw + Vector3.Back.Rotated(Vector3.Up, yaw) * ahead;
            contacts[index] = takeoffs[index].Lerp(landing, Mathf.SmoothStep(0, 1, swing));
        }
        var local = rig.Transform.AffineInverse() * contacts[index];
        // Bound the first partial stride after stopping to investigate a scent.
        local.X = Mathf.Clamp(local.X, paw.X - .058f, paw.X + .058f);
        local.Z = Mathf.Clamp(local.Z, paw.Z - .222f - .084f * gait, paw.Z + .222f + .084f * gait);
        return local;
    }

    private static Transform3D Segment(Vector3 a, Vector3 b, Vector3 start, Vector3 end)
    {
        var axis = (b - a).Normalized();
        var rotation = new Basis(new Quaternion(axis, (end - start).Normalized()));
        var extension = axis * (start.DistanceTo(end) / a.DistanceTo(b) - 1);
        var length = new Basis(Vector3.Right + axis.X * extension, Vector3.Up + axis.Y * extension,
            Vector3.Back + axis.Z * extension);
        return Pivot(a, start, rotation * length);
    }

    // Cross sections in millimetres. Weight 0.25 means 75% on the current bone and 25%
    // on its neighbour. At the root of a leg, -1 is the attached chest or pelvis.
    private readonly record struct Slice(float Y, float Z, float Width, float Depth, float Weight)
    {
        public Vector4 Shape => new(Y, Z, Width, Depth);
    }

    private sealed class CoatMesh(bool wolf)
    {
        private readonly Color Back = new(wolf ? "464748" : "bd793f"), Side = new(wolf ? "a49a88" : "d59a59"),
            Bib = new(wolf ? "e6ded0" : "f5deb8"), Nape = new(wolf ? "686866" : "ca8846"),
            Feather = new(wolf ? "bfb39d" : "ebbb7d"), Pad = new(wolf ? "302d2c" : "4a3226"),
            Claw = new(wolf ? "5c554d" : "856650");
        private readonly SurfaceTool mesh = new();
        private readonly int[] bones = new int[4];
        private readonly float[] weights = new float[4];
        private int vertices;

        public ArrayMesh Build(Material fur)
        {
            mesh.Begin(Mesh.PrimitiveType.Triangles);
            mesh.SetMaterial(fur);
            // Deep brisket behind the front paws, rising flank, then a muscular croup.
            Loft(36, 0, 0, 0, Vector3.Up, (p, s) =>
            {
                var saddle = Mathf.SmoothStep(-.27f, .87f, s);
                var bib = Mathf.SmoothStep(.21f, .38f, p.Z) * (1 - Mathf.SmoothStep(-.25f, .65f, s));
                var dorsal = Mathf.SmoothStep(.73f, .98f, s) * (1 - Mathf.SmoothStep(.17f, .42f, p.Z));
                var flank = Side.Lerp(Back, saddle).Darkened(.17f * dorsal);
                if (wolf)
                {
                    var axis = .21f * Mathf.Sin(9 * p.Z + 1.5f * s) + .078f * Mathf.Sin(42 * p.Z + 14 * s);
                    var mantle = Mathf.SmoothStep(-.09f, .86f, s + axis);
                    var guard = .16f * Mathf.Sin(83 * p.Z + 12 * s) + .13f * Mathf.Cos(134 * p.Y + 64 * p.Z);
                    flank = Side.Lerp(Back, Mathf.Clamp(mantle + .24f * guard, 0, 1));
                }
                var ruff = .06f * Mathf.Sin(31 * p.Z + 3 * s) + .027f * Mathf.Sin(51 * p.Z);
                return flank.Lerp(Bib, Mathf.Max(bib, Mathf.SmoothStep(.56f, .91f, -s + ruff)));
            },
                new(485, -403, .5f, .5f, 0), new(482, -386, 77, 77, 0), new(481, -348, 124, 124, 0),
                new(485, -279, 151, 152, 0), new(489, -210, 148, 149, .13f), new(497, -151, 129, 135, .46f),
                new(485, -72, 123, 142, .8f), new(470, 18, 145, 166, 1), new(463, 120, 164, 190, 1.44f),
                new(463, 204, 165, 196, 1.92f), new(465, 275, 158, 187, 2), new(471, 340, 139, 165, 2),
                new(482, 391, 101, 120, 2), new(505, 426, 49, 61, 2), new(512, 437, .5f, .5f, 2));

            // A ruff sweeps from the shoulder blades into the occiput. Its wider lower
            // sections bury the moving scapula and curve back underneath the jaw.
            Loft(36, 0, 0, 0, new Vector3(0, .71f, -.704f),
                (_, s) => Nape.Lerp(Side, .42f * (1 - s)).Lerp(Bib, Mathf.SmoothStep(.22f, .82f, -s)),
                new(434, 149, 67, 64, 2), new(482, 193, 143, 156, 2), new(516, 223, 161, 190, 2.13f),
                new(555, 270, 159, 190, 2.46f), new(596, 327, 152, 177, 2.87f), new(633, 368, 143, 150, 3),
                new(678, 409, 129, 127, 3.53f), new(706, 439, 118, 110, 3.9f),
                new(724, 474, 103, 89, 4), new(726, 501, 61, 57, 4));

            if (wolf)
            {
                // A long, low brush follows the hock. Black guard hairs accumulate
                // along its upper ridge and darken the final third of the tip.
                Loft(28, Tail, 0, 0, Vector3.Zero,
                    (p, s) => Feather.Lerp(Back, Mathf.SmoothStep(-.62f, .87f, s))
                        .Lerp(new("353435"), 1 - Mathf.SmoothStep(.106f, .246f, p.Y)),
                    new(562,-290,33,36,0), new(531,-390,54,57,.21f), new(472,-476,65,68,.58f),
                    new(390,-549,73,78,.89f), new(300,-607,78,83,1.36f), new(226,-651,65,72,1.75f),
                    new(171,-696,51,55,2.13f), new(135,-741,30,28,2.54f), new(124,-779,1,1,3));
            }
            else Loft(28, Tail, 0, 0, Vector3.Zero,
                (p, s) => Back.Lerp(Feather, Mathf.SmoothStep(-.63f, .66f, s))
                    .Lerp(Bib, Mathf.Max(Mathf.SmoothStep(.06f, .79f, s), Mathf.SmoothStep(.427f, .62f, p.Y + p.Z))),
                new(536, -269, 33, 31, 0), new(567, -340, 40, 40, .07f), new(603, -398, 44, 49, .38f),
                new(658, -440, 47, 54, .74f), new(727, -447, 51, 61, 1.1f), new(787, -412, 53, 64, 1.48f),
                new(819, -351, 55, 68, 1.84f), new(816, -283, 54, 64, 2.23f), new(787, -226, 44, 57, 2.51f),
                new(747, -189, 22, 30, 2.8f), new(715, -174, .5f, .5f, 3));
            for (var i = 0; i < 4; i++) Limb(i);
            var result = mesh.Commit();
            mesh.Dispose();
            return result;
        }

        private void Limb(int index)
        {
            var x = (index % 2 == 0 ? -88 : 88);
            var bone = Limbs + index * 4;
            var front = index < 2;
            var anchor = front ? 2 : 0;
            Color LegColor(Vector3 p, float s)
            {
                var baseColor = Side.Lerp(Nape, Mathf.SmoothStep(.28f, .56f, p.Y));
                var fringe = Mathf.SmoothStep(.14f, .9f, -s) * (1 - Mathf.SmoothStep(.18f, .45f, p.Y));
                return baseColor.Lerp(Bib, Mathf.Max(fringe, 1 - Mathf.SmoothStep(.07f, .183f, p.Y)));
            }
            if (front)
            {
                Loft(24, bone, anchor, x, Vector3.Back, LegColor,
                    new(586, 192, 28, 44, -1), new(539, 210, 60, 87, -.93f), new(482, 225, 77, 103, -.74f),
                    new(431, 223, 73, 95, -.49f), new(371, 205, 61, 78, -.18f), new(333, 195, 48, 57, .39f),
                    new(292, 196, 41, 51, .84f), new(235, 207, 36, 45, 1), new(171, 218, 29, 34, 1),
                    new(124, 222, 30, 35, 1.32f), new(108, 224, 31, 36, 1.68f), new(84, 234, 28, 31, 2),
                    new(48, 255, 33, 33, 2.8f));
            }
            else
            {
                Loft(24, bone, anchor, x, Vector3.Back, LegColor,
                    new(591, -246, 24, 40, -1), new(553, -248, 55, 89, -.89f), new(503, -241, 72, 118, -.68f),
                    new(447, -226, 77, 121, -.41f), new(395, -207, 72, 114, -.15f), new(344, -181, 63, 96, .39f),
                    new(309, -197, 51, 77, .89f), new(258, -255, 41, 67, 1), new(206, -309, 31, 46, 1.18f),
                    new(176, -329, 30, 38, 1.58f), new(151, -328, 27, 33, 1.92f), new(104, -318, 25, 29, 2),
                    new(71, -311, 27, 29, 2.26f), new(46, -301, 32, 31, 2.86f));
            }
            var z = front ? 260 : -301;
            Loft(20, bone, anchor, x, Vector3.Back, (p, _) => Bib.Lerp(Pad, 1 - Mathf.SmoothStep(.007f, .013f, p.Y)),
                new(76, z - 11, 17, 21, 2.73f), new(61, z - 3, 35, 38, 2.97f), new(42, z + 4, 45, 47, 3),
                new(21, z + 8, 45, 45, 3), new(8, z + 6, 37, 39, 3), new(2, z, .5f, .5f, 3));
            for (var toe = 0; toe < 4; toe++)
            {
                var middle = toe is 1 or 2;
                var at = x + (toe - 1.5f) * 20.2f;
                var tip = z + (middle ? 55 : 46);
                Loft(12, bone, anchor, at, Vector3.Back, (p, _) => Bib.Lerp(Pad, 1 - Mathf.SmoothStep(.006f, .012f, p.Y)),
                    new(46, tip - 17, 1, 1, 3), new(36, tip - 13, 10, 18, 3),
                    new(20, tip - 9, 12, 20, 3), new(7, tip - 9, 10, 16, 3), new(2, tip - 11, 1, 1, 3));
                Loft(8, bone, anchor, at, Vector3.Up, (_, _) => Claw,
                    new(21, tip + 4, 5, 6, 3), new(17, tip + 10, 4, 5, 3), new(11, tip + 15, .4f, .4f, 3));
            }
        }

        // Sample smooth longitudinal curves, then differentiate the surface in both directions.
        // Shared indices across the circular seam keep the highlights continuous as the joints flex.
        private void Loft(int sides, int first, int anchor, float x, Vector3 axis,
            Func<Vector3, float, Color> pigment, params Slice[] profile)
        {
            const int steps = 4;
            var rows = (profile.Length - 1) * steps + 1;
            var points = new Vector3[rows * sides];
            var influence = new float[rows];
            for (var row = 0; row < rows; row++)
            {
                var i = Math.Min(profile.Length - 2, row / steps);
                var t = (float)row / steps - i;
                var a = profile[i];
                var b = profile[i + 1];
                var pre = profile[Math.Max(0, i - 1)].Shape;
                var post = profile[Math.Min(i + 2, profile.Length - 1)].Shape;
                var s = a.Shape.CubicInterpolate(b.Shape, pre, post, t);
                var vertical = axis;
                if (axis == Vector3.Zero)
                {
                    var tangent = (b.Shape - pre).Lerp(post - a.Shape, t);
                    vertical = new Vector3(0, tangent.Y, -tangent.X).Normalized();
                }
                influence[row] = Mathf.Lerp(a.Weight, b.Weight, t);
                var offset = first < Limbs ? x : x * (1 - .22f * Mathf.SmoothStep(315, 495, s.X));
                // The curled tail rests to one side of the spine rather than forming a flat ring.
                if (!wolf && first == Tail) offset += 83 * Mathf.SmoothStep(.35f, 2.8f, influence[row]);
                for (var j = 0; j < sides; j++)
                {
                    var angle = Mathf.Tau * j / sides;
                    var position = new Vector3(offset + s.Z * Mathf.Cos(angle), s.X, s.Y) + vertical * (s.W * Mathf.Sin(angle));
                    if (wolf && first == 0 && axis != Vector3.Up)
                    {
                        // Thicker hackles taper into the lower jaw.
                        var mane = Mathf.SmoothStep(340, 538, s.X) * (1 - Mathf.SmoothStep(603, 740, s.X));
                        var tuft = .76f + .12f * Mathf.Sin(11 * angle + row) + .12f * Mathf.Sin(4 * angle + row * .5f);
                        position += (Vector3.Right * Mathf.Cos(angle) + vertical * Mathf.Sin(angle))
                            * (27 * mane * tuft);
                    }
                    if (first == Tail)
                    {
                        var tuft = .003f * Mathf.Sin(13 * angle + row * .62f) + .002f * Mathf.Cos(7 * angle - row * .39f);
                        position += (Vector3.Right * Mathf.Cos(angle) + vertical * Mathf.Sin(angle)) *
                            (tuft * 1000 * Mathf.SmoothStep(2, 26, s.Z));
                    }
                    points[row * sides + j] = .001f * position;
                }
            }
            for (var row = 0; row < rows; row++)
            {
                var lower = Mathf.FloorToInt(influence[row]);
                var blend = influence[row] - lower;
                bones[0] = lower < 0 ? anchor : first + lower;
                bones[1] = blend > 0 ? first + lower + 1 : bones[0];
                weights[0] = 1 - blend;
                weights[1] = blend;
                for (var j = 0; j < sides; j++)
                {
                    var k = row * sides + j;
                    var next = row * sides + (j + 1) % sides;
                    var around = points[next] - points[row * sides + (j + sides - 1) % sides];
                    var along = points[row == rows - 1 ? k : k + sides] - points[row == 0 ? k : k - sides];
                    mesh.SetNormal(around.Cross(along).Normalized());
                    var tint = pigment(points[k], Mathf.Sin(Mathf.Tau * j / sides));
                    // The coat shader uses vertex alpha to shorten the hair near the toes.
                    if (first >= Limbs) tint.A = .13f + .87f * Mathf.SmoothStep(.047f, .197f, points[k].Y);
                    mesh.SetColor(tint);
                    // Sample the coat in the bind pose so the fine underfur stays
                    // anchored to the haunch as the legs extend through a stride.
                    mesh.SetUV(new Vector2(points[k].X, points[k].Y));
                    mesh.SetUV2(new Vector2(points[k].Z, 0));
                    mesh.SetBones(bones);
                    mesh.SetWeights(weights);
                    mesh.AddVertex(points[k]);
                    if (row == 0) continue;
                    var here = vertices + k;
                    var there = vertices + next;
                    mesh.AddIndex(here - sides); mesh.AddIndex(here); mesh.AddIndex(there - sides);
                    mesh.AddIndex(there - sides); mesh.AddIndex(here); mesh.AddIndex(there);
                }
            }
            vertices += points.Length;
        }
    }
}
