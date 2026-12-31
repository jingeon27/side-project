using Godot;

namespace EarthB.Planet;

internal partial class ElephantHerd
{
    private static Transform3D PoseAt(Vector3 pivot, Vector3 target, Basis basis) => new(basis, target - basis * pivot);

    private void Pose(Elephant animal, float dt)
    {
        var rig = animal.Rig;
        var p = animal.Position;
        var t = clock * (animal.Young ? 1.26f : 1) + 8 * animal.Variation;
        var beat = animal.Phase * Mathf.Tau;
        var stride = animal.Walking;
        var scale = animal.Scale;
        var forward = Forward(animal.Yaw);
        var side = forward.Orthogonal();
        float Ground(Vector2 point) => ground(point.X, point.Y);
        var front = Ground(p + forward * scale);
        var back = Ground(p - forward * scale);
        var crossSlope = Ground(p + .456f * scale * side) - Ground(p - .456f * scale * side);
        var pitch = Mathf.Clamp(Mathf.Atan2(back - front, 2 * scale), -.38f, .38f);
        var roll = Mathf.Clamp(Mathf.Atan2(crossSlope, .912f * scale), -.21f, .21f);
        rig.Transform = new Transform3D(new Basis(Vector3.Up, animal.Yaw).Scaled(Vector3.One * scale),
            new Vector3(p.X, .5f * (front + back), p.Y));

        // A reach, suction or pinch, lift to the mouth, then a brief chewing interval.
        var drink = animal.Arrived && activity == Activity.Water;
        var feed = animal.Arrived && activity == Activity.Browse;
        animal.FeedingTime = drink || feed ? animal.FeedingTime + dt : 0;
        var period = drink ? 5.45f : animal.Young ? 4.65f : 5.73f;
        var phase = (animal.FeedingTime / period) % 1;
        var lower = Mathf.SmoothStep(0, .167f, phase) * (1 - Mathf.SmoothStep(.46f, .737f, phase));
        var raise = Mathf.SmoothStep(.46f, .737f, phase) * (1 - Mathf.SmoothStep(.817f, .999f, phase));
        animal.Reach = Mathf.MoveToward(animal.Reach, lower, dt * 1.54f);
        animal.Carry = Mathf.MoveToward(animal.Carry, raise, dt * 1.55f);
        animal.Sip = Mathf.MoveToward(animal.Sip, drink ? 1 : 0, dt * 1.1f);
        var scent = Mathf.SmoothStep(.52f, .984f, Mathf.Sin(t * .749f) * Mathf.Cos(t * .296f));
        animal.Sniff = Mathf.MoveToward(animal.Sniff, drink || feed || conditions.Severe ? 0 : scent, dt * .84f);
        var rest = activity == Activity.Rest ? .59f : 0;
        var bob = .013f * Mathf.Sin(t * 1.67f) + .034f * stride * Mathf.Sin(2 * beat - 1.06f);
        var sway = stride * Mathf.Sin(beat + .34f);
        var pivot = new Vector3(0, 1.42f, 0);
        var trunkBasis = Basis.FromEuler(new Vector3(.91f * pitch + .015f * stride * Mathf.Cos(2 * beat), .036f * sway,
            .67f * roll - .045f * sway));
        var offset = new Vector3(.062f * sway, bob + .053f * conditions.Pack - .042f * animal.Reach, 0);
        var body = PoseAt(pivot, pivot + offset, trunkBasis);
        rig.SetBonePose(Body, body);
        for (var i = 0; i < 4; i++) LimbPose(animal, i, body);

        var tip = .149f * animal.Reach + .061f * rest - .154f * animal.Carry - .25f * animal.Sniff;
        var neck = new Vector3(tip + .026f * Mathf.Cos(t * 1.04f) - .032f * stride * Mathf.Sin(beat * 2),
            animal.Look * (1 - .92f * animal.Reach) + .027f * Mathf.Sin(t * 1.68f),
            -.33f * roll + .036f * Mathf.Sin(t * .97f));
        var head = body * PoseAt(Poll, Poll, Basis.FromEuler(neck));
        rig.SetBonePose(Head, head);
        var jaw = new Vector3(0, 1.718f, 1.43f);
        var chew = .024f + .178f * animal.Carry + (feed ? .062f : .009f) * (.5f + .5f * Mathf.Sin(t * 6.4f));
        rig.SetBonePose(Jaw, head * PoseAt(jaw, jaw, new Basis(Vector3.Right, chew)));
        FacePose(animal, head, dt, t);
        NosePose(animal, head, t);
        CarryPose(animal, phase, drink, feed, dt);
        var tail = new Vector3(0, 2.176f, -1.597f);
        var flick = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 1.67f)), 6);
        var swish = .21f * Mathf.Sin(t * 1.411f) - .26f * sway + .39f * flick;
        var root = body * PoseAt(tail, tail, Basis.FromEuler(new Vector3(.041f + .17f * flick, 0, swish)));
        rig.SetBonePose(Tail, root);
        var joint = new Vector3(0, 1.293f, -1.806f);
        var follow = Basis.FromEuler(new Vector3(.042f + .117f * flick, 0, .24f * Mathf.Sin(t * 2.29f - .72f) + .53f * flick));
        rig.SetBonePose(Tail + 1, root * PoseAt(joint, joint, follow));
    }

    // A pinched tuft turns with the tip until it reaches the lip. Drops separate
    // from the trunk during the lift and continue falling in meadow coordinates.
    private void CarryPose(Elephant animal, float phase, bool drink, bool feed, float dt)
    {
        var end = animal.Nose[Links];
        var rig = animal.Rig;
        var tip = rig.GetBonePose(Trunk + Links);
        var amount = feed ? Mathf.SmoothStep(.376f, .485f, phase) * (1 - Mathf.SmoothStep(.73f, .808f, phase)) : 0;
        var hidden = new Transform3D(Basis.Identity.Scaled(Vector3.One * .001f), Vector3.Up * 1.68f);
        rig.SetBonePose(Bundle, amount > .01f ? new Transform3D(tip.Basis.Scaled(Vector3.One * amount),
            end - tip.Basis.Y * .063f) : hidden);
        for (var i = 0; i < Drops; i++)
        {
            var release = .525f + i * .036f;
            if (drink && phase >= release && phase - dt / 5.45f < release)
            {
                var side = .037f * Mathf.Sin(3.76f * i);
                animal.Drips[i] = rig.Transform * (end - tip.Basis.Y * .065f + tip.Basis.X * side);
                animal.FallTime[i] = .001f;
            }
            var drop = hidden;
            if (animal.FallTime[i] > 0)
            {
                var age = animal.FallTime[i] += dt;
                var p = animal.Drips[i] + new Vector3(.14f * Mathf.Sin(5 * i) * age,
                    -.13f * age - 4.905f * age * age, -.12f * age);
                if (p.Y < Mathf.Max(ground(p.X, p.Z), water?.Invoke() ?? 0) || age > .78f)
                    animal.FallTime[i] = 0;
                else
                    drop = new Transform3D(Basis.Identity.Scaled(new Vector3(.81f, 1 + 2 * age, .81f)), rig.Transform.AffineInverse() * p);
            }
            rig.SetBonePose(Bundle + i + 1, drop);
        }
    }

    private void FacePose(Elephant animal, Transform3D head, float dt, float t)
    {
        var facing = Forward(animal.Yaw + animal.Look);
        var wind = Mathf.Clamp(-conditions.Wind.Dot(facing) / 15, -.45f, 1);
        var blink = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 1.52f + .39f * Mathf.Sin(t))), 182);
        var opening = Mathf.Max(.045f, 1 - .963f * blink - .27f * conditions.Sky.Precipitation);
        animal.Fan += dt * (1.55f + 2.13f * conditions.Heat) * (animal.Young ? 1.25f : 1);
        var amplitude = .098f + .21f * conditions.Heat + .19f * Mathf.Pow(Mathf.Max(0, Mathf.Cos(t * .88f)), 6);
        for (var i = 0; i < 2; i++)
        {
            var sign = i == 0 ? -1 : 1;
            var eye = EyeCenter(sign);
            var eyelid = Basis.Identity.Scaled(new Vector3(1, opening, 1));
            animal.Rig.SetBonePose(Eyes + i, head * PoseAt(eye, eye, eyelid));
            var pivot = EarRoot(sign);
            var cycle = animal.Fan + sign * .21f;
            var swing = amplitude * Mathf.Sin(cycle) + .123f * wind + .135f * conditions.Rain;
            var yaw = Mathf.Clamp(swing + .075f * animal.Reach, -.37f, .32f);
            var root = head * PoseAt(pivot, pivot, Basis.FromEuler(new Vector3(.043f * Mathf.Cos(cycle),
                sign * yaw, sign * (.085f * Mathf.Sin(cycle) - .082f * conditions.Rain))));
            animal.Rig.SetBonePose(Ears + i * 2, root);
            var edge = new Vector3(sign * .893f, 2.187f, 1.169f);
            var delayed = .55f * amplitude * Mathf.Sin(cycle - .91f) + .04f * Mathf.Sin(3.8f * t + i);
            animal.Rig.SetBonePose(Ears + i * 2 + 1, root * PoseAt(edge, edge, new Basis(Vector3.Up, sign * delayed)));
        }
    }

    // The upper trunk is muscular, the tip flexible. A cubic guide gives each gesture
    // its shape. A length-constrained chain then reaches the changing surface without
    // stretching the ridges, even on a sloped bank. The two terminal lobes follow it.
    private void NosePose(Elephant animal, Transform3D head, float t)
    {
        var reach = animal.Reach;
        var carry = animal.Carry;
        var sniff = animal.Sniff;
        var sway = .17f * Mathf.Sin(t * 1.49f) + .273f * animal.Walking * Mathf.Sin(animal.Phase * Mathf.Tau - .71f);
        var path = animal.Nose;
        var a = head * RestNose(0);
        var b = head * new Vector3(.15f * sway, 1.736f, 2.249f);
        var c = head * new Vector3(sway, .286f, 2.37f + .27f * Mathf.Sin(t * 1.29f));
        var d = head * new Vector3(1.26f * sway, .344f + .112f * Mathf.Sin(t * 1.54f), 1.87f + .341f * Mathf.Sin(t));
        c.Z = Mathf.Max(c.Z, d.Z + .38f);
        b = b.Lerp(head * new Vector3(.14f * sway, .792f, 3.571f), sniff);
        c = c.Lerp(head * new Vector3(sway + .43f, .327f, 2.775f), sniff);
        d = d.Lerp(head * new Vector3(sway + .85f, 1.439f, 2.429f), sniff);
        var surface = water?.Invoke() ?? 0;
        var scale = animal.Scale;
        var rig = animal.Rig.Transform;
        float Height(Vector3 p)
        {
            var world = rig * p;
            return (ground(world.X, world.Z) - rig.Origin.Y + .055f * conditions.Pack) / scale;
        }
        var sweep = Mathf.Lerp(.38f * Mathf.Sin(t * 1.72f), .076f * Mathf.Sin(t * 2), animal.Sip);
        var contact = new Vector3(sweep, 0, 2.682f + .106f * Mathf.Sin(t * 1.37f));
        var floor = Height(contact);
        var waterline = (surface - rig.Origin.Y) / scale;
        contact.Y = Mathf.Lerp(floor + .066f, Mathf.Max(floor + .019f, waterline - .021f), animal.Sip);
        b = b.Lerp(a + new Vector3(.022f, -.826f, .301f), reach);
        c = c.Lerp(contact + new Vector3(-.056f, .546f, .112f), reach);
        d = d.Lerp(contact, reach);
        b = b.Lerp(head * new Vector3(.024f, .67f, 2.967f), carry);
        c = c.Lerp(head * new Vector3(-.032f, .294f, 2.046f), carry);
        d = d.Lerp(head * new Vector3(0, 1.582f, 1.827f), carry);
        c.Z += .38f * Mathf.Sin(carry * Mathf.Pi);
        d.Y = Mathf.Max(d.Y, Height(d) + .066f - .056f * animal.Sip);
        Bend(path, a, b, c, d);
        for (var i = 9; i <= Links; i++)
        {
            var clearance = i == Links ? .065f - .051f * animal.Sip : .091f;
            path[i].Y = Mathf.Max(path[i].Y, Height(path[i]) + clearance);
        }
        // Preserve the tip contact but distribute a tight curl across the last
        // flexible links. This matters when the animal raises the tip off a steep bank.
        for (var pass = 0; pass < 3; pass++)
            for (var i = Links - 1; i >= 12; i--)
            {
                var before = path[i - 1].DirectionTo(path[i]);
                var after = path[i].DirectionTo(path[i + 1]);
                var bend = 1 - Mathf.SmoothStep(.41f, .89f, before.Dot(after));
                if (bend > 0) path[i] = path[i].Lerp((path[i - 1] + path[i + 1]) * .5f, .59f * bend);
            }
        var right = head.Basis.X;
        for (var i = 0; i <= Links; i++)
        {
            var up = path[Math.Min(i + 1, Links)].DirectionTo(path[Math.Max(0, i - 1)]);
            var forward = right.Cross(up).Normalized();
            right = up.Cross(forward).Normalized();
            var rotation = new Basis(right, up, forward);
            animal.Rig.SetBonePose(Trunk + i, PoseAt(RestNose(i), path[i], rotation));
        }
    }

    // Distribute slack over the whole curve, then sample at equal arc lengths.
    // Adjusting individual links when the tip curls can fold the last joint back
    // through its neighbour and flip the two nostrils in a single frame.
    private static void Bend(Vector3[] path, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        const float length = Link * Links;
        var straightB = a.Lerp(d, .333333f);
        var straightC = a.Lerp(d, .666667f);
        var lo = 0f;
        var hi = 3.56f;
        var controlB = b;
        var controlC = c;
        for (var pass = 0; pass < 10; pass++)
        {
            var k = (lo + hi) * .5f;
            controlB = straightB.Lerp(b, k);
            controlC = straightC.Lerp(c, k);
            var arc = 0f;
            var last = a;
            for (var i = 1; i <= 20; i++)
            {
                var next = a.BezierInterpolate(controlB, controlC, d, i / 20f);
                arc += last.DistanceTo(next);
                last = next;
            }
            if (arc > length) hi = k;
            else lo = k;
        }

        const int samples = 72;
        Span<float> distance = stackalloc float[samples + 1];
        var previous = a;
        distance[0] = 0;
        for (var i = 1; i <= samples; i++)
        {
            var p = a.BezierInterpolate(controlB, controlC, d, i / (float)samples);
            distance[i] = distance[i - 1] + previous.DistanceTo(p);
            previous = p;
        }
        path[0] = a;
        var step = 1;
        for (var i = 1; i < Links; i++)
        {
            var target = distance[samples] * i / Links;
            while (step < samples && distance[step] < target) step++;
            var t = (step - 1 + Mathf.InverseLerp(distance[step - 1], distance[step], target)) / samples;
            path[i] = a.BezierInterpolate(controlB, controlC, d, t);
        }
        path[Links] = d;
    }

    // A lateral-sequence four-beat walk. Stance anchors are held in meadow coordinates,
    // while the next landing follows the arc of the turn. Each foot gets a separate
    // support plane and a two-segment solve, with the elbow and stifle bending oppositely.
    private void LimbPose(Elephant animal, int i, Transform3D body)
    {
        var rig = animal.Rig;
        var front = i < 2;
        var root = LegRoot(i);
        var joint = new Vector3(root.X, .848f, front ? .783f : -.83f);
        var foot = Foot(i);
        var ankle = foot + new Vector3(0, .193f, -.019f);
        var phase = (animal.Phase + .5f * (i % 2) + (front ? 0 : .22f)) % 1;
        var swing = Mathf.Clamp((phase - .639f) / .361f, 0, 1);
        var lift = Mathf.Sin(Mathf.Pi * swing) * animal.Walking;
        if (clock == 0)
        {
            var stagger = i switch { 0 => -.146f, 1 => .178f, 2 => -.142f, _ => .129f };
            animal.Planted[i] = animal.Takeoff[i] = rig.Transform * (foot + Vector3.Back * stagger);
        }
        if (swing == 0) animal.Takeoff[i] = animal.Planted[i];
        else if (animal.Walking > 0)
        {
            var ahead = Mathf.Min((1.32f - phase) * Stride * animal.Scale * Mathf.SmoothStep(0, .77f, animal.Speed),
                animal.Position.DistanceTo(animal.Goal));
            var landing = rig.Transform * foot + Vector3.Back.Rotated(Vector3.Up, animal.Yaw) * ahead;
            animal.Planted[i] = animal.Takeoff[i].Lerp(landing, Mathf.SmoothStep(0, 1, swing));
        }
        var target = rig.Transform.AffineInverse() * animal.Planted[i];
        target.X = Mathf.Clamp(target.X, foot.X - .183f, foot.X + .183f);
        target.Z = Mathf.Clamp(target.Z, foot.Z - .544f, foot.Z + .544f);
        var support = FootSupport.Sample(ground, rig.Transform, target, .17f, .21f, .145f, conditions.Pack);
        shadows.Place((animal.Young ? 4 : 0) + i, support, .535f, .692f, lift, conditions);
        target.Y = foot.Y + support.Height - .007f + (.153f + .034f * conditions.Pack) * lift;
        var turn = new Vector3(support.Pitch * (1 - lift) + .27f * lift, 0, support.Roll * (1 - lift));
        var pad = PoseAt(foot, target, Basis.FromEuler(turn));
        var wrist = pad * ankle;
        var shoulder = body * root;
        shoulder.Z += .33f * (target.Z - foot.Z);
        var span = wrist - shoulder;
        var length = span.Length();
        var upper = root.DistanceTo(joint);
        var lower = joint.DistanceTo(ankle);
        var extension = Mathf.Max(1, (length + .003f) / (upper + lower));
        upper *= extension;
        lower *= extension;
        var along = (upper * upper - lower * lower + length * length) / (2 * length);
        var depth = Mathf.Sqrt(Mathf.Max(0, upper * upper - along * along));
        var knee = shoulder + along * span.Normalized() + (front ? -depth : depth) * span.Cross(Vector3.Right).Normalized();
        var first = Legs + i * 3;
        rig.SetBonePose(first, Segment(root, joint, shoulder, knee));
        rig.SetBonePose(first + 1, Segment(joint, ankle, knee, wrist));
        rig.SetBonePose(first + 2, pad);
    }

    private static Transform3D Segment(Vector3 a, Vector3 b, Vector3 start, Vector3 end)
    {
        var axis = a.DirectionTo(b);
        var extra = axis * (start.DistanceTo(end) / a.DistanceTo(b) - 1);
        var length = new Basis(Vector3.Right + axis.X * extra, Vector3.Up + axis.Y * extra, Vector3.Back + axis.Z * extra);
        var rotation = new Basis(new Quaternion(axis, start.DirectionTo(end)));
        return PoseAt(a, start, rotation * length);
    }
}
