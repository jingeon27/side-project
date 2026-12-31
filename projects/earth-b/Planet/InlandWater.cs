using Godot;
using static Godot.Mathf;

namespace EarthB.Planet;

// The waterline is a small, local response to the shared climate. The underlying
// terrain stays fixed so a rising lake never moves a footstep or a settlement.
internal sealed class InlandWater
{
    private readonly Landscape ground;
    private readonly ShaderMaterial lake;
    private readonly FishSchool school;
    private readonly MultiMesh? fish, spray;
    private readonly MeshInstance3D? prey;
    private readonly ShaderMaterial? bank;
    private float previousPack = -1, runoff, highWater, time;
    private float insects, oxygen = 1, algae;
    private int stock;
    public float WaterLevel => ground.WaterLevel;
    public Vector3 Focus => new(school.Focus.X, WaterLevel, school.Focus.Y);
    public int Population => Math.Max(stock, school.Airborne + 1);
    public bool Leaping => school.Leaping;

    public void Ecology(float fish, float insects, float algae, float oxygen)
    {
        this.insects = Clamp(insects, 0, 1);
        this.oxygen = Clamp(oxygen, 0, 1);
        this.algae = Clamp(algae, 0, 1);
        var viability = SmoothStep(.04f, .36f, this.oxygen) * (1 - .43f * SmoothStep(.76f,1,this.algae));
        stock = RoundToInt(school.Members.Length * Clamp(fish, 0, 1) * viability);
    }

    public InlandWater(Node3D parent, Landscape terrain, ShaderMaterial material)
    {
        ground = terrain;
        lake = material;
        lake.SetShaderParameter("lake_bed", ground.Bed.Texture());
        bank = WaterMargin.Plant(parent, ground);
        school = new FishSchool(ground.Bed, ground.Habitat, ground.Seed, ground.Polar);
        stock = school.Members.Length;
        if (Population == 0) return;
        var scales = Landscape.Shader("fish");
        scales.SetShaderParameter("biome", (int)ground.Habitat);
        fish = Batch("Shoal", Trout.Mesh(scales), Population, true);
        prey = new MeshInstance3D
        {
            Mesh = Trout.Mayfly(), Visible = false,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        parent.AddChild(prey);
        var drop = new SphereMesh
        {
            Radius = 1, Height = 2, Rings = 3, RadialSegments = 5,
            Material = new StandardMaterial3D
            {
                AlbedoColor = new Color("c8eef9"), Roughness = .16f, Metallic = .16f
            }
        };
        spray = Batch("Breach", drop, 48, false);
        spray.VisibleInstanceCount = 0;

        MultiMesh Batch(string name, Mesh mesh, int count, bool custom)
        {
            var batch = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseCustomData = custom, Mesh = mesh, InstanceCount = count
            };
            parent.AddChild(new MultiMeshInstance3D
            {
                Name = name, Multimesh = batch, ExtraCullMargin = .2f,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            });
            return batch;
        }
    }

