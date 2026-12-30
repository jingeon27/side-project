using EarthB.Session;
using Godot;
using Environment = Godot.Environment;
using static EarthB.Planet.Landscape;

namespace EarthB.Planet;

internal partial class Meadow : Node3D
{
    private readonly Camera3D camera = new() { Fov = 58, Near = .14f, Far = 700 };
    private readonly DirectionalLight3D sun = new()
    {
        ShadowEnabled = true,
        DirectionalShadowMaxDistance = 110,
        ShadowNormalBias = 1.1f,
        ShadowBias = .065f,
        LightAngularDistance = .58f,
        LightColor = new Color("fff5d9"),
        LightEnergy = 1.68f
    };
    private readonly ShaderMaterial water = Shader("lake"), sky = Shader("heavens");
    private readonly Hamlet settlement = new();
    private readonly MeadowFauna herd = new();
    private readonly Environment climate = new();
    private readonly Node3D life = new();
    private Landscape ground = null!;
    private Grove grove = null!;
    private Vector3 anchor = new(0, 0, 1);
    private float yaw = .018f, pitch = .042f, range = 12.7f, targetRange = 12.7f;
    private float raining;
    private int town = -1;
    private MultiMeshInstance3D showers = null!;
    public int Cell { get; private set; }
    public void Build(Biosphere world, int cell)
    {
        Cell = cell;
        ground = new Landscape(world, cell);
        var weather = new FastNoiseLite { Seed = 141, Frequency = .009f, FractalOctaves = 6, FractalGain = .56f };
        using var field = weather.GetSeamlessImage(512, 512);
        field.GenerateMipmaps();
        var noise = ImageTexture.CreateFromImage(field);
        water.SetShaderParameter("ripples", noise);
        sky.SetShaderParameter("noise_field", noise);
        climate.BackgroundMode = Environment.BGMode.Sky;
        climate.Sky = new Sky { SkyMaterial = sky, RadianceSize = Sky.RadianceSizeEnum.Size64 };
        climate.AmbientLightSource = Environment.AmbientSource.Color;
        climate.AmbientLightColor = new Color("c8e7ff");
        climate.AmbientLightEnergy = .54f;
        climate.ReflectedLightSource = Environment.ReflectionSource.Disabled;
        climate.FogEnabled = true;
        climate.FogLightColor = new Color("b9def9");
        climate.FogDensity = .0041f;
        climate.FogSkyAffect = .03f;
        climate.FogAerialPerspective = .24f;
        climate.TonemapMode = Environment.ToneMapper.Filmic;
        climate.TonemapExposure = .84f;
        climate.SsaoEnabled = true;
        climate.SsaoRadius = 1.2f;
        climate.SsaoIntensity = 1.8f;
        climate.GlowEnabled = true;
        climate.GlowIntensity = .12f;
        camera.Environment = climate;
        AddChild(camera);
        AddChild(sun);
        sun.Position = new Vector3(-68, 73, 37);
        sun.LookAt(Vector3.Zero);
        AddChild(new MeshInstance3D { Mesh = ground.Terrain() });
        AddChild(new MeshInstance3D
        {
            Mesh = new PlaneMesh { Size = new Vector2(210, 210), SubdivideWidth = 128, SubdivideDepth = 128, Material = water },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        grove = new Grove(this, ground);
        grove.Plant();
        AddChild(life);
        life.AddChild(settlement);
        life.AddChild(herd);
        herd.Populate(ground.Height, new Vector3(-1.5f, 0, 1.75f), ground.Seed);
        Precipitation();
        Activate();
        Update(world, 0, 0, false, false, true);
    }

    private void Precipitation()
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = new Color(.73f, .90f, 1f, .58f),
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded
        };
        var drops = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            Mesh = new BoxMesh { Size = new Vector3(.018f, .56f, .018f), Material = material },
            InstanceCount = 1200
        };
        var rnd = new Random(113);
        for (var i = 0; i < drops.InstanceCount; i++)
        {
            var point = new Vector3((rnd.NextSingle() - .5f) * 55, rnd.NextSingle() * 34 - 3, (rnd.NextSingle() - .5f) * 55);
            drops.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Back, .19f), point));
        }
        showers = new MultiMeshInstance3D { Multimesh = drops, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(showers);
    }

    public void Activate() => camera.MakeCurrent();
    public void Drag(Vector2 d)
    {
        yaw -= d.X * .0048f;
        pitch = Math.Clamp(pitch + d.Y * .0035f, .0f, 1.43f);
    }
    public void Zoom(float steps) => targetRange = Math.Clamp(targetRange * Mathf.Pow(.82f, steps), 3.8f, 77f);
    public void Move(Vector2 input, float dt)
    {
        var change = new Vector3(input.X, 0, input.Y).Rotated(Vector3.Up, yaw) * dt * (3.8f + range * .4f);
        anchor.X = Math.Clamp(anchor.X + change.X, -35, 36);
        anchor.Z = Math.Clamp(anchor.Z + change.Z, -34, 34);
    }

    public void Update(Biosphere world, double delta, double elapsed, bool paused, bool orbiting, bool clouds)
    {
        if (town != world.Town[Cell])
        {
            town = world.Town[Cell];
            settlement.Visible = town > 0;
            if (town > 0) settlement.Build(ground.Height, new Vector3(TownX, ground.Height(TownX, TownZ), TownZ), town, ground.Seed);
        }
        life.ProcessMode = paused ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
        grove.Grow(world.Forest[Cell]);
        grove.Animate((float)elapsed);
        var dt = (float)delta;
        raining = Mathf.MoveToward(raining, world.RainUntil[Cell] > world.Tick ? 1 : 0, dt * 1.45f);
        sun.LightEnergy = 1.35f - raining * .75f;
        climate.FogDensity = .0029f + .006f * raining;
        sky.SetShaderParameter("wind", (float)elapsed);
        sky.SetShaderParameter("cloudy", clouds);
        sky.SetShaderParameter("rain", raining);
        water.SetShaderParameter("time_s", (float)elapsed);
        ground.Material.SetShaderParameter("dampness", world.Moisture[Cell] * .005f + raining * .46f);
        showers.Visible = raining > .05f;
        showers.Position = anchor + new Vector3(0, -(float)(elapsed * 18 % 13), 0);
        if (orbiting) yaw += dt * .019f;
        range = Mathf.Lerp(range, targetRange, 1 - Mathf.Exp(-8 * dt));
        anchor.Y = Math.Max(.2f, ground.Height(anchor.X, anchor.Z)) + 1.22f;
        var eye = anchor + new Vector3(0, Mathf.Sin(pitch), Mathf.Cos(pitch)).Rotated(Vector3.Up, yaw) * range;
        eye.Y = Math.Max(eye.Y, Math.Max(.0f, ground.Height(eye.X, eye.Z)) + 1.22f);
        camera.Position = eye;
        camera.LookAt(anchor, Vector3.Up);
    }
}
