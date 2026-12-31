using EarthB.Session;
using Godot;
using static Godot.Mathf;

namespace EarthB.Planet;

// A shallow transect through one patch of the food web. Only the biosphere steps
// ecological time. All swimming, drifting and camera motion here is local.
internal partial class Underwater : Node3D
{
    private readonly Camera3D camera = new() { Fov = 55, Near = .036f, Far = 49 };
    private readonly Godot.Environment water = new()
    {
        BackgroundMode = Godot.Environment.BGMode.Sky,
        AmbientLightSource = Godot.Environment.AmbientSource.Color,
        ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled,
        SsaoEnabled = true, SsaoRadius = .65f, SsaoIntensity = 2,
        TonemapMode = Godot.Environment.ToneMapper.Filmic,
        TonemapExposure = .95f, GlowEnabled = true, GlowIntensity = .18f
    };
    private readonly DirectionalLight3D sun = new()
    {
        ShadowEnabled = true, DirectionalShadowMaxDistance = 20,
        ShadowNormalBias = .42f, ShadowBias = .018f,
        LightColor = new Color("ddf6ff")
    };
    private readonly ShaderMaterial ceiling = Landscape.Shader("underwater_sky");
    private readonly ShaderMaterial bed = Landscape.Shader("underwater_floor");
    private readonly ShaderMaterial scales = Landscape.Shader("underwater_fish");
    private readonly ShaderMaterial snow = Landscape.Shader("underwater_specks");
    private ShaderMaterial[] materials = null!;
    private float[,] clearance = null!;
    private UnderwaterShoal shoal = null!;
    private MultiMesh drifting = null!;
    private float yaw, tilt = .134f, targetYaw, targetTilt = .134f;
    private float radius = 4.65f, targetRadius = 4.65f, clock, flow;
    private int updated = -1;
    private Biosphere? source;
    private Vector4 life, decay;

    internal int Cell { get; private set; }
    internal bool Marine { get; private set; }
    internal bool Reef { get; private set; }
    internal int Population => shoal.Population;
    internal float Turbidity => life.Y;
    internal void Activate() => camera.MakeCurrent();

    internal void Build(Biosphere world, int cell, ImageTexture noise)
    {
        Cell = cell;
        Marine = world.Terrain.HeightAt(cell) <= 0;
        var latitude = Abs(Orbit.Coordinates(Orbit.CellNormal(cell)).Y);
        Reef = Marine && latitude <= 28;
        var rng = new Random(cell * 2671 ^ world.Seed);
        var ripples = Caustics();
        materials = [ceiling, bed, scales, snow];
        foreach (var material in materials)
        {
            material.SetShaderParameter("water_type", Reef ? 2f : Marine ? 1f : 0f);
            material.SetShaderParameter("light_map", ripples);
            material.SetShaderParameter("turbulence", noise);
        }
        bed.SetShaderParameter("sand", Landscape.Atlas("sand_02_diff"));
        bed.SetShaderParameter("gravel", Landscape.Atlas("rocky_terrain_02_diff"));
        bed.SetShaderParameter("rock", Landscape.Atlas("rock_face_03_diff"));
        water.Sky = new Sky { SkyMaterial = ceiling, RadianceSize = Sky.RadianceSizeEnum.Size32 };
        camera.Environment = water;
        AddChild(camera);
        camera.MakeCurrent();
        AddChild(sun);
        sun.Position = new Vector3(4.1f, 8, -3.9f);
        sun.LookAt(Vector3.Zero, Vector3.Up);

        var substrate = new UnderwaterReef(rng, Marine, Reef);
        AddChild(new MeshInstance3D { Mesh = substrate.Build(bed), ExtraCullMargin = .6f });
        clearance = substrate.Clearance();
        shoal = new UnderwaterShoal(this, scales, rng, substrate, Marine, Reef);
        drifting = Batch(new QuadMesh { Size = Vector2.One, Material = snow }, 1800, false);
        for (var i = 0; i < drifting.InstanceCount; i++)
        {
            var p = new Vector3(rng.NextSingle() * 16 - 8, rng.NextSingle() * 5, rng.NextSingle() * 16 - 8);
            drifting.SetInstanceTransform(i, new Transform3D(Basis.Identity, p));
            drifting.SetInstanceCustomData(i, new Color(rng.NextSingle(), rng.NextSingle(), rng.NextSingle(), rng.NextSingle()));
        }
        Update(world, 0, false);
    }

