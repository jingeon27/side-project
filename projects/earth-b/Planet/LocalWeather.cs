using EarthB.Session;
using Godot;

namespace EarthB.Planet;

// One camera-relative volume, advected in world space. The GPU wraps every streak
// independently so neither walking nor moving the camera resets the precipitation.
internal sealed class LocalWeather
{
    private const int Capacity = 7800;
    private readonly ShaderMaterial spray = Landscape.Shader("precipitation");
    private readonly MultiMeshInstance3D volume;
    private readonly ShaderMaterial mist = Landscape.Shader("mist");
    private readonly MultiMeshInstance3D banks;
    private float whiteout;
    private Vector2 drift;
    private bool initialized;
    public float Rain { get; private set; }
    public float Snow { get; private set; }
    public float Pack { get; private set; }
    public float Temperature { get; private set; }
    public float Dust { get; private set; }
    public float Cover { get; private set; }
    public float Fog { get; private set; }
    public float Wet { get; private set; }
    public float Light { get; private set; }
    public Vector2 Wind { get; private set; }
    public float Overcast => Mathf.Clamp(.65f * Cover + .29f * Rain + .15f * Snow + .41f * Dust, 0, 1);

    public LocalWeather(Node3D parent, Landscape ground, Texture2D noise)
    {
        var drops = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = new QuadMesh { Size = Vector2.One, Material = spray },
            InstanceCount = Capacity,
            VisibleInstanceCount = 0
        };
        var random = new Random(ground.Seed);
        for (var i = 0; i < Capacity; i++)
        {
            drops.SetInstanceTransform(i, Transform3D.Identity);
            drops.SetInstanceCustomData(i, new Color(random.NextSingle(), random.NextSingle(),
                random.NextSingle(), random.NextSingle()));
        }
        volume = new MultiMeshInstance3D
        {
            Multimesh = drops,
            CustomAabb = new Aabb(Vector3.One * -185, Vector3.One * 370),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        parent.AddChild(volume);

        mist.SetShaderParameter("vapor", noise);
        var layers = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = new QuadMesh { Size = Vector2.One, Material = mist },
            InstanceCount = 96
        };
        for (var i = 0; i < layers.InstanceCount; i++)
        {
            var x = random.NextSingle() * 140 - 70;
            var z = random.NextSingle() * 140 - 70;
            layers.SetInstanceTransform(i, new Transform3D(Basis.Identity, new Vector3(x, Mathf.Max(0, ground.Height(x, z)), z)));
            layers.SetInstanceCustomData(i, new Color(random.NextSingle(), random.NextSingle(),
                random.NextSingle(), random.NextSingle()));
        }
        banks = new MultiMeshInstance3D
        {
            Multimesh = layers, ExtraCullMargin = 18,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        parent.AddChild(banks);
    }

    public void Update(WeatherState state, float dt, float time, bool paused, float dusk, float night)
    {
        var frozen = state.Kind is SkyKind.Snow or SkyKind.Blizzard;
        var dust = state.Kind == SkyKind.Dust;
        var velocity = new Vector2(state.WindX, state.WindZ).LimitLength(34);
        var step = initialized ? dt : 2f;
        Temperature = initialized ? Mathf.Lerp(Temperature, state.Temperature, 1 - Mathf.Exp(-step)) : state.Temperature;
        initialized = true;
        Rain = Mathf.MoveToward(Rain, frozen ? 0 : state.Precipitation, step * 1.85f);
        Snow = Mathf.MoveToward(Snow, frozen ? state.Precipitation : 0, step * 1.58f);
        Pack = Mathf.MoveToward(Pack, state.SnowPack, step * .83f);
        Dust = Mathf.MoveToward(Dust, dust ? 1 : 0, step);
        Cover = Mathf.MoveToward(Cover, state.Cover, step * 1.14f);
        whiteout = Mathf.MoveToward(whiteout, state.Kind == SkyKind.Blizzard ? 1 : 0, step * .86f);
        Fog = Mathf.MoveToward(Fog, Mathf.Max(state.Fog, whiteout * .63f), step * .94f);
        Wind = Wind.Lerp(velocity, 1 - Mathf.Exp(-3 * step));
        if (!paused) drift += Wind * dt;
        // Lingering water drains slowly after a shower. Melting snow also wets the soil.
        var wet = Mathf.Max(Rain, Mathf.Max(0, Pack - state.SnowPack));
        Wet = wet >= Wet ? wet : Mathf.Max(wet, Wet - (paused ? 0 : .057f * dt));

        // A distant, diffuse sheet of light with a long falloff, never a full-screen flash.
        var pulse = Mathf.Pow(Mathf.Max(0, Mathf.Cos(.49f * time + .52f * Mathf.Sin(.17f * time))), 42);
        Light = Mathf.MoveToward(Light, state.Kind == SkyKind.Storm ? pulse : 0, step * 2.3f);
        var haze = Mathf.Clamp(Fog + .21f * Rain + .28f * Snow + .84f * Dust, 0, 1);
        banks.Visible = haze > .06f;
        if (banks.Visible)
        {
            mist.SetShaderParameter("drift", drift);
            mist.SetShaderParameter("time_s", time);
            mist.SetShaderParameter("dusk", dusk + .62f * night);
            mist.SetShaderParameter("dust", Dust);
            mist.SetShaderParameter("amount", haze);
        }
        var amount = Mathf.Clamp(Rain + Snow + Dust * .36f, 0, 1);
        volume.Visible = amount > .01f;
        if (!volume.Visible) return;
        volume.Multimesh.VisibleInstanceCount = (int)(Capacity * amount);
        spray.SetShaderParameter("clock_s", time);
        spray.SetShaderParameter("drift", drift);
        spray.SetShaderParameter("wind_ms", Wind);
        spray.SetShaderParameter("snow", Snow / Mathf.Max(.001f, Rain + Snow));
        spray.SetShaderParameter("dust", Dust);
        spray.SetShaderParameter("daylight", 1 - dusk * .54f - night * .24f + Light * .21f);
    }

    public void Shade(ShaderMaterial surface, float time)
    {
        surface.SetShaderParameter("time_s", time);
        surface.SetShaderParameter("drift", drift);
        surface.SetShaderParameter("cloud_cover", Cover);
        surface.SetShaderParameter("rain", Rain);
    }
}
