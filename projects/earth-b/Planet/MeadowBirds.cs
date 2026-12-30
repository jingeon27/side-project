using Godot;

namespace EarthB.Planet;

// A loose formation of swifts. The three batches share a single material and do not enter shadow passes.
internal partial class MeadowBirds : Node3D
{
    private const int Count = 4;
    private MultiMesh bodies = null!, wings = null!, tips = null!;
    private float flight, phase, descent, course, windward;
    private readonly float[] clearance = new float[64];

    public void Build(Func<float, float, float> ground, int seed)
    {
        phase = (seed & 255) * .024f;
        // The route is periodic. Cache its terrain envelope once so flight needs no height queries.
        for (var i = 0; i < clearance.Length; i++)
        {
            var a = Mathf.Tau * i / clearance.Length;
            for (var offset = -4; offset <= 4; offset += 2)
            {
                var p = Route(a, offset);
                clearance[i] = Mathf.Max(clearance[i], ground(p.X, p.Y) + 7);
            }
        }
        var material = new StandardMaterial3D
        {
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true
        };
        var ink = new Color("22344b");
        var blue = new Color("354e68");
        var chest = new Color("d9b07e");
        bodies = Batch(Count, material, m =>
        {
            var nose = new Vector3(0, .006f, .235f);
            var tail = new Vector3(0, .01f, -.185f);
            var top = Vector3.Up * .065f;
            var belly = Vector3.Down * .055f;
            foreach (var s in new[] { -1, 1 })
            {
                var shoulder = new Vector3(.062f * s, 0, .05f);
                Face(m, ink, top, nose, shoulder);
                Face(m, chest, belly, shoulder, nose);
                Face(m, blue, shoulder, tail, top);
                Face(m, ink, shoulder, belly, tail);
                Face(m, ink, new(0, 0, -.09f), new(.115f * s, .025f, -.36f), new(.064f * s, 0, -.12f));
            }
        });
        wings = Batch(Count * 2, material, m =>
        {
            Face(m, ink, new(0, 0, .113f), new(.275f, .025f, .106f), new(.275f, 0, -.078f));
            Face(m, blue, new(0, 0, .113f), new(.275f, 0, -.078f), new(0, 0, -.118f));
        });
        tips = Batch(Count * 2, material, m =>
        {
            Face(m, ink, new(0, .025f, .106f), new(.32f, -.025f, -.17f), new(0, 0, -.078f));
            Face(m, blue, new(0, 0, .04f), new(.23f, -.021f, -.179f), new(0, 0, -.078f));
        });
        Fly(0, default);
    }

    private static Vector2 Route(float a, float flank) =>
        new(-18 + (22 + flank) * Mathf.Sin(a), -24 - (16 + flank) * Mathf.Cos(a));

    public void Fly(float dt, HabitatConditions conditions)
    {
        flight += dt;
        // Crosswinds shift the banking angle. A headwind shortens the gliding phase.
        var tangent = new Vector2(Mathf.Cos(course + 1.08f), Mathf.Sin(course + 1.08f));
        windward = Mathf.Lerp(windward, Mathf.Clamp(-tangent.Dot(conditions.Wind) / 9, -1, 1), 1 - Mathf.Exp(-dt));
        course = (course + dt * .285f * (1 - .35f * windward + .062f * Mathf.Sin(flight * .66f))) % Mathf.Tau;
        descent = Mathf.MoveToward(descent, conditions.Severe ? 1 : conditions.Sky.Precipitation, dt * .33f);
        for (var i = 0; i < Count; i++)
        {
            var flank = i switch { 0 => 0f, 1 => 2.8f, 2 => -2.2f, _ => 1.6f };
            var a = (1.08f + course - i * .134f) % Mathf.Tau;
            var point = Route(a, flank);
            var beat = flight * (19.2f + i * .73f) + i * 1.6f + phase;
            var flap = Mathf.Sin(flight * 1.49f + i * 1.06f + phase) + windward * .53f - .24f * conditions.Heat;
            var effort = Mathf.SmoothStep(-.3f, .55f, flap);
            var height = 17.8f + 2.2f * Mathf.Cos(a) - 5.8f * descent
                + Mathf.Sin(a * 3 + i * 1.57f) * 1.05f - effort * Mathf.Sin(beat) * .048f;
            var sample = a * clearance.Length / Mathf.Tau;
            var index = (int)sample % clearance.Length;
            var floor = Mathf.Lerp(clearance[index], clearance[(index + 1) % clearance.Length], sample - (int)sample);
            var pos = new Vector3(point.X, Mathf.Max(height, floor), point.Y);
            var yaw = Mathf.Atan2((22 + flank) * Mathf.Cos(a), (16 + flank) * Mathf.Sin(a));
            var bank = .23f + .09f * Mathf.Sin(a * 2 + i) + .16f * windward;
            var frame = new Transform3D(Basis.FromEuler(new(.08f * Mathf.Sin(a), yaw, bank)), pos);
            bodies.SetInstanceTransform(i, frame);
            var lift = .11f + effort * .70f * Mathf.Sin(beat);
            var flex = -.12f + effort * .46f * Mathf.Sin(beat - 1.23f);
            for (var side = 0; side < 2; side++)
            {
                var sign = side == 0 ? 1f : -1f;
                var shoulder = frame * new Transform3D(new Basis(Vector3.Back, lift).Scaled(new(sign, 1, 1)), Vector3.Zero);
                wings.SetInstanceTransform(i * 2 + side, shoulder);
                tips.SetInstanceTransform(i * 2 + side, shoulder * new Transform3D(new Basis(Vector3.Back, flex), new(.275f, 0, 0)));
            }
        }
    }

    private MultiMesh Batch(int count, Material material, Action<SurfaceTool> sculpt)
    {
        using var mesh = new SurfaceTool();
        mesh.Begin(Mesh.PrimitiveType.Triangles);
        mesh.SetMaterial(material);
        sculpt(mesh);
        var group = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = mesh.Commit(),
            InstanceCount = count
        };
        AddChild(new MultiMeshInstance3D { Multimesh = group, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        return group;
    }

    private static void Face(SurfaceTool mesh, Color color, Vector3 a, Vector3 b, Vector3 c)
    {
        mesh.SetColor(color);
        mesh.AddVertex(a);
        mesh.AddVertex(b);
        mesh.AddVertex(c);
    }
}
