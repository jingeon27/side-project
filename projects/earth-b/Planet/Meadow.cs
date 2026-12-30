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
    private readonly FieldLife insects = new();
    private readonly Environment climate = new();
    private readonly Node3D life = new();
    private Landscape ground = null!;
    private Grove grove = null!;
    private Vector3 anchor = new(0, 0, 1);
    private float yaw = .018f, pitch = .042f, range = 12.7f, targetRange = 12.7f;
    private float raining, eyeLevel = 1.22f, targetLevel = 1.22f;
    private Vector3? destination;
    private bool Freezing => ground.Habitat == Biome.Alpine;
    private int town = -1;
    private MultiMeshInstance3D showers = null!;
    public int Cell { get; private set; }
    public Biome Habitat => ground.Habitat;
    public float Rain => raining;
    public bool Following { get; private set; }
    public Vector2? DogScreen => herd.DogPosition is { } dog && !camera.IsPositionBehind(dog)
        ? camera.UnprojectPosition(dog + Vector3.Up * .48f) : null;

    public bool HitDog(Vector2 screen)
    {
        if (DogScreen is not { } position || herd.DogPosition is not { } dog) return false;
        var edge = camera.UnprojectPosition(dog + Vector3.Up * .97f);
        return position.DistanceTo(screen) <= Mathf.Max(13, position.DistanceTo(edge) * 1.22f);
    }

    public bool Follow()
    {
        if (herd.DogPosition == null) return false;
        Following = !Following;
        destination = null;
        targetRange = Following ? 2.45f : 8;
        targetLevel = Following ? .54f : 1.22f;
        if (Following) pitch = .085f;
        return true;
    }

    public void Build(Biosphere world, int cell)
    {
        Cell = cell;
        ground = new Landscape(world, cell);
        water.SetShaderParameter("biome", (int)ground.Habitat);
        sky.SetShaderParameter("biome", (int)ground.Habitat);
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
        climate.TonemapExposure = ground.Habitat switch
        {
            Biome.Alpine => .67f,
            Biome.Desert => .72f,
            Biome.Savanna => .77f,
            _ => .81f
        };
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
        life.AddChild(insects);
        insects.Build(ground);
        herd.Populate(ground.Height, new Vector3(-1.5f, 0, 1.75f), ground.Seed, world.Town[cell] > 0);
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
            Mesh = new BoxMesh { Size = Freezing ? new Vector3(.064f, .034f, .054f) : new Vector3(.013f, .46f, .013f), Material = material },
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

    public float HeightAt(float x, float z) => ground.Height(x, z);
    public void Activate() => camera.MakeCurrent();
    public void Drag(Vector2 d)
    {
        yaw -= d.X * .0048f;
        pitch = Math.Clamp(pitch + d.Y * .0035f, .0f, 1.43f);
    }
    public void Zoom(float steps) => targetRange = Math.Clamp(targetRange * Mathf.Pow(.82f, steps), 1.85f, 77f);

    public bool Approach(Vector2 screen)
    {
        var ray = camera.ProjectRayNormal(screen);
        var origin = camera.GlobalPosition;
        for (float t = .2f; t < 135; t += .25f)
        {
            var p = origin + ray * t;
            if (p.Y > Math.Max(0, ground.Height(p.X, p.Z))) continue;
            if (Math.Abs(p.X) > 35 || Math.Abs(p.Z) > 34) return false;
            Following = false;
            destination = p;
            targetRange = Math.Clamp(range * .45f, 2.25f, 8);
            targetLevel = .63f;
            return true;
        }
        return false;
    }
    public void Move(Vector2 input, float dt)
    {
        destination = null;
        Following = false;
        targetLevel = 1.22f;
        var change = new Vector3(input.X, 0, input.Y).Rotated(Vector3.Up, yaw) * dt * (3.8f + range * .4f);
        anchor.X = Math.Clamp(anchor.X + change.X, -35, 36);
        anchor.Z = Math.Clamp(anchor.Z + change.Z, -34, 34);
    }

    public void Update(Biosphere world, double delta, double elapsed, bool paused, bool orbiting, bool clouds)
    {
        if (town != world.Town[Cell])
        {
            if (town >= 0 && (town == 0) != (world.Town[Cell] == 0))
                herd.Populate(ground.Height, new Vector3(-1.5f, 0, 1.75f), ground.Seed, world.Town[Cell] > 0);
            town = world.Town[Cell];
            ground.Material.SetShaderParameter("trail", town > 0);
            grove.Settle(town > 0);
            settlement.Visible = town > 0;
            if (town > 0) settlement.Build(ground.Height, new Vector3(TownX, ground.Height(TownX, TownZ), TownZ), town, ground.Seed);
        }
        life.ProcessMode = paused ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
        grove.Grow(world.Forest[Cell]);
        grove.Animate((float)elapsed);
        var dt = (float)delta;
        raining = Mathf.MoveToward(raining, world.RainUntil[Cell] > world.Tick ? 1 : 0, dt * 1.45f);
        // Sunlight changes slowly enough to see a whole generation without rapid flashes.
        var dusk = Mathf.SmoothStep(.15f, 1, .5f - .5f * Mathf.Cos((float)elapsed * Mathf.Tau / 240));
        var haze = ground.Habitat switch
        {
            Biome.Rainforest => .0066f,
            Biome.Desert => .0038f,
            Biome.Boreal => .0041f,
            Biome.Alpine => .0023f,
            _ => .0029f
        };
        var air = new Color(ground.Habitat switch
        {
            Biome.Rainforest => "92d8c9",
            Biome.Desert => "ffd7ab",
            Biome.Savanna => "ffe4bc",
            Biome.Boreal => "aecbd7",
            _ => "b9def9"
        });
        sun.LightColor = new Color("fff5df").Lerp(new Color("ffac62"), dusk);
        sun.LightEnergy = (1.29f - raining * .6f) * (1 - dusk * .68f);
        sun.Position = new Vector3(-68, 73 - 55 * dusk, 37 - 82 * dusk);
        sun.LookAt(Vector3.Zero);
        climate.AmbientLightColor = new Color("c8e7ff").Lerp(new Color("abb4ed"), dusk);
        climate.AmbientLightEnergy = .48f - .21f * dusk;
        climate.FogLightColor = air.Lerp(new Color("e98e79"), dusk * .79f);
        climate.FogDensity = haze * .92f + .007f * raining;
        climate.GlowIntensity = .12f + .23f * dusk;
        settlement.LightWindows(Mathf.Max(dusk, raining * .83f));
        herd.Weather(raining);
        insects.Weather(raining, dusk);
        sky.SetShaderParameter("dusk", dusk);
        sky.SetShaderParameter("solar", sun.Position.Normalized());
        water.SetShaderParameter("dusk", dusk);
        water.SetShaderParameter("rain", raining);
        sky.SetShaderParameter("wind", (float)elapsed);
        sky.SetShaderParameter("cloudy", clouds);
        sky.SetShaderParameter("rain", raining);
        water.SetShaderParameter("time_s", (float)elapsed);
        ground.Material.SetShaderParameter("dampness", world.Moisture[Cell] * .005f + raining * .46f);
        showers.Visible = Freezing || raining > .05f;
        if (showers.Visible)
        {
            showers.Multimesh.VisibleInstanceCount = (int)(1200 * Mathf.Max(Freezing ? .54f : 0, raining));
            var fall = (float)(elapsed * (Freezing ? 1.04 : 18) % 13);
            showers.Position = anchor + new Vector3(Freezing ? Mathf.Sin((float)elapsed) : .15f * fall, -fall, 0);
        }
        if (Following && herd.DogPosition is { } dog)
        {
            anchor.X = Mathf.Lerp(anchor.X, dog.X, 1 - Mathf.Exp(-8 * dt));
            anchor.Z = Mathf.Lerp(anchor.Z, dog.Z, 1 - Mathf.Exp(-8 * dt));
        }
        else if (Following) Following = false;
        if (destination is { } goal)
        {
            var weight = 1 - Mathf.Exp(-6 * dt);
            anchor.X = Mathf.Lerp(anchor.X, goal.X, weight);
            anchor.Z = Mathf.Lerp(anchor.Z, goal.Z, weight);
            if (Mathf.Abs(anchor.X - goal.X) + Mathf.Abs(anchor.Z - goal.Z) < .02f) destination = null;
        }
        if (orbiting) yaw += dt * .019f;
        range = Mathf.Lerp(range, targetRange, 1 - Mathf.Exp(-8 * dt));
        eyeLevel = Mathf.Lerp(eyeLevel, targetLevel, 1 - Mathf.Exp(-8 * dt));
        anchor.Y = Math.Max(.2f, ground.Height(anchor.X, anchor.Z)) + eyeLevel;
        var eye = anchor + new Vector3(0, Mathf.Sin(pitch), Mathf.Cos(pitch)).Rotated(Vector3.Up, yaw) * range;
        eye.Y = Math.Max(eye.Y, Math.Max(.0f, ground.Height(eye.X, eye.Z)) + Mathf.Min(eyeLevel, .89f));
        camera.Position = eye;
        camera.LookAt(anchor, Vector3.Up);
    }
}
