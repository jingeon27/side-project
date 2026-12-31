using EarthB.Session;
using Godot;

namespace EarthB.Planet;

// Local decisions consume the authoritative cell weather and soil, never a second climate clock.
internal readonly record struct HabitatConditions(WeatherState Sky, float Soil, float Dusk, float SnowDepth = -1, float LocalTime = 0)
{
    public float Pack => SnowDepth >= 0 ? SnowDepth : Sky.SnowPack;
    public Vector2 Wind => new(Sky.WindX, Sky.WindZ);
    public float Rain => Sky.Kind is SkyKind.Snow or SkyKind.Blizzard ? .25f * Sky.Precipitation : Sky.Precipitation;
    public bool Severe => Sky.Kind is SkyKind.Storm or SkyKind.Blizzard or SkyKind.Dust ||
        Sky.Precipitation > .55f || Wind.LengthSquared() > 225;
    public bool Cold => Sky.Temperature < 4 || Pack > .32f;
    public float Heat => Mathf.SmoothStep(21, 36, Sky.Temperature) * (1 - .42f * Sky.Cover);
    public float Thirst => (.65f + Heat + .62f * (1 - Soil)) * (1 - .74f * Sky.Precipitation);
    public float Traction => 1 - .28f * Pack - .12f * Soil * Rain - .18f * Sky.Fog;
}

// The forefeet stay on land. Locate an actual waterline once per landscape, skipping steep banks
// where lowering the muzzle to the water would pull the animal's shoulders below the ground.
internal static class MeadowTrail
{
    public static Vector2? Bank(Func<float, float, float> ground, float reach)
    {
        Vector2? bank = null;
        var best = float.PositiveInfinity;
        for (var row = 0; row < 11; row++)
        {
            var z = .7f + row * .87f;
            for (var x = -2f; x > -16; x -= .31f)
            {
                if (ground(x, z) > 0) continue;
                var water = x;
                var land = x + .31f;
                for (var i = 0; i < 6; i++)
                {
                    var mid = (water + land) * .5f;
                    if (ground(mid, z) > 0) land = mid;
                    else water = mid;
                }
                var stand = land + reach;
                var toes = ground(stand - .36f, z);
                var slope = ground(stand + .36f, z) - toes;
                var distance = -stand + Mathf.Abs(6 - z) * .42f + Mathf.Abs(slope) * 6;
                if (toes > .015f && toes < .31f && Mathf.Abs(slope) < .46f &&
                    distance < best && Clear(new Vector2(-2, 6), new Vector2(stand, z), ground))
                {
                    bank = new Vector2(stand, z);
                    best = distance;
                }
                break;
            }
        }
        return bank;
    }

    public static bool Clear(Vector2 from, Vector2 to, Func<float, float, float> terrain)
    {
        var length = from.DistanceTo(to);
        var steps = Math.Max(1, Mathf.CeilToInt(length * 2));
        var previous = terrain(from.X, from.Y);
        var landscape = terrain.Target as Landscape;
        var woodland = landscape is { Polar: false, Habitat: Biome.Meadow or Biome.Boreal };
        for (var i = 1; i <= steps; i++)
        {
            var p = from.Lerp(to, i / (float)steps);
            // The two close trunks belong to SeasonalGrove. Other habitats can use
            // the open space, including the edge of the savanna waterhole.
            if (woodland && (p.DistanceSquaredTo(new Vector2(-6.4f, 5.15f)) < .86f ||
                p.DistanceSquaredTo(new Vector2(8.8f, 3.6f)) < .86f)) return false;
            if (landscape is { Habitat: Biome.Alpine, Polar: false } &&
                p.DistanceSquaredTo(new Vector2(-8, 5)) < .73f) return false;
            if (landscape != null && ForestFloor.Clearance(p.X, p.Y) < .73f && ForestFloor.Suitable(landscape)) return false;
            var height = terrain(p.X, p.Y);
            if (height < .035f || Mathf.Abs(height - previous) > .47f) return false;
            previous = height;
        }
        return true;
    }

