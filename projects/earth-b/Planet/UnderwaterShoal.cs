using EarthB.Session;
using Godot;
using static Godot.Mathf;

namespace EarthB.Planet;

internal sealed class UnderwaterShoal
{
    private struct Swimmer
    {
        public Vector3 Position, Direction;
        public float Offset, Size, Phase, Tint;
    }

    private readonly MultiMesh batch;
    private readonly bool marine;
    private readonly Swimmer[] school;
    private readonly Vector3[] avoidance;
    private float clock;
    public int Population { get; private set; }

    public UnderwaterShoal(Underwater scene, ShaderMaterial scales, Random rng, UnderwaterReef bed, bool ocean, bool reef)
    {
        marine = ocean;
        school = new Swimmer[reef ? 86 : marine ? 79 : 47];
        avoidance = new Vector3[school.Length];
        batch = scene.Batch(Trout.Mesh(scales), school.Length + 1, true);
        // The remains settle on one flank, partly buried in silt. Coverage and
        // exposed ribs are driven by the local detritus and bacterial indices.
        var side = new Basis(Vector3.Up, -1.21f) * new Basis(Vector3.Forward, Pi * .5f);
        batch.SetInstanceTransform(0, new Transform3D(side.Scaled(Vector3.One * 1.14f), bed.Remains));
        batch.SetInstanceCustomData(0, new Color(0, 0, 0, 0));
        for (var i = 0; i < school.Length; i++)
        {
            var group = i % 3;
            school[i] = new Swimmer
            {
                Offset = rng.NextSingle() * Tau,
                Phase = rng.NextSingle(),
                Size = (group == 0 ? 1.11f : group == 1 ? .63f : .45f) * (.66f + .55f * rng.NextSingle()),
                Tint = (group + rng.NextSingle() * .92f) / 3f
            };
        }
    }

    // Individuals follow the changing tangent of the group route with different
    // delays. A short-range separation force keeps them apart through turns.
    private Vector3 Route(int i, float t, float hunger)
    {
        var group = i % 3;
        ref var fish = ref school[i];
        var rank = i / 3;
        var phase = fish.Offset;
        var step = t * (group == 0 ? .246f : group == 1 ? .32f : .198f);
        var a = step - rank * (group == 0 ? .17f : .114f) + .21f * Sin(phase);
        if (group == 1) a = Pi - a - .55f;
        if (group == 2) a += .79f;
        var bend = Cos(a);
        var radial = Sin(phase * 11) * .43f;
        var x = (3.38f + radial) * Sin(a);
        var z = (1.15f + radial) * bend + (group == 0 ? .04f : group == 1 ? -.41f : -1.11f);
        var y = .99f + .56f * group + .19f * Sin(phase * 4.1f) + .13f * Sin(1.69f * t + phase);
        y -= hunger * .24f * Max(0, Cos(.96f * t + phase));
        return new Vector3(x, y, z + .14f * Sin(phase + t * .74f));
    }

    public void Update(float dt, float flow, FoodWeb web)
    {
        var oxygen = SmoothStep(.03f, .4f, web.Oxygen * .01f);
        var stock = RoundToInt(web.Fish * .01f * school.Length * oxygen);
        var hunger = (1 - web.Plankton * .01f) * oxygen;
        clock += dt * (.42f + .58f * oxygen);
        var count = Math.Min(stock, Population);
        Array.Clear(avoidance);
        for (var i = 0; i < count; i++)
        for (var j = i + 1; j < count; j++)
        {
            var gap = school[i].Position - school[j].Position;
            var distance = gap.LengthSquared();
            var limit = .19f * (school[i].Size + school[j].Size);
            if (distance >= limit * limit || distance <= .000001f) continue;
            var push = gap * (limit / Sqrt(distance) - 1) * .74f;
            avoidance[i] += push;
            avoidance[j] -= push;
        }
        var ease = 1 - Exp(-6 * dt);
        for (var i = 0; i < stock; i++)
        {
            ref var f = ref school[i];
            var target = Route(i, clock, hunger);
            var travel = Route(i, clock + .124f, hunger) - target;
            target += avoidance[i] + Vector3.Up * (.53f * (1 - oxygen));
            var aim = travel + avoidance[i] * .16f;
            // Current runs along +X. Trout turn into it when holding station.
            if (!marine) aim.X -= .037f * flow;
            aim.Y *= .54f;
            var heading = aim.Normalized();
            if (i >= Population)
            {
                f.Position = target;
                f.Direction = heading;
            }
            var previous = f.Direction;
            f.Position = f.Position.Lerp(target, ease);
            f.Direction = f.Direction.Lerp(heading, ease).Normalized();
            var bank = Clamp(previous.Cross(f.Direction).Y * 4.8f, -.28f, .28f);
            var up = Vector3.Up.Rotated(f.Direction, bank);
            var basis = Basis.LookingAt(f.Direction, up).Scaled(Vector3.One * f.Size);
            var speed = .74f + travel.Length() * 10 + flow * .41f;
            f.Phase = PosMod(f.Phase + dt * speed * (.42f + .58f * oxygen) / Sqrt(f.Size), 1);
            batch.SetInstanceTransform(i + 1, new Transform3D(basis, f.Position));
            batch.SetInstanceCustomData(i + 1, new Color(f.Phase, .5f + bank, f.Tint, 1));
        }
        batch.VisibleInstanceCount = stock + 1;
        Population = stock;
    }
}
