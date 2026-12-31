using EarthB.Session;
using Godot;
using static EarthB.Planet.Landscape;

namespace EarthB.Planet;

// Most trees are shared instances. Only the two near species need fine twigs,
// folded individual leaves and a matching fall path down to the terrain.
internal sealed class SeasonalGrove(Node3D parent, Landscape ground)
{
    private enum Kind { Maple, Birch, YoungMaple, YoungBirch, Ridge }
    private readonly record struct Tree(Transform3D Frame, Color Traits);
    private readonly Dictionary<Kind, List<Tree>> stands = new();
    private readonly List<MultiMeshInstance3D> crowns = new();
    private readonly Random random = new(ground.Seed ^ 83331);
    private readonly ShaderMaterial wood = Shader("deciduous_bark");
    private readonly ShaderMaterial leaves = Shader("deciduous");
    private readonly List<(Vector3 Position, float Hue, bool Birch)> sources = new();
    private LeafFall? fall;
    private float previousTime = -1, phase, growth, target;
    private bool summerCanopy;

    public bool Mix(Transform3D tree, bool growing)
    {
        var p = tree.Origin;
        var boreal = ground.Habitat == Biome.Boreal;
        if (p.Y < .59f || random.NextSingle() > (boreal ? .18f : .61f)) return false;
        var silver = boreal || random.NextSingle() < .36f;
        var near = p.X * p.X + p.Z * p.Z < 29 * 29;
        var kind = near ? silver ? Kind.YoungBirch : Kind.YoungMaple : Kind.Ridge;
        Add(tree, kind, growing);
        return true;
    }

    private void Add(Transform3D frame, Kind kind, bool growing)
    {
        if (!stands.TryGetValue(kind, out var group)) stands.Add(kind, group = new());
        var hue = kind switch
        {
            Kind.Maple => .065f,
            Kind.Birch or Kind.YoungBirch => .92f,
            Kind.Ridge when ground.Habitat == Biome.Boreal => .84f,
            _ => random.NextSingle()
        };
        var traits = new Color(hue, random.NextSingle(), random.NextSingle(), growing ? .02f + random.NextSingle() * .72f : 0);
        group.Add(new Tree(frame, traits));
    }

    public void Build()
    {
        // Keep the centre clear for wildlife, the settlement and its access lane.
        var boreal = ground.Habitat == Biome.Boreal;
        Anchor(-6.4f, 5.15f, 1, .27f, boreal ? Kind.Birch : Kind.Maple);
        Anchor(8.8f, 3.6f, 1.09f, -1.72f, Kind.Birch);
        if (!boreal)
        {
            Anchor(-8.4f, -3, .78f, 1.79f, Kind.Birch);
            Anchor(-3.8f, -13, .92f, 2.54f, Kind.YoungMaple);
            Anchor(12.8f, .51f, .96f, 1.75f, Kind.YoungMaple);
        }
        var atlas = LeafAtlas.Create();
        leaves.SetShaderParameter("blade", atlas);
        wood.SetShaderParameter("grain", Atlas("rock_face_03_diff"));
        wood.SetShaderParameter("moss", Atlas("aerial_grass_rock_diff"));
        foreach (var (kind, trees) in stands)
        {
            var silver = kind is Kind.Birch or Kind.YoungBirch || kind == Kind.Ridge && boreal;
            var quality = kind switch { Kind.Maple or Kind.Birch => 2, Kind.Ridge => 0, _ => 1 };
            var tree = new BranchingTree(silver, quality, ground.Seed ^ (int)kind * 271);
            var (limbs, canopy) = tree.Build(wood, leaves);
            Batch(limbs, trees, quality > 0);
            crowns.Add(Batch(canopy, trees, quality > 0));
            if (quality != 2) continue;
            foreach (var individual in trees)
                foreach (var tip in tree.Tips)
                    sources.Add((individual.Frame * tip, individual.Traits.R, silver));
        }
        if (sources.Count > 0) fall = new LeafFall(parent, ground, atlas, sources);

        void Anchor(float x, float z, float size, float yaw, Kind kind)
        {
            var y = ground.Height(x, z);
            if (y < .43f || RoadDistance(x, z) < 1.52f) return;
            var frame = new Transform3D(new Basis(Vector3.Up, yaw).Scaled(Vector3.One * size), new Vector3(x, y - .165f, z));
            Add(frame, kind, false);
        }
    }

    private MultiMeshInstance3D Batch(ArrayMesh mesh, List<Tree> trees, bool shadow)
    {
        var batch = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = mesh,
            InstanceCount = trees.Count
        };
        for (var i = 0; i < trees.Count; i++)
        {
            batch.SetInstanceTransform(i, trees[i].Frame);
            batch.SetInstanceCustomData(i, trees[i].Traits);
        }
        var node = new MultiMeshInstance3D
        {
            Multimesh = batch,
            ExtraCullMargin = .82f,
            CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        };
        parent.AddChild(node);
        return node;
    }

    public void Grow(int forest) => target = Math.Clamp(forest, 0, 100) * .01f;

    // Northern midsummer is day zero. Match the 72-day atmospheric cycle.
    internal static float Phase(int tick, int cell)
    {
        const int year = 72 * Biosphere.TicksPerDay;
        var southern = cell / Biosphere.Width >= Biosphere.Height / 2;
        return Mathf.PosMod((tick % year) / (float)year + (southern ? .5f : 0), 1);
    }

    public void Animate(float elapsed, Vector2 wind, float snow, float wet, int tick, int cell)
    {
        var current = Phase(tick, cell);
        var dt = Math.Clamp(elapsed - previousTime, 0, .17f);
        var jump = previousTime < 0 || elapsed < previousTime || elapsed - previousTime > 2;
        previousTime = elapsed;
        // Interpolate across the year boundary, including time acceleration and pause.
        phase = jump ? current : Mathf.PosMod(Mathf.LerpAngle(phase * Mathf.Tau, current * Mathf.Tau,
            1 - Mathf.Exp(-dt * 10)) / Mathf.Tau, 1);
        growth = jump ? target : Mathf.MoveToward(growth, target, dt * .26f);
        var visible = phase < .41f || phase > .57f;
        if (visible != summerCanopy || jump)
        {
            foreach (var node in crowns) node.Visible = visible;
            summerCanopy = visible;
        }
        Weather(wood);
        if (visible)
        {
            Weather(leaves);
            leaves.SetShaderParameter("season", phase);
        }
        fall?.Animate(elapsed, dt, phase, wind, snow, wet, jump);
        void Weather(ShaderMaterial material)
        {
            material.SetShaderParameter("clock_s", elapsed);
            material.SetShaderParameter("wind_ms", wind);
            material.SetShaderParameter("snow", snow);
            material.SetShaderParameter("wet", wet);
            material.SetShaderParameter("growth", growth);
        }
    }
}
