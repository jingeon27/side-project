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
    private float eyeLevel = 1.22f, targetLevel = 1.22f;
    private Vector3? destination;
    private float trackingSide;
    private int town = -1;
    private Settlement? stage;
    private WildDeer? deer;
    private ElephantHerd? elephants;
    private InlandWater lake = null!;
    private int resident = -1;
    private bool wolfView;
    public bool FollowingResident => resident >= 0;
    public bool HasElephants => elephants != null;
    public bool HasFish => lake.Population > 0;
    public string Activity(bool en) => FollowingResident && people != null ? people.Activity(resident, en) : "";
    public Vector2 ResidentScreen => camera.UnprojectPosition(people!.PositionAt(0) + Vector3.Up * .86f);
    public int PickResident(Vector2 screen) => people?.Pick(camera, screen) ?? -1;
    private Vector3? Tracked => wolfView ? herd.WolfPosition : FollowingResident ? people?.PositionAt(resident) : Animal;
    private Settlers? people;
    private FirstCamp? camp;
    public bool HasDeer => deer != null;
    public bool HasDog => herd.DogPosition.HasValue;
    private Vector3? Animal => elephants?.FocusPosition ?? deer?.FocusPosition ?? herd.DogPosition;
    private LocalWeather air = null!;
    public int Cell { get; private set; }
    public Biome Habitat => ground.Habitat;
    public float Rain => air.Rain;
    public float Snow => air.Snow;
    public float SnowCover => air.Pack;
    public float CampProximity => camp == null ? 0 :
        1 - Mathf.SmoothStep(5, 37, Clearing(camera.Position.X, camera.Position.Z));
    public float ShoreProximity => shoreProximity;
    private float shoreProximity;
    private Vector3 lastProbe = Vector3.Inf;

    private void ListenToShore(Vector3 eye)
    {
        if (lastProbe.DistanceSquaredTo(eye) < 1) return;
        lastProbe = eye;
        var reach = 0f;
        // A valley only sounds like water when the actual bank is within earshot.
        for (var radius = 0; radius < 26; radius += 4)
        {
            for (var i = 0; i < 8; i++)
            {
                var point = new Vector2(eye.X, eye.Z) + Vector2.FromAngle(Mathf.Tau * i / 8) * radius;
                if (ground.Height(point.X, point.Y) >= 0) continue;
                reach = 1 - Mathf.SmoothStep(2, 28, Mathf.Sqrt(radius * radius + eye.Y * eye.Y));
                break;
            }
            if (reach > 0 || eye.Y > 28) break;
        }
        shoreProximity = reach;
    }
    public bool Following { get; private set; }
    public Vector2? AnimalScreen => Animal is { } animal && !camera.IsPositionBehind(animal)
        ? camera.UnprojectPosition(animal + Vector3.Up * (HasElephants ? 1.54f : HasDeer ? .70f : .48f)) : null;

    public bool HitAnimal(Vector2 screen)
    {
        if (AnimalScreen is not { } position || Animal is not { } animal) return false;
        var edge = camera.UnprojectPosition(animal + Vector3.Up * (HasElephants ? 2.98f : HasDeer ? 1.43f : .97f));
        return position.DistanceTo(screen) <= Mathf.Max(13, position.DistanceTo(edge) * 1.22f);
    }

    public void Release()
    {
        wolfView = false;
        resident = -1;
        Following = false;
        targetRange = 8;
        targetLevel = 1.22f;
        trackingSide = 0;
    }

    public bool TrackResident(int? index = null)
    {
        if (people == null || people.Count == 0) return false;
        if (index.HasValue && resident == index || !index.HasValue && resident + 1 == people.Count)
        {
            Release();
            return true;
        }
        wolfView = false;
        resident = index ?? resident + 1;
        Following = true;
        destination = null;
        trackingSide = 0;
        targetRange = 4.2f;
        targetLevel = .94f;
        pitch = .16f;
        return true;
    }

    public bool Follow()
    {
        if (Animal == null) return false;
        if (Following && !FollowingResident) { Release(); return true; }
        resident = -1;
        wolfView = false;
        Following = true;
        destination = null;
        targetRange = HasElephants ? 7.4f : HasDeer ? 3.15f : 2.45f;
        targetLevel = HasElephants ? 1.48f : HasDeer ? .73f : .54f;
        pitch = .085f;
        // Approach the nearest side of the dog's muzzle. Dragging hands control back to the player.
        var angle = Mathf.AngleDifference(herd.DogHeading, yaw);
        trackingSide = HasDog ? angle < 0 ? -1 : 1 : 0;
        return true;
    }

    public static ImageTexture NoiseTexture()
    {
        var weather = new FastNoiseLite { Seed = 141, Frequency = .009f, FractalOctaves = 6, FractalGain = .56f };
        using var field = weather.GetSeamlessImage(512, 512);
        field.GenerateMipmaps();
        return ImageTexture.CreateFromImage(field);
    }

    public void Build(Biosphere world, int cell, ImageTexture noise)
    {
        Cell = cell;
        ground = new Landscape(world, cell);
        water.SetShaderParameter("biome", (int)ground.Habitat);
        sky.SetShaderParameter("biome", (int)ground.Habitat);
        sky.SetShaderParameter("latitude", Orbit.CellNormal(cell).Y);
        water.SetShaderParameter("ripples", noise);
        sky.SetShaderParameter("noise_field", noise);
        ground.Material.SetShaderParameter("vapor", noise);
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
        lake = new InlandWater(this, ground, water);
        grove = new Grove(this, ground);
        grove.Plant();
        AddChild(life);
        life.AddChild(settlement);
        life.AddChild(herd);
        life.AddChild(insects);
        insects.Build(ground);
        air = new LocalWeather(this, ground, noise);
        if (world.CultureAt(cell) is Settlement.Camp or Settlement.Hamlet or Settlement.Farming) FrameCamp();
        Activate();
        Update(world, 0, 0, false, false, true);
    }

    public float HeightAt(float x, float z) => ground.Height(x, z);
    public void Activate() => camera.MakeCurrent();

    public void FrameLandscape() => Frame(new Vector3(0, 0, 1), .018f, .042f, 12.7f, 1.22f);
    public void FrameCamp() => Frame(new Vector3(4, 0, -3), -.43f, .126f, 9, 1.03f);

    private int habitatShot;
    public int NextHabitat()
    {
        var temperate = Habitat is Biome.Meadow or Biome.Boreal;
        for (var i = 0; i < 6; i++)
        {
            habitatShot = (habitatShot + 1) % 6;
            switch (habitatShot)
            {
                case 1 when FrameShore(): return 1;
                case 2 when temperate || Habitat == Biome.Rainforest:
                    Frame(new Vector3(-6.7f, 0, 10.57f), .36f, .235f, 1.54f, .248f);
                    return 2;
                case 3 when temperate:
                    FrameCanopy();
                    return 3;
                case 4 when insects.InBloom:
                    Frame(new Vector3(-1.43f, 0, 10.43f), -.24f, .15f, 1.26f, .38f);
                    return 4;
                case 5 when herd.WolfPosition is { } wolf:
                    Frame(wolf, herd.WolfHeading + .89f, .145f, 3.11f, .58f);
                    wolfView = Following = true;
                    return 5;
                case 0:
                    FrameLandscape();
                    return 0;
            }
        }
        return 0;
    }

    public void FrameCanopy() => Frame(new Vector3(-5.5f, 0, 4.7f), .52f, .045f, 8.35f, 3.05f);
    public void FrameVillage() => Frame(new Vector3(10, 0, -12), -.62f, .24f, 16.5f, 1.65f);

    public bool FrameShore()
    {
        if (!HasFish) return false;
        Frame(lake.Focus, .37f, .42f, 5.8f, .18f);
        return true;
    }

    private void Frame(Vector3 center, float angle, float tilt, float distance, float elevation)
    {
        Release();
        destination = null;
        anchor = center;
        yaw = angle;
        pitch = tilt;
        range = targetRange = distance;
        eyeLevel = targetLevel = elevation;
    }

    public void Drag(Vector2 d)
    {
        trackingSide = 0;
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
            Release();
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
        wolfView = false;
        resident = -1;
        Following = false;
        targetLevel = 1.22f;
        var change = new Vector3(input.X, 0, input.Y).Rotated(Vector3.Up, yaw) * dt * (3.8f + range * .4f);
        anchor.X = Math.Clamp(anchor.X + change.X, -35, 36);
        anchor.Z = Math.Clamp(anchor.Z + change.Z, -34, 34);
    }

    private void Succession(Biosphere world)
    {
        var current = world.CultureAt(Cell);
        var center = new Vector3(TownX, ground.Height(TownX, TownZ), TownZ);
        if (current != stage)
        {
            var hasDog = current >= Settlement.Farming;
            var wolf = current == Settlement.Wilderness && Habitat is Biome.Meadow or Biome.Boreal &&
                Orbit.Coordinates(Orbit.CellNormal(Cell)).Y > 26;
            if (stage == null || HasDog != hasDog || herd.WolfPosition.HasValue != wolf)
                herd.Populate(ground.Height, new Vector3(-1.5f, 0, 1.75f), ground.Seed, hasDog, wolf);
            if (FollowingResident || wolfView) Release();
            RemoveScenery(elephants);
            elephants = null;
            RemoveScenery(deer);
            RemoveScenery(camp);
            RemoveScenery(people);
            deer = null;
            camp = null;
            people = null;
            if (current == Settlement.Wilderness)
            {
                if (Ecoregions.AfricanSavanna(world, Cell))
                {
                    elephants = new ElephantHerd();
                    life.AddChild(elephants);
                    elephants.Build(ground.Height, ground.Seed, () => ground.WaterLevel);
                }
                else if (Habitat is Biome.Meadow or Biome.Boreal)
                {
                    deer = new WildDeer();
                    life.AddChild(deer);
                    deer.Build(ground.Height, ground.Seed);
                }
            }
            else
            {
                if (current < Settlement.Village)
                {
                    camp = new FirstCamp();
                    life.AddChild(camp);
                    camp.Build(ground.Height, center, (int)current, ground.Seed);
                }
                people = new Settlers();
                life.AddChild(people);
                people.Build(ground.Height, (int)current, ground.Seed);
            }
            herd.Companions = people;
            if (Following && Animal == null)
            {
                Following = false;
                targetRange = 11;
                targetLevel = 1.22f;
            }
            ground.Material.SetShaderParameter("trail", current >= Settlement.Farming);
            grove.Settle(current);
            settlement.Visible = current == Settlement.Village;
            stage = current;
            town = -1;
        }
        if (current != Settlement.Village || world.Town[Cell] == town) return;
        town = world.Town[Cell];
        settlement.Build(ground.Height, center, town, ground.Seed);

        static void RemoveScenery(Node3D? scenery)
        {
            if (scenery == null) return;
            scenery.Visible = false;
            scenery.ProcessMode = ProcessModeEnum.Disabled;
            scenery.QueueFree();
        }
    }

    public void Update(Biosphere world, double delta, double elapsed, bool paused, bool orbiting, bool clouds)
    {
        Succession(world);
        life.ProcessMode = paused ? ProcessModeEnum.Disabled : ProcessModeEnum.Inherit;
        grove.Grow(world.Forest[Cell]);
        var weather = world.WeatherAt(Cell);
        var dt = (float)delta;

        // Sunlight changes slowly enough to see a whole generation without rapid flashes.
        var dusk = Mathf.SmoothStep(.15f, 1, .5f - .5f * Mathf.Cos((float)elapsed * Mathf.Tau / 240));
        var time = (float)elapsed;
        // Sunset and dawn bracket a short stretch of moonlight in the slow visual cycle.
        var hour = Mathf.PosMod(time, 240);
        var night = Mathf.SmoothStep(119, 144, hour) * (1 - Mathf.SmoothStep(166, 198, hour));
        dusk = Mathf.Max(Mathf.Max(dusk, night), Mathf.SmoothStep(146, 166, hour) * (1 - Mathf.SmoothStep(179, 226, hour)));
        air.Update(weather, dt, time, paused, dusk, night);
        var web = world.EcologyAt(Cell);
        lake.Ecology(web.Fish * .01f, web.Pollinators * .01f, web.Algae * .01f, web.Oxygen * .01f);
        lake.Update(air, world.Moisture[Cell] * .01f, dt, paused, night);
        grove.Ecology(web.Grass * .01f, web.Flowers * .01f, Animal ?? Vector3.Zero,
            deer?.Feeding ?? (HasElephants ? .82f : 0), web.Litter * .01f, web.Bacteria * .01f);
        grove.Animate(time, air.Wind, air.Pack, air.Wet, air.Temperature, world.Tick, Cell);
        var haze = ground.Habitat switch
        {
            Biome.Rainforest => .0066f,
            Biome.Desert => .0038f,
            Biome.Boreal => .0041f,
            Biome.Alpine => .0023f,
            _ => .0024f
        };
        var horizon = new Color(ground.Habitat switch
        {
            Biome.Rainforest => "92d8c9",
            Biome.Desert => "ffd7ab",
            Biome.Savanna => "ffe4bc",
            Biome.Boreal => "aecbd7",
            _ => "b9def9"
        });
        var gloom = air.Overcast;
        sun.LightColor = new Color("fff5df").Lerp(new Color("ffac62"), dusk).Lerp(new Color("dbe9ff"), gloom * .66f);
        sun.LightColor = sun.LightColor.Lerp(new Color("a2caff"), night);
        sun.LightEnergy = (1.36f - gloom * .96f) * (1 - dusk * .65f) * (1 - .67f * night) + air.Light * .33f;
        sun.Position = new Vector3(-68, 73 - 55 * dusk, 37 - 82 * dusk).Lerp(new Vector3(28, 43, -81), night);
        sun.LookAt(Vector3.Zero);
        climate.AmbientLightColor = new Color("c8e7ff").Lerp(new Color("abb4ed"), dusk).Lerp(new Color("ffc68a"), air.Dust);
        climate.AmbientLightColor = climate.AmbientLightColor.Lerp(new Color("688cd4"), night);
        climate.AmbientLightEnergy = .49f - .21f * dusk - .13f * night + .06f * gloom + .19f * air.Light;
        climate.FogLightColor = horizon.Lerp(new Color("e98e79"), dusk * .79f)
            .Lerp(new Color("97acbf"), gloom * .87f).Lerp(new Color("d6e4ef"), air.Snow)
            .Lerp(new Color("db995c"), air.Dust).Lerp(new Color("354372"), night);
        climate.FogDensity = haze + .008f * Rain + .011f * Snow + .038f * air.Fog + .014f * air.Dust;
        climate.FogSkyAffect = .03f + .52f * air.Fog + .25f * air.Dust;
        climate.GlowIntensity = .12f + .23f * dusk;
        settlement.LightWindows(Mathf.Max(dusk, gloom * .84f));
        var activity = new HabitatConditions(weather, world.Moisture[Cell] / 100f, dusk, air.Pack, time);
        herd.Weather(activity);
        herd.PredatorPrey(deer, web.Predators, web.Grazers);
        deer?.Weather(activity);
        elephants?.Weather(activity);
        camp?.Weather(activity);
        people?.Weather(activity);
        insects.Weather(activity, web);
        settlement.Weather(activity);
        air.Shade(sky, time);
        air.Shade(water, time);
        air.Shade(ground.Material, time);
        sky.SetShaderParameter("dusk", dusk);
        sky.SetShaderParameter("night", night);
        water.SetShaderParameter("night", night);
        sky.SetShaderParameter("solar", sun.Position.Normalized());
        sky.SetShaderParameter("cloudy", clouds);
        sky.SetShaderParameter("sheet_light", air.Light);
        sky.SetShaderParameter("dust", air.Dust);
        water.SetShaderParameter("cloudy", clouds);
        water.SetShaderParameter("solar", sun.Position.Normalized());
        water.SetShaderParameter("wind_ms", air.Wind);
        water.SetShaderParameter("dusk", dusk);
        water.SetShaderParameter("freeze", Mathf.SmoothStep(0, 11, -air.Temperature) * (.34f + .66f * SnowCover));
        ground.Material.SetShaderParameter("wind_ms", air.Wind);
        ground.Material.SetShaderParameter("snow_pack", SnowCover);
        ground.Material.SetShaderParameter("air_c", air.Temperature);
        ground.Material.SetShaderParameter("dampness", Mathf.Max(world.Moisture[Cell] * .0038f, air.Wet));
        ground.Material.SetShaderParameter("dusk", dusk);
        ground.Material.SetShaderParameter("cloudy", clouds);
        if (Following && Tracked is { } animal)
        {
            anchor.X = Mathf.Lerp(anchor.X, animal.X, 1 - Mathf.Exp(-8 * dt));
            anchor.Z = Mathf.Lerp(anchor.Z, animal.Z, 1 - Mathf.Exp(-8 * dt));
        }
        else if (Following) Following = false;
        if (destination is { } goal)
        {
            var weight = 1 - Mathf.Exp(-6 * dt);
            anchor.X = Mathf.Lerp(anchor.X, goal.X, weight);
            anchor.Z = Mathf.Lerp(anchor.Z, goal.Z, weight);
            if (Mathf.Abs(anchor.X - goal.X) + Mathf.Abs(anchor.Z - goal.Z) < .02f) destination = null;
        }
        if (Following && !FollowingResident && HasDog && trackingSide != 0)
            yaw = Mathf.LerpAngle(yaw, herd.DogHeading + trackingSide * 1.04f, 1 - Mathf.Exp(-3.8f * dt));
        else if (orbiting && !Following) yaw += dt * .019f;
        range = Mathf.Lerp(range, targetRange, 1 - Mathf.Exp(-8 * dt));
        eyeLevel = Mathf.Lerp(eyeLevel, targetLevel, 1 - Mathf.Exp(-8 * dt));
        anchor.Y = Math.Max(.2f, ground.Height(anchor.X, anchor.Z)) + eyeLevel;
        var eye = anchor + new Vector3(0, Mathf.Sin(pitch), Mathf.Cos(pitch)).Rotated(Vector3.Up, yaw) * range;
        eye.Y = Math.Max(eye.Y, Math.Max(.0f, ground.Height(eye.X, eye.Z)) + Mathf.Min(eyeLevel, .89f));
        ListenToShore(eye);
        camera.Position = eye;
        camera.LookAt(anchor, Vector3.Up);
    }
}
