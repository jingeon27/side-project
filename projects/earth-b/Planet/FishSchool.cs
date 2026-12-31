using Godot;
using static Godot.Mathf;

namespace EarthB.Planet;

// All positions are in metres relative to the water surface. A leader follows
// a feeding circuit. Its neighbours steer independently and avoid the banks.
internal sealed class FishSchool
{
    internal struct Fish
    {
        public Vector2 Spot, Heading;
        public float Depth, Pitch, Bank, Size, Phase, Pace, Tint;
    }

    private readonly LakeBed bed;
    private readonly Vector2[] homes;
    private readonly int groupSize;
    private readonly Random random;
    private float swim, untilJump = 2.2f, arc, startDepth;
    private int jumper = -1;
    private const float Thrust = 3.96f, Gravity = 9.81f, Flight = 2 * Thrust / Gravity;
    public Fish[] Members { get; }
    public Vector2 Focus => homes.Length > 0 ? homes[0] : new Vector2(-9.4f, 3.4f);
    public Vector4 Departure { get; private set; }
    public Vector4 Landing { get; private set; }
    public bool Leaping => jumper >= 0 && Members[jumper].Depth < 0;
    public Vector3? Prey { get; private set; }
    public int Airborne => jumper;

    public FishSchool(LakeBed bed, Biome biome, int seed, bool polar)
    {
        this.bed = bed;
        random = new Random(seed ^ 0x3865d);
        var points = new List<Vector2>();
        if (!polar && biome != Biome.Savanna)
        {
            var middle = biome == Biome.Alpine ? new Vector2(20, -28) : new Vector2(-12, -10);
            for (var j = 0; j < (biome is Biome.Desert or Biome.Alpine ? 1 : 3); j++)
            {
                var score = float.MaxValue;
                var best = Vector2.Zero;
                var target = middle + new Vector2(0, j == 1 ? 11 : j == 2 ? -11 : 0);
                for (var z = -35; z <= 15; z++)
                for (var x = -35; x <= 35; x++)
                {
                    var p = new Vector2(x, z);
                    var distance = p.DistanceSquaredTo(target);
                    if (distance >= score || bed.At(p) > -1.15f) continue;
                    var open = true;
                    foreach (var other in points)
                        if (other.DistanceSquaredTo(p) < 64) open = false;
                    // Leave space for a turn and a shallow feeding run in any direction.
                    for (var i = 0; open && i < 12; i++)
                        open = bed.At(p + 3.25f * Vector2.FromAngle(i * Tau / 12)) < -.84f;
                    if (!open) continue;
                    score = distance;
                    best = p;
                }
                if (score < float.MaxValue) points.Add(best);
            }
        }
        homes = points.ToArray();
        groupSize = biome switch { Biome.Desert => 5, Biome.Rainforest => 12, Biome.Alpine => 6, _ => 9 };
        Members = new Fish[groupSize * homes.Length];
        for (var i = 0; i < Members.Length; i++)
        {
            var heading = Vector2.FromAngle(i / groupSize * 1.7f + .9f);
            var offset = Vector2.FromAngle(i * 2.4f) * (.35f + (i % groupSize) * .095f);
            Members[i] = new Fish
            {
                Spot = homes[i / groupSize] + offset, Heading = heading, Depth = .21f + .24f * random.NextSingle(),
                Size = (.55f + random.NextSingle() * .53f) * (biome == Biome.Desert ? .67f : 1),
                Pace = .82f + .35f * random.NextSingle(), Phase = random.NextSingle(), Tint = random.NextSingle()
            };
        }
    }

    private static Vector4 Age(Vector4 ring, float dt)
    {
        if (ring.W <= 0) return default;
        ring.Z += dt;
        return ring.Z > 2.3f ? default : ring;
    }