    internal MultiMesh Batch(Mesh mesh, int count, bool shadows)
    {
        var batch = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true, Mesh = mesh, InstanceCount = count
        };
        AddChild(new MultiMeshInstance3D
        {
            Multimesh = batch, ExtraCullMargin = shadows ? .3f : 8,
            CastShadow = shadows ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        });
        return batch;
    }

    internal void Drag(Vector2 shift)
    {
        targetYaw -= .0048f * shift.X;
        targetTilt = Clamp(targetTilt + .0038f * shift.Y, -.19f, 1.18f);
    }

    internal void Zoom(float steps) => targetRadius = Clamp(targetRadius * Pow(.81f, steps), 1.25f, 7.8f);

    internal void Update(Biosphere world, float delta, bool paused)
    {
        var dt = Clamp(delta, 0, .15f);
        var move = 1 - Exp(-11 * dt);
        radius = Lerp(radius, targetRadius, move);
        yaw = Lerp(yaw, targetYaw, move);
        tilt = Lerp(tilt, targetTilt, move);
        // Looking down shifts the focus from the open-water school to the bed.
        var elevation = 1.12f - .56f * SmoothStep(.17f,.45f,tilt) - .42f * SmoothStep(.45f,1,tilt);
        var target = new Vector3(0, elevation, 0);
        var eye = target + radius * new Vector3(Sin(yaw) * Cos(tilt), Sin(tilt), Cos(yaw) * Cos(tilt));
        // Keep a full orbit clear of the reef and below the waves.
        var x = eye.X*2 + 20;
        var z = eye.Z*2 + 20;
        var i = FloorToInt(x);
        var j = FloorToInt(z);
        var floor = Lerp(Lerp(clearance[i,j],clearance[i+1,j],x-i),
            Lerp(clearance[i,j+1],clearance[i+1,j+1],x-i),z-j);
        eye.Y = Clamp(eye.Y, floor, 4.18f);
        camera.Position = eye;
        camera.LookAt(target, Vector3.Up);
        foreach (var material in materials) material.SetShaderParameter("eye", eye);

        var web = world.EcologyAt(Cell);
        // An intervention can arrive in a new server snapshot while its tick stays paused.
        if (updated != world.Tick || source != world)
        {
            source = world;
            updated = world.Tick;
            var weather = world.WeatherAt(Cell);
            flow = Marine ? .21f : Biosphere.Downstream(Cell) < 0 ? .28f :
                .56f + .24f * Hydrography.Freshwater(Cell) + .36f * weather.Precipitation;
            // Silt, algae and decomposition absorb red light and shorten visibility.
            var organic = web.Litter * .01f;
            var bacteria = web.Bacteria * .01f;
            var murk = Clamp(.35f * organic + .28f * bacteria + .24f * web.Algae * .01f +
                .15f * web.Plankton * .01f + (Marine ? 0 : .18f * weather.Precipitation), 0, 1);
            life = new Vector4(web.Algae * .01f, murk, web.Plankton * .01f, web.Oxygen * .01f);
            decay = new Vector4(organic, bacteria, web.Nutrients * .01f,
                SmoothStep(.12f, .76f, organic + .5f * (1 - life.W)));
            water.AmbientLightColor = new Color("a0e4f1").Lerp(new Color("cee4a4"), murk);
            water.AmbientLightEnergy = (Reef ? 1.12f : .93f) - .48f * murk;
            sun.LightEnergy = (Reef ? 2.38f : 2.14f) * (1 - .47f * murk) * (1 - .35f * weather.Cover);
            drifting.VisibleInstanceCount = Clamp(290 + web.Plankton * 7 + web.Litter * 6 + web.Bacteria * 2, 0, drifting.InstanceCount);
            foreach (var material in materials)
            {
                material.SetShaderParameter("life", life);
                material.SetShaderParameter("decay", decay);
                material.SetShaderParameter("current", flow);
            }
        }
        if (paused) dt = 0;
        clock += dt;
        foreach (var material in materials) material.SetShaderParameter("time_s", clock);
        shoal.Update(dt, flow, web);
    }

    // Tileable wave focusing map. The two nearest wave fronts meet along a
    // narrow bright line. Store the deflection in the other two channels.
    private static readonly Lazy<byte[]> Map = new(WaveFronts);
    private const int Side = 256;
    private static ImageTexture Caustics()
    {
        using var image = Image.CreateFromData(Side, Side, false, Image.Format.Rgba8, Map.Value);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static byte[] WaveFronts()
    {
        var rng = new Random(916);
        var pixels = new byte[Side * Side * 4];
        var nodes = new Vector2[64];
        for (var i = 0; i < 64; i++) nodes[i] = new Vector2(i % 8 + rng.NextSingle(), i / 8 + rng.NextSingle());
        for (var y = 0; y < Side; y++)
        for (var x = 0; x < Side; x++)
        {
            var p = new Vector2(x, y) * (8f / Side);
            var u = p.X * Tau / 8;
            var v = p.Y * Tau / 8;
            var bend = new Vector2(Sin(3*v+Cos(2*u)) + .45f*Cos(4*u-v), Cos(2*u-Sin(v)) + .42f*Sin(3*v+u));
            p += .23f * bend;
            float first = 10, second = 10;
            for (var j = FloorToInt(p.Y) - 1; j <= FloorToInt(p.Y) + 1; j++)
            for (var i = FloorToInt(p.X) - 1; i <= FloorToInt(p.X) + 1; i++)
            {
                var q = nodes[(i & 7) + (j & 7) * 8] + new Vector2(i & ~7, j & ~7);
                var d = q.DistanceSquaredTo(p);
                if (d < first) { second = first; first = d; }
                else if (d < second) second = d;
            }
            var offset = 4 * (y * Side + x);
            pixels[offset] = (byte)(255 * Exp(-16 * (Sqrt(second) - Sqrt(first))));
            pixels[offset+1] = (byte)(128 + bend.X * 78);
            pixels[offset+2] = (byte)(128 + bend.Y * 78);
            pixels[offset+3] = 255;
        }
        return pixels;
    }
}
