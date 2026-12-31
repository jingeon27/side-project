using EarthB.Session;
using Godot;
using static Godot.Mathf;

namespace EarthB.Planet;

// A live magnified sample. Only the biosphere owns abundance and nutrient transfer.
// These individual paths illustrate it, so looking at a cell cannot change its future.
internal partial class Microscope : Node3D
{
    internal enum Species { Bacteria, Alga, Grazer, Detritus, Suspended }
    private sealed class Body(Species kind, int number, float seed, Vector3 p, Vector3 size)
    {
        internal readonly Species Kind = kind;
        internal readonly int Rank = number;
        internal readonly float Seed = seed;
        internal Vector3 P = p, Scale = size;
        internal float Heading = seed * Tau, Alpha, Full, Phase = seed;
        internal Body? Target;
    }

    private readonly List<Body> bodies = new();
    private readonly Camera3D camera = new() { Fov = 44, Near = .05f, Far = 32 };
    private readonly ShaderMaterial cells = Landscape.Shader("cells"), cilia = Landscape.Shader("cilia"),
        water = Landscape.Shader("micro_water");
    private readonly Random dice = new(379);
    private MultiMesh swimmers = null!, fringe = null!;
    private Body? specimen;
    private float clock, yaw, pitch, distance = 9, desired = 9;
    private Vector3 anchor;

    internal int Cell { get; private set; }
    internal Species? Selected => specimen?.Kind;
    internal int Meals { get; private set; }
    internal int Divisions { get; private set; }
    internal Vector2 CenterOfGrazer => camera.UnprojectPosition(bodies.First(b => b.Kind == Species.Grazer).P);