    // Acceleration and turn radius are shared between hoof and paw rigs. Only travelled metres
    // drive stride. Turning on the spot must not slide the animal sideways into its destination.
    public static float Approach(ref Vector2 position, Vector2 goal, ref float yaw, ref float speed,
        float pace, float dt, float turn, bool drink)
    {
        var offset = goal - position;
        var distance = offset.Length();
        var facing = distance < .055f ? (drink ? -Mathf.Pi / 2 : yaw) : Mathf.Atan2(offset.X, offset.Y);
        yaw = Mathf.RotateToward(yaw, facing, dt * turn);
        var alignment = Mathf.SmoothStep(.61f, .995f, Mathf.Cos(yaw - facing));
        var target = distance < .055f ? 0 : Mathf.Min(pace, distance * 2.8f) * alignment;
        speed = Mathf.MoveToward(speed, target, dt * 1.97f);
        var step = distance < .055f ? 0 : Mathf.Min(distance, speed * dt);
        if (step > 0) position += offset * (step / distance);
        return step;
    }
}

// Sample three points on the sole. A single height at the ankle leaves one edge of a hoof
// hanging in the air when a character crosses the hillside rather than facing straight uphill.
internal readonly record struct FootSupport(float Height, float Pitch, float Roll, Vector3 Center, Basis Tangent)
{
    internal static FootSupport Sample(Func<float, float, float> ground, Transform3D pose, Vector3 foot,
        float heel, float toe, float width, float snow)
    {
        foot.Y = 0;
        var origin = pose * foot;
        var side = pose.Basis.X;
        var forward = pose.Basis.Z;
        var size = forward.Length();
        var rear = origin - forward * heel;
        var left = rear - side * width;
        var right = rear + side * width;
        var front = origin + forward * toe;
        var l = ground(left.X, left.Z);
        var r = ground(right.X, right.Z);
        var f = ground(front.X, front.Z);
        var h = (l + r) * .5f;
        var along = (f - h) / (toe + heel);
        var across = (r - l) / (width * 2);
        side.Y = across;
        forward.Y = along;
        var up = forward.Cross(side).Normalized();
        var tangent = new Basis(side, up * size, forward);
        // The ground shader lifts snow by about 8 cm on a level surface. Weight compresses
        // the top layer beneath a sole, while the surrounding contact shade stays on top.
        var pack = Mathf.SmoothStep(.54f, .95f, up.Y) * snow;
        var y = h + heel * along;
        var center = new Vector3(origin.X, y + .009f + .08f * pack, origin.Z) + forward * ((toe - heel) * .5f);
        return new FootSupport((y - pose.Origin.Y + .055f * pack) / size,
            -Mathf.Atan2(along, size), Mathf.Atan2(across, size), center, tangent);
    }
}

// One small, depth-tested batch per family. The penumbra follows the sampled slope and fades
// as the sole lifts, including when overcast skies remove the directional shadow entirely.
internal sealed class FootContacts
{
    private readonly MultiMesh batch;
    private readonly Tracks tracks;

    internal FootContacts(Node3D owner, int count)
    {
        tracks = new Tracks(owner, count);
        using var brush = new SurfaceTool();
        brush.Begin(Mesh.PrimitiveType.Triangles);
        brush.SetMaterial(new StandardMaterial3D
        {
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            VertexColorUseAsAlbedo = true
        });
        const int sides = 14;
        for (var ring = 0; ring < 5; ring++)
        {
            var radius = .25f * ring;
            var opacity = Mathf.Exp(-5.5f * radius * radius) * (1 - radius * radius);
            for (var sector = 0; sector < sides; sector++)
            {
                var angle = Mathf.Tau * sector / sides;
                brush.SetColor(new Color(.007f, .006f, .004f, opacity));
                brush.AddVertex(new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius));
                if (ring == 0) continue;
                var k = ring * sides + sector;
                var next = ring * sides + (sector + 1) % sides;
                brush.AddIndex(k - sides); brush.AddIndex(k); brush.AddIndex(next);
                if (ring == 1) continue;
                brush.AddIndex(k - sides); brush.AddIndex(next); brush.AddIndex(next - sides);
            }
        }
        batch = new MultiMesh
        {
            Mesh = brush.Commit(),
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            InstanceCount = count
        };
        owner.AddChild(new MultiMeshInstance3D
        {
            Name = "Ground contact", Multimesh = batch,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    internal void Place(int slot, FootSupport foot, float width, float length, float lift, HabitatConditions conditions)
    {
        tracks.Touch(slot, foot, lift, conditions);
        var basis = new Basis(foot.Tangent.X * width, foot.Tangent.Y, foot.Tangent.Z * length);
        batch.SetInstanceTransform(slot, new Transform3D(basis, foot.Center));
        batch.SetInstanceColor(slot, new Color(1, 1, 1, .68f * (1 - Mathf.SmoothStep(0, .84f, lift))));
    }
}