    public void Update(LocalWeather air, float soil, float dt, bool paused, float night)
    {
        dt = paused ? 0 : Min(.15f, dt);
        time += dt;
        var first = previousPack < 0;
        if (!first && !paused)
            runoff = Clamp(runoff * Exp(-dt * .18f) + Max(0, previousPack - air.Pack) * 3, 0, 1);
        previousPack = air.Pack;
        var supply = .13f * (soil - .45f) + .053f * air.Rain + .064f * runoff - ground.Dryness * .038f;
        var target = Clamp(supply, -.10f, .11f);
        ground.WaterLevel = first ? target : Lerp(WaterLevel, target, 1 - Exp(-dt * .93f));
        highWater = first ? WaterLevel : Max(WaterLevel, highWater - dt * .005f);
        lake.SetShaderParameter("water_level", WaterLevel);
        lake.SetShaderParameter("bloom", algae);
        lake.SetShaderParameter("oxygen", oxygen);
        lake.SetShaderParameter("sediment", Clamp(.54f * air.Rain + .46f * runoff + .18f * air.Dust, 0, 1));
        if (bank != null)
        {
            bank.SetShaderParameter("water_level", WaterLevel);
            bank.SetShaderParameter("water_mark", highWater);
            bank.SetShaderParameter("snow", air.Pack);
            bank.SetShaderParameter("cold", SmoothStep(0, 9, -air.Temperature));
            bank.SetShaderParameter("time_s", time);
            bank.SetShaderParameter("wind_ms", air.Wind);
        }
        if (fish == null || spray == null || prey == null) return;
        var warmth = SmoothStep(-3, 16, air.Temperature) * (1 - SmoothStep(34, 44, air.Temperature));
        var activity = .23f + .77f * warmth * (1 - night * .48f) * (1 - air.Rain * .46f);
        activity *= Lerp(.37f, 1, SmoothStep(.1f,.64f,oxygen));
        var feeding = warmth > .55f && night < .47f && air.Rain < .54f && air.Pack < .1f &&
            oxygen > .40f && algae < .85f;
        // A slow render frame cannot skip the entry or landing of a jump.
        var steps = CeilToInt(dt / .032f);
        for (var i = 0; i < steps; ++i) school.Step(dt / steps, activity, feeding ? insects : 0, stock, oxygen);
        fish.VisibleInstanceCount = Population;
        prey.Visible = school.Prey.HasValue;
        if (school.Prey is { } targetInsect)
        {
            prey.Position = targetInsect + new Vector3(.018f * Sin(time*9), WaterLevel + .019f * Cos(time*15), 0);
            prey.Rotation = new Vector3(.21f * Sin(time*21), time * 1.7f, .37f * Cos(time * 45));
        }
        for (var i = 0; i < Population; i++)
        {
            ref readonly var member = ref school.Members[i];
            var forward = new Vector3(member.Heading.X * Cos(member.Pitch), Sin(member.Pitch),
                member.Heading.Y * Cos(member.Pitch));
            var right = forward.Cross(Vector3.Up).Normalized();
            var basis = new Basis(right, right.Cross(forward), -forward).Rotated(forward, member.Bank);
            var position = new Vector3(member.Spot.X, WaterLevel - member.Depth, member.Spot.Y);
            fish.SetInstanceTransform(i, new Transform3D(basis.Scaled(Vector3.One * member.Size), position));
            fish.SetInstanceCustomData(i, new Color(member.Phase, member.Bank + .5f, member.Tint, activity));
        }
        lake.SetShaderParameter("takeoff", school.Departure);
        lake.SetShaderParameter("touchdown", school.Landing);
        var count = Droplets(spray, school.Departure, 0);
        spray.VisibleInstanceCount = Droplets(spray, school.Landing, count);
    }

    private int Droplets(MultiMesh batch, Vector4 impact, int count)
    {
        if (impact.W <= 0 || impact.Z > .81f) return count;
        for (var i = 0; i < 24; ++i)
        {
            var age = impact.Z - .004f * (i % 8);
            var launch = (2.42f + 1.16f * Cos(i * 3.7f)) * impact.W;
            var height = age * (launch - 4.905f * age);
            if (age <= 0 || height <= .012f) continue;
            var outward = (.93f + .46f * Sin(i * .82f)) * impact.W;
            var velocity = new Vector3(Cos(i * 2.4f) * outward, launch - 9.81f * age, Sin(i * 2.4f) * outward);
            var p = new Vector3(impact.X + velocity.X * age, WaterLevel + height, impact.Y + velocity.Z * age);
            var radius = (.011f + .002f * (i % 5)) * impact.W;
            var pose = new Basis(new Quaternion(Vector3.Up, velocity.Normalized())) *
                Basis.FromScale(new Vector3(1, 1 + .63f * velocity.Length(), 1) * radius);
            batch.SetInstanceTransform(count++, new Transform3D(pose, p));
        }
        return count;
    }
}
