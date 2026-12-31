using Godot;

namespace EarthB.Planet;

// Only the nearest trees shed individually simulated leaves. The year's carpet is
// generated from the same crown positions, even when joining a world in autumn.
internal sealed class LeafFall
{
    private const int Limit = 86;
    private readonly MultiMesh drifting;
    private readonly MultiMeshInstance3D carpet;
    private readonly ShaderMaterial material = Landscape.Shader("leaf_fall");
    private readonly Landscape ground;
    private readonly Random random;
    private readonly IReadOnlyList<(Vector3 Position, float Hue, bool Birch)> origins;
    private readonly Flight[] leaves = new Flight[Limit];
    private int count;
    private float due;
    private float R(float a, float b) => Mathf.Lerp(a, b, random.NextSingle());
    private struct Flight
    {
        public Vector3 Point, Velocity;
        public float Size, Age, Phase, Spin;
        public Color Paint;
    }

    public LeafFall(Node3D root, Landscape surface, Texture2D atlas, IReadOnlyList<(Vector3 Position, float Hue, bool Birch)> tips)
    {
        origins = tips;
        ground = surface;
        random = new Random(surface.Seed ^ 72495);
        material.SetShaderParameter("blade", atlas);
        var mesh = FoldedBlade();
        var floor = new List<(Transform3D Frame, Color Traits)>();
        for (var i = 0; i < tips.Count * 4; i++)
        {
            var source = origins[random.Next(origins.Count)];
            var extent = R(.05f, 2.8f);
            var offset = new Vector3(R(-1, 1), 0, R(-1, 1)) * extent;
            var point = source.Position + offset;
            var y = surface.Height(point.X, point.Z);
            if (y < .28f || Landscape.Clearing(point.X, point.Z) < 11) continue;
            var slopeX = surface.Height(point.X + .12f, point.Z) - surface.Height(point.X - .12f, point.Z);
            var slopeZ = surface.Height(point.X, point.Z + .12f) - surface.Height(point.X, point.Z - .12f);
            var normal = new Vector3(-slopeX, .24f, -slopeZ).Normalized();
            point.Y = y + R(.013f, .032f);
            var size = R(.102f, .219f);
            var turn = new Basis(new Quaternion(Vector3.Up, normal)) * new Basis(Vector3.Up, R(0, Mathf.Tau));
            floor.Add((new Transform3D(turn.Scaled(Vector3.One * size), point),
                new Color(source.Hue, R(.03f, .97f), source.Birch ? 1 : 0, 0)));
        }
        carpet = Batch(floor.Count);
        for (var i = 0; i < floor.Count; i++)
        {
            carpet.Multimesh.SetInstanceTransform(i, floor[i].Frame);
            carpet.Multimesh.SetInstanceCustomData(i, floor[i].Traits);
        }
        drifting = Batch(Limit).Multimesh;
        drifting.VisibleInstanceCount = 0;
        // Dynamic transforms may move several metres between their source and landing.
        drifting.CustomAabb = new Aabb(-Vector3.One * 45, Vector3.One * 90);

        MultiMeshInstance3D Batch(int size)
        {
            var node = new MultiMeshInstance3D
            {
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Multimesh = new MultiMesh
                {
                    TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                    UseCustomData = true,
                    Mesh = mesh,
                    InstanceCount = size
                }
            };
            root.AddChild(node);
            return node;
        }
    }

    private ArrayMesh FoldedBlade()
    {
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetMaterial(material);
        for (var y = 0; y < 3; y++)
            for (var x = 0; x < 3; x++)
            {
                var u = x - 1f;
                var v = y - 1f;
                tool.SetNormal(new Vector3(u * .32f, 1, v * .27f).Normalized());
                tool.SetUV(new Vector2(x * .5f, y * .5f));
                tool.AddVertex(new Vector3(u * .45f, .087f - .062f * u * u - .043f * v * v, v * .5f));
                if (x == 0 || y == 0) continue;
                var n = y * 3 + x;
                tool.AddIndex(n - 4); tool.AddIndex(n - 3); tool.AddIndex(n - 1);
                tool.AddIndex(n - 3); tool.AddIndex(n); tool.AddIndex(n - 1);
            }
        return tool.Commit();
    }

    public void Animate(float time, float dt, float phase, Vector2 wind, float snow, float wet, bool jump)
    {
        if (jump) { count = 0; due = 0; dt = 0; }
        var litter = Mathf.SmoothStep(.198f, .359f, phase) * (1 - Mathf.SmoothStep(.55f, .794f, phase));
        carpet.Visible = litter > .012f && snow < .41f;
        if (carpet.Visible) carpet.Multimesh.VisibleInstanceCount = (int)(carpet.Multimesh.InstanceCount * litter);
        var rate = Mathf.SmoothStep(.185f, .259f, phase) * (1 - Mathf.SmoothStep(.314f, .401f, phase));
        var gust = 1 + .27f * Mathf.Sin(time * 1.8f) + .17f * Mathf.Cos(time * .83f);
        due = Math.Min(Limit, due + rate * dt * gust * (8 + wind.Length() * .67f));
        while (dt > 0 && due >= 1 && count < Limit)
        {
            var source = origins[random.Next(origins.Count)];
            leaves[count++] = new Flight
            {
                Point = source.Position,
                Size = R(.111f, .203f),
                Phase = R(0, Mathf.Tau),
                Spin = R(-2.2f, 2.2f),
                Paint = new Color(source.Hue, R(.02f, .99f), source.Birch ? 1 : 0, 1)
            };
            due--;
        }
        if (count == 0 && !carpet.Visible)
        {
            drifting.VisibleInstanceCount = 0;
            return;
        }
        material.SetShaderParameter("season", phase);
        material.SetShaderParameter("snow", snow);
        material.SetShaderParameter("wet", wet);
        for (var i = 0; i < count; i++)
        {
            ref var item = ref leaves[i];
            item.Age += dt;
            var a = item.Phase + item.Age * 3.79f;
            var flutter = Mathf.Sin(a);
            var terminal = new Vector3(wind.X * .16f + flutter * .62f, -1.09f + .34f * Mathf.Cos(2 * a), wind.Y * .16f + .61f * Mathf.Cos(a));
            item.Velocity = item.Velocity.Lerp(terminal, 1 - Mathf.Exp(-5.8f * dt));
            item.Point += item.Velocity * dt;
            if (item.Point.Y <= ground.Height(item.Point.X, item.Point.Z) + .02f || item.Age > 12)
            {
                count--;
                leaves[i] = leaves[count];
                i--;
                continue;
            }
            var scale = item.Size * Mathf.SmoothStep(0, .12f, item.Age);
            var rotation = Basis.FromEuler(new Vector3(.88f * flutter, item.Phase + item.Age * item.Spin, .44f * Mathf.Cos(a)));
            drifting.SetInstanceTransform(i, new Transform3D(rotation.Scaled(Vector3.One * scale), item.Point));
            drifting.SetInstanceCustomData(i, item.Paint);
        }
        drifting.VisibleInstanceCount = count;
    }
}
