using Godot;

namespace EarthB.Planet;

// A short trail belongs to its landscape. Instancing avoids creating nodes or timers per step.
// A planted hoof leaves a single mark, even when the animation stays still for many frames.
internal sealed class Tracks
{
    private const int Capacity = 144;
    private readonly Vector3[] contact;
    private readonly MultiMesh marks;
    private readonly ShaderMaterial material = Landscape.Shader("tracks");
    private readonly MultiMeshInstance3D path;
    private readonly Vector2 size;
    private readonly bool elephant;
    private int next;
    private float lastTime = -1, latest, erosion;

    internal Tracks(Node3D owner, int feet)
    {
        contact = new Vector3[feet];
        Array.Fill(contact, Vector3.Inf);
        var type = owner switch { WildDeer => 0, MeadowFauna => 1, ElephantHerd => 3, _ => 2 };
        elephant = type == 3;
        size = type switch { 0 => new(.124f, .161f), 1 => new(.153f, .165f), 3 => new(.53f, .62f), _ => new(.148f, .293f) };
        material.SetShaderParameter("kind", type);
        marks = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = new PlaneMesh { Size = size, Material = material },
            InstanceCount = Capacity,
            VisibleInstanceCount = 0
        };
        path = new MultiMeshInstance3D
        {
            Name = "Tracks", Multimesh = marks, Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        owner.AddChild(path);
    }

    internal void Touch(int slot, FootSupport foot, float lift, HabitatConditions conditions)
    {
        if (lastTime != conditions.LocalTime)
        {
            var dt = lastTime < 0 ? 0 : Math.Max(0, conditions.LocalTime - lastTime);
            lastTime = conditions.LocalTime;
            // Heavy rain erases impressions faster. Falling snow gradually buries old prints.
            erosion += dt * (1 + 3 * conditions.Rain + conditions.Sky.Precipitation);
            path.Visible = marks.VisibleInstanceCount > 0 && erosion < latest + 32;
            if (path.Visible)
            {
                material.SetShaderParameter("age", erosion);
                material.SetShaderParameter("pack", conditions.Pack);
            }
        }
        var scale = elephant && slot >= 4 ? .535f : 1f;
        if (lift > .13f || foot.Center.DistanceSquaredTo(contact[slot]) < size.Y * size.Y * scale * scale * .45f) return;
        contact[slot] = foot.Center;
        var snow = Mathf.SmoothStep(.055f, .35f, conditions.Pack);
        var mud = Mathf.SmoothStep(.6f, .92f, conditions.Soil) * .46f + conditions.Rain * .29f;
        var depth = Math.Max(snow, mud);
        if (depth < .12f || foot.Center.Y < .045f || foot.Tangent.Y.Normalized().Y < .76f) return;
        latest = erosion;
        marks.SetInstanceTransform(next, new Transform3D(foot.Tangent.Scaled(Vector3.One * scale), foot.Center + foot.Tangent.Y * (elephant ? .014f : .005f)));
        marks.SetInstanceCustomData(next, new Color(erosion, conditions.Pack, depth, snow));
        marks.VisibleInstanceCount = Math.Max(marks.VisibleInstanceCount, next + 1);
        next = (next + 1) % Capacity;
    }
}