    internal void Build(Biosphere world, int cell, ImageTexture noise)
    {
        Cell = cell;
        water.SetShaderParameter("turbulence", noise);
        water.SetShaderParameter("marine", world.Terrain.HeightAt(cell) <= 0 ? 1f : 0f);
        cells.SetShaderParameter("turbulence", noise);
        camera.Environment = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = water, RadianceSize = Sky.RadianceSizeEnum.Size32 },
            ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
            AmbientLightSource = Godot.Environment.AmbientSource.Disabled,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            TonemapExposure = .94f,
            GlowEnabled = true, GlowIntensity = .23f, GlowBloom = .09f
        };
        AddChild(camera);
        camera.MakeCurrent();
        var rng = new Random(world.Seed ^ cell * 4789);
        float R(float min, float max) => Lerp(min, max, rng.NextSingle());
        void Populate(Species kind, int n)
        {
            for (var i = 0; i < n; i++)
            {
                var seed = rng.NextSingle();
                var pos = new Vector3(R(-7.5f, 7.5f), R(-4.2f, 4.2f), R(-4.4f, 2.9f));
                var size = kind switch
                {
                    Species.Bacteria => new Vector3(.144f, .046f, .046f),
                    Species.Alga when seed > .56f => new Vector3(.455f, .127f, .092f),
                    Species.Alga => new Vector3(.23f, .23f, .12f),
                    Species.Grazer => new Vector3(.91f, .49f, .39f),
                    Species.Detritus => new Vector3(.26f, .17f, .14f),
                    _ => new Vector3(.019f, .019f, .019f)
                };
                size *= kind == Species.Grazer ? R(.36f, .86f) : R(.43f, 1.14f);
                if (kind == Species.Grazer && i == 0)
                {
                    pos = new(-1.38f, .39f, .66f);
                    size = new(1.36f, .74f, .67f);
                }
                if (kind == Species.Alga && i == 0) pos = new(.47f, .67f, .65f);
                var body = new Body(kind, i, seed, pos, size);
                if (kind == Species.Grazer && i == 0) body.Heading = .14f;
                bodies.Add(body);
            }
        }
        Populate(Species.Suspended, 640);
        Populate(Species.Detritus, 32);
        Populate(Species.Bacteria, 176);
        Populate(Species.Alga, 114);
        Populate(Species.Grazer, 15);
        swimmers = Batch(new SphereMesh
        {
            Radius = 1, Height = 2, RadialSegments = 28, Rings = 15, Material = cells
        }, bodies.Count);
        fringe = Batch(Hairs(), 15);
        Update(world, 0, false);
    }

    private MultiMesh Batch(Mesh mesh, int count)
    {
        var multi = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true, Mesh = mesh, InstanceCount = count
        };
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = multi, ExtraCullMargin = 1,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        return multi;
    }

    private ArrayMesh Hairs()
    {
        using var m = new SurfaceTool();
        m.Begin(Mesh.PrimitiveType.Triangles);
        m.SetMaterial(cilia);
        for (var i = 0; i < 230; i++)
        {
            var a = Tau * i / 230;
            var n = new Vector3(Cos(a), Sin(a), 0);
            var tangent = new Vector3(-n.Y, n.X, 0);
            m.SetUV(new Vector2(a, 0)); m.AddVertex(n - tangent * .006f);
            m.SetUV(new Vector2(a, 0)); m.AddVertex(n + tangent * .006f);
            m.SetUV(new Vector2(a, 1)); m.AddVertex(n * 1.107f - tangent * .042f);
        }
        return m.Commit();
    }

    private Body? Nearby(Body seeker, Species food)
    {
        Body? found = null;
        var closest = float.PositiveInfinity;
        foreach (var other in bodies)
        {
            if (other.Kind != food || other.Alpha < .48f) continue;
            var gap = other.P.DistanceSquaredTo(seeker.P);
            if (gap >= closest) continue;
            closest = gap;
            found = other;
        }
        return found;
    }

    private void Divide(Body parent)
    {
        // Keep the regional quota fixed. Bring in a rod that drifted out of the
        // field of view as the second daughter instead of growing the pool forever.
        parent.Phase = 0;
        foreach (var other in bodies)
        {
            if (other == parent || other.Kind != Species.Bacteria || other.Alpha < .5f ||
                other == specimen || camera.IsPositionInFrustum(other.P)) continue;
            var step = new Vector3(Cos(parent.Heading), Sin(parent.Heading), 0) * parent.Scale.X * .87f;
            parent.P -= step;
            other.P = parent.P + step * 2;
            other.Heading = parent.Heading + .16f;
            other.Scale = parent.Scale;
            other.Phase = 0;
            other.Target = null;
            Divisions++;
            break;
        }
    }

    private void Swim(Body b, FoodWeb web, float dt)
    {
        var t = clock + b.Seed * 39;
        var flow = new Vector3(.097f + .11f * Sin(t * .37f + b.P.Y), .08f * Cos(t * .26f + b.P.X), .046f * Sin(t * .4f));
        if (b.Kind == Species.Grazer || b.Kind == Species.Bacteria)
        {
            var grazer = b.Kind == Species.Grazer;
            if (b.Target == null || b.Target.Alpha < .24f)
                b.Target = Nearby(b, grazer ? Species.Alga : Species.Detritus);
            if (b.Target is { } food)
            {
                var diff = food.P - b.P;
                var aim = Atan2(diff.Y, diff.X);
                b.Heading = RotateToward(b.Heading, aim, dt * (grazer ? 1.38f : 4.2f));
                var contact = diff.Length() < b.Scale.X + food.Scale.X * .54f;
                var thrust = grazer ? .58f + .29f * Cos(t * 3) : contact ? .09f : .43f;
                flow += new Vector3(Cos(b.Heading), Sin(b.Heading), 0) * thrust * Cos(AngleDifference(b.Heading, aim));
                flow.Z += Clamp(diff.Z, -.64f, .64f) * (grazer ? .86f : .6f);
                if (contact && grazer && b.Full < .72f && Cos(AngleDifference(b.Heading, aim)) > .76f)
                {
                    b.Full = 1;
                    Meals++;
                    food.Alpha = 0;
                    food.P = new Vector3(dice.NextSingle() * 12 - 6, -3.88f, dice.NextSingle() * 5 - 3);
                    b.Target = null;
                }
                if (!grazer && contact)
                {
                    food.Full += dt * .043f;
                    if (food.Full >= 1)
                    {
                        food.Alpha = food.Full = 0;
                        food.P = new Vector3(dice.NextSingle() * 14 - 7, 3.88f, -1);
                    }
                }
            }
            if (grazer) b.Full = Max(0, b.Full - dt * .23f);
            else
            {
                b.Phase += dt * (.044f + .14f * web.Nutrients / 100);
                if (b.Phase >= 1) Divide(b);
            }
        }
        else b.Heading += dt * (.17f - .32f * b.Seed);
        b.P += flow * dt;
        if (Abs(b.P.X) > 8 || Abs(b.P.Y) > 4.7f)
        {
            b.P.X = PosMod(b.P.X + 8, 16) - 8;
            b.P.Y = PosMod(b.P.Y + 4.7f, 9.4f) - 4.7f;
            b.Alpha = 0;
            b.Target = null;
        }
    }

    internal void Zoom(float steps) => desired = Clamp(desired * Pow(.82f, steps), 2.5f, 12);

    internal void Drag(Vector2 shift)
    {
        yaw = Clamp(yaw - .005f * shift.X, -.84f, .84f);
        pitch = Clamp(pitch + .005f * shift.Y, -.56f, .56f);
    }

    internal void Pick(Vector2 screen)
    {
        Body? best = null;
        var score = float.MaxValue;
        foreach (var b in bodies)
        {
            if (b.Kind == Species.Suspended || b.Alpha < .45f || camera.IsPositionBehind(b.P)) continue;
            var center = camera.UnprojectPosition(b.P);
            var radius = center.DistanceTo(camera.UnprojectPosition(b.P + camera.Basis.X * b.Scale.X));
            var delta = center.DistanceTo(screen) / Max(radius, 14);
            if (delta > 1 || delta >= score) continue;
            score = delta;
            best = b;
        }
        specimen = best == specimen ? null : best;
        desired = specimen == null ? 9 : Clamp(specimen.Scale.X * 5, 2.5f, 7.3f);
    }

    internal void Update(Biosphere world, float delta, bool paused)
    {
        var dt = paused ? 0 : delta;
        var web = world.EcologyAt(Cell);
        clock += dt;
        water.SetShaderParameter("time_s", clock);
        water.SetShaderParameter("bloom", web.Algae * .01f);
        water.SetShaderParameter("depth", 1 - web.Oxygen * .01f);
        cells.SetShaderParameter("time_s", clock);
        cilia.SetShaderParameter("time_s", clock);
        var n = 0;
        var j = 0;
        foreach (var b in bodies)
        {
            var quota = b.Kind switch
            {
                Species.Grazer => web.Plankton * .15f,
                Species.Alga => web.Algae * 1.14f,
                Species.Bacteria => web.Bacteria * 1.76f,
                Species.Detritus => web.Litter * .32f,
                _ => 640
            };
            var active = b.Rank < quota;
            b.Alpha = delta == 0 ? active ? 1 : 0 : MoveToward(b.Alpha, active ? 1 : 0, dt * .94f);
            if (b.Alpha <= 0) continue;
            if (dt > 0) Swim(b, web, dt);
            var scale = b.Kind == Species.Detritus ? b.Scale * (1 - .82f * b.Full) : b.Scale;
            var axis = new Basis(Vector3.Back, b.Heading) * new Basis(Vector3.Up, .33f * Sin(b.Seed * Tau + .35f * clock));
            var pose = new Transform3D(new Basis(axis.X * scale.X, axis.Y * scale.Y, axis.Z * scale.Z), b.P);
            var data = new Color((float)b.Kind, b.Seed, b.Alpha, b.Kind == Species.Bacteria ? SmoothStep(.54f, 1, b.Phase) : b.Full);
            swimmers.SetInstanceTransform(n, pose);
            swimmers.SetInstanceCustomData(n++, data);
            if (b.Kind != Species.Grazer) continue;
            fringe.SetInstanceTransform(j, pose);
            fringe.SetInstanceCustomData(j++, data);
        }
        swimmers.VisibleInstanceCount = n;
        fringe.VisibleInstanceCount = j;
        if (specimen is { Alpha: < .25f }) { specimen = null; desired = 9; }
        var weight = 1 - Exp(-5 * delta);
        anchor = anchor.Lerp(specimen?.P ?? Vector3.Zero, weight);
        distance = Lerp(distance, desired, weight);
        camera.Position = anchor + new Vector3(0, Sin(pitch), Cos(pitch)).Rotated(Vector3.Up, yaw) * distance;
        camera.LookAt(anchor, Vector3.Up);
    }
}