    public void Step(float dt, float activity, float insects, int present, float oxygen)
    {
        if (Members.Length == 0 || dt <= 0) return;
        swim += dt * activity;
        Departure = Age(Departure, dt);
        Landing = Age(Landing, dt);
        if (jumper < 0 && present > 0 && insects > .09f && (untilJump -= dt * (insects + .59f)) <= 0)
            TryLeap(Math.Min(present, groupSize));
        for (var i = 0; i < Members.Length; ++i)
        {
            ref var body = ref Members[i];
            var group = i / groupSize;
            var home = homes[group];
            var turn = swim * .52f + group * 1.7f;
            var circuit = new Vector2(1.75f * Sin(turn), 1.27f * Cos(turn * 1.26f));
            var target = home + circuit + Vector2.FromAngle(2.4f * i + turn * .53f) * (.53f + i % groupSize * .055f);
            var direction = (target - body.Spot).LimitLength(1.3f);
            var spacing = Vector2.Zero;
            var alignment = Vector2.Zero;
            for (var other = group * groupSize; other < (group + 1) * groupSize; ++other)
            {
                if (other == i || other == jumper) continue;
                var delta = body.Spot - Members[other].Spot;
                var distance = delta.LengthSquared();
                if (distance < .21f) spacing += delta * ((.21f - distance) / (.025f + distance));
                if (distance < 1.9f) alignment += Members[other].Heading;
            }
            direction += alignment * .086f + spacing * 1.8f;
            var towardHome = home - body.Spot;
            if (towardHome.LengthSquared() > 8 || bed.At(body.Spot + body.Heading * .84f) > -.95f)
                direction = towardHome;
            var effort = .75f + .17f * Sin(turn * 4 + body.Tint) + .11f * Sin(i + turn);
            var speed = activity * body.Pace * effort;
            if (i == jumper)
            {
                var previous = body.Depth;
                arc += dt;
                speed = 2.65f;
                if (arc < 0)
                {
                    speed = 1.4f;
                    body.Pitch = .9f * SmoothStep(-.23f, 0, arc);
                }
                else
                {
                    body.Depth = startDepth - arc * (Thrust - .5f * Gravity * arc);
                    body.Pitch = Atan2(Thrust - Gravity * arc, speed);
                }
                if (arc >= Thrust / Gravity) Prey = null;
                body.Bank *= .82f;
                if ((previous > 0) != (body.Depth > 0))
                {
                    // Interpolate the exact crossing, even on a slow frame.
                    var crossing = body.Spot + body.Heading * (speed * dt * previous / (previous - body.Depth));
                    if (body.Depth < 0) Departure = new Vector4(crossing.X, crossing.Y, 0, .63f);
                    else Landing = new Vector4(crossing.X, crossing.Y, 0, 1);
                }
                if (arc >= Flight) jumper = -1;
            }
            else
            {
                var angle = direction.LengthSquared() > .001f ? body.Heading.AngleTo(direction) : 0;
                var bound = dt * (2.6f + 1.2f * activity);
                body.Heading = body.Heading.Rotated(Clamp(angle, -bound, bound)).Normalized();
                body.Bank = Lerp(body.Bank, -.39f * Sin(angle), 1 - Exp(-dt * 6));
                var depth = .17f + body.Tint * .22f + .12f * (.5f + .5f * Sin(i + turn * 2)) + .49f * (1 - activity);
                // When oxygen runs low, survivors ventilate near the surface instead of chasing food.
                depth = Lerp(.13f + .07f * body.Tint, depth, SmoothStep(.12f,.47f,oxygen));
                body.Pitch = Lerp(body.Pitch, (body.Depth - depth) * .8f, 1 - Exp(-dt * 8));
                body.Depth = MoveToward(body.Depth, depth, dt * .43f);
            }
            var next = body.Spot + body.Heading * (speed * dt);
            if (bed.At(next) < -.74f) body.Spot = next;
            body.Depth = Min(body.Depth, -bed.At(body.Spot) - .36f);
            body.Phase = PosMod(body.Phase + dt * (.63f + speed * 1.95f / body.Size), 1);
        }
    }

    private void TryLeap(int count)
    {
        // A continuous arc must have clear water under the entire flight and its run-out.
        var start = random.Next(count);
        for (var k = 0; k < count; k++)
        {
            var i = (start + k) % count;
            var fish = Members[i];
            if (fish.Size < .74f && k < count - 1) continue;
            var clear = true;
            for (var step = 1; step <= 16; step++)
                if (bed.At(fish.Spot + fish.Heading * (step * .23f)) > -.97f) { clear = false; break; }
            if (!clear) continue;
            jumper = i;
            startDepth = fish.Depth;
            arc = -.46f;
            var strike = fish.Spot + fish.Heading * (-1.4f * arc + 2.65f * Thrust / Gravity + .26f * fish.Size);
            Prey = new Vector3(strike.X, .5f * Thrust * Thrust / Gravity - startDepth, strike.Y);
            untilJump = 5.7f + random.NextSingle() * 6.6f;
            return;
        }
        untilJump = .6f;
    }
}
