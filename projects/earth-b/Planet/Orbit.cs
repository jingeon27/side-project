using EarthB.Session;
using Godot;

namespace EarthB.Planet;

// Longitude zero points along +Z. Rendering, picking and local terrain use the same east-positive convention.
internal partial class Orbit : Node3D
{
    private const float Radius = 10;
    private readonly Camera3D camera = new() { Fov = 40, Near = .05f, Far = 190 };
    private readonly Image activity = Image.CreateEmpty(Biosphere.Width, Biosphere.Height, false, Image.Format.Rgba8);
    private readonly byte[] activityBytes = new byte[Biosphere.Width * Biosphere.Height * 4];
    private ImageTexture activityMap = null!;
    private ShaderMaterial land = null!, space = null!, sky = null!;
    private MeshInstance3D clouds = null!;
    private float longitude = 119.2f, latitude = 24.5f;
    private float desired = 33.5f, distance = 33.5f;
    private int lastFrame = -1;
    private float pulseAge = 5;
    private float routeAge = 8;
    private Vector2 departure, flight;
    private float startDistance;
    private bool route;
    public bool ShowClouds { get; set; } = true;
    public bool Close => desired < 12.2f;
    public int Selected { get; private set; } = -1;
    public Vector3 Focus { get; private set; }
    public Vector3 Center => PositionAt(longitude, latitude);
    public float Distance => desired;

    private ShaderMaterial Surface(string name, Mesh mesh, int priority)
    {
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>($"res://Graphics/{name}.gdshader"),
            RenderPriority = priority
        };
        var item = new MeshInstance3D
        {
            Mesh = mesh,
            MaterialOverride = material,
            ExtraCullMargin = 100,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(item);
        if (name == "clouds") clouds = item;
        return material;
    }

    public override void _Ready()
    {
        AddChild(camera);
        camera.MakeCurrent();
        space = Surface("cosmos", new QuadMesh { Size = new Vector2(2, 2) }, -12);
        land = Surface("globe", new SphereMesh
        {
            Radius = Radius,
            Height = Radius * 2,
            RadialSegments = 768,
            Rings = 383
        }, 0);
        sky = Surface("clouds", new SphereMesh
        {
            Radius = 10.145f,
            Height = 20.29f,
            RadialSegments = 256,
            Rings = 127
        }, 1);
        var weather = new FastNoiseLite
        {
            Seed = 178,
            Frequency = .009f,
            FractalOctaves = 7,
            FractalGain = .54f,
            DomainWarpEnabled = true,
            DomainWarpAmplitude = 42,
            DomainWarpFrequency = .008f
        };
        var field = weather.GetSeamlessImage(1024, 1024);
        field.GenerateMipmaps();
        var noise = ImageTexture.CreateFromImage(field);
        land.SetShaderParameter("weather", noise);
        sky.SetShaderParameter("weather", noise);
        land.SetShaderParameter("albedo_atlas", GD.Load<Texture2D>("res://Atlas/earth.jpg"));
        land.SetShaderParameter("topography", Heights());
        activityMap = ImageTexture.CreateFromImage(activity);
        land.SetShaderParameter("activity", activityMap);
    }

    private static ImageTexture Heights()
    {
        const int w = 2880, h = 1440;
        var values = new float[w * h];
        Parallel.For(0, h, y =>
        {
            var lat = 90 - (y + .5) * 180 / h;
            for (var x = 0; x < w; x++)
                values[y * w + x] = PlanetTerrain.Elevation((x + .5) * 360 / w - 180, lat);
        });
        var bytes = new byte[values.Length * 4];
        Buffer.BlockCopy(values, 0, bytes, 0, bytes.Length);
        using var image = Image.CreateFromData(w, h, false, Image.Format.Rf, bytes);
        image.Convert(Image.Format.Rh);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    public static Vector3 PositionAt(float lon, float lat)
    {
        var a = Mathf.DegToRad(lon);
        var b = Mathf.DegToRad(lat);
        return new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Sin(b), Mathf.Cos(a) * Mathf.Cos(b));
    }

    public static Vector2 Coordinates(Vector3 n) =>
        new(Mathf.RadToDeg(Mathf.Atan2(n.X, n.Z)), Mathf.RadToDeg(Mathf.Asin(Math.Clamp(n.Y, -1, 1))));

    public static Vector3 CellNormal(int cell) =>
        PositionAt((cell % 128 + .5f) * 360 / 128 - 180, 90 - (cell / 128 + .5f) * 180 / 64);

    public static int CellAt(Vector3 n)
    {
        var p = Coordinates(n);
        return (int)((p.X + 180) * 128 / 360) % 128 + Math.Clamp((int)((90 - p.Y) * 64 / 180), 0, 63) * 128;
    }

    public Vector3 Hit(Vector2 screen)
    {
        var origin = camera.GlobalPosition;
        var direction = camera.ProjectRayNormal(screen);
        var along = -origin.Dot(direction);
        var square = Radius * Radius - origin.LengthSquared() + along * along;
        if (square < 0 || along < 0) return Vector3.Zero;
        return (origin + direction * (along - Mathf.Sqrt(square))).Normalized();
    }

    public void Select(Vector3 normal)
    {
        routeAge = 8;
        Focus = normal;
        Selected = normal == Vector3.Zero ? -1 : CellAt(normal);
    }

    public void Drag(Vector2 movement)
    {
        routeAge = 8;
        var factor = (distance - 10) * 4.7f / GetViewport().GetVisibleRect().Size.Y;
        longitude -= movement.X * factor / Mathf.Max(.27f, Mathf.Cos(Mathf.DegToRad(latitude)));
        latitude = Math.Clamp(latitude + movement.Y * factor, -87, 87);
    }

    public void CenterOn(Vector3 normal)
    {
        var p = Coordinates(normal);
        longitude = p.X;
        latitude = Math.Clamp(p.Y, -87, 87);
    }

    public void Zoom(float steps)
    {
        routeAge = 8;
        desired = Math.Clamp(10 + (desired - 10) * Mathf.Pow(.72f, steps), 11.75f, 44);
    }

    public void TraceMigration(int origin, int destination)
    {
        FrameSite(destination);
        route = true;
        land.SetShaderParameter("origin", CellNormal(origin));
        land.SetShaderParameter("destination", Focus);
    }

    public void FrameSite(int destination)
    {
        Select(CellNormal(destination));
        route = false;
        departure = new Vector2(longitude, latitude);
        // A village just across the date line is a short hop, not a full revolution.
        flight = Coordinates(Focus) - departure;
        flight.X = Mathf.PosMod(flight.X + 180, 360) - 180;
        startDistance = distance;
        routeAge = 0;
    }

    private void ApproachSettlement(float dt)
    {
        routeAge += dt;
        var t = Mathf.SmoothStep(0, 1.35f, routeAge);
        var p = departure + t * flight;
        longitude = p.X;
        latitude = p.Y;
        // Pull back on a long flight and descend for the last part of the journey.
        desired = Mathf.Lerp(startDistance, 17.5f, t) + 8 * Mathf.Sin(t * Mathf.Pi);
    }
    private int visitors;

    public void ShowVisitors(int[] cells)
    {
        visitors = Math.Min(7, cells.Length);
        var positions = new Vector3[7];
        for (var i = 0; i < visitors; i++) positions[i] = CellNormal(cells[i]);
        land.SetShaderParameter("visitors", positions);
    }

    public void BeginWorld(Biosphere world)
    {
        Select(Vector3.Zero);
        longitude = 119.2f;
        latitude = 24.5f;
        distance = desired = 33.5f;
        pulseAge = 5;
        Refresh(world);
    }

    public void Reset() => desired = 33.5f;
    public void Activate() => camera.MakeCurrent();

    public void Pulse(int cell, Blessing power)
    {
        pulseAge = 0;
        land.SetShaderParameter("blessing", CellNormal(cell));
        land.SetShaderParameter("blessing_color", power switch
        {
            Blessing.Rain => new Color("75dbff"),
            Blessing.Forest => new Color("7dff9d"),
            _ => new Color("ffcd6a")
        });
    }

    public void Refresh(Biosphere world)
    {
        for (var i = 0; i < world.Forest.Length; i++)
        {
            var offset = i * 4;
            activityBytes[offset] = (byte)(world.Forest[i] * 255 / 100);
            activityBytes[offset + 1] = world.Town[i] == 0 ? (byte)0 : world.CultureAt(i) switch
            {
                Settlement.Hamlet => (byte)16,
                Settlement.Farming => (byte)50,
                _ => (byte)(world.Town[i] * 255 / 4)
            };
            activityBytes[offset + 2] = world.BlessedUntil[i] > world.Tick ? (byte)255 : (byte)0;
            activityBytes[offset + 3] = world.Farms[i] ? (byte)255 : (byte)0;
        }
        activity.SetData(Biosphere.Width, Biosphere.Height, false, Image.Format.Rgba8, activityBytes);
        activityMap.Update(activity);
        lastFrame = world.Tick;
    }

    public void Update(Biosphere world, double dt, double elapsed, bool rotating, int hover, Blessing? power, bool markers = true)
    {
        if (lastFrame != world.Tick) Refresh(world);
        if (routeAge < 1.35f) ApproachSettlement((float)dt);
        else
        {
            routeAge += (float)dt;
            if (rotating) longitude += (float)dt * 1.02f;
        }
        land.SetShaderParameter("route_age", route && markers && power == null ? routeAge : 8f);
        var beacon = world.PreferredSite >= 0 ? world.PreferredSite : world.Camp;
        land.SetShaderParameter("visitor_count", markers ? visitors : 0);
        land.SetShaderParameter("camp_site", markers && beacon >= 0 ? CellNormal(beacon) : Vector3.Zero);
        distance = Mathf.Lerp(distance, desired, 1 - Mathf.Exp(-9 * (float)dt));
        camera.Position = Center * distance;
        camera.LookAt(Vector3.Zero, Vector3.Up);
        // The sun is anchored to a separate, slow visual clock so the two-second game days never flash.
        var sunlight = PositionAt(79f - (float)(elapsed % 420) * 360 / 420, 23.4f * Mathf.Cos((float)(elapsed * .002)));
        pulseAge += (float)dt;
        land.SetShaderParameter("pulse", pulseAge);
        space.SetShaderParameter("sun", camera.Basis.Inverse() * sunlight);
        space.SetShaderParameter("distance_to_center", distance);
        land.SetShaderParameter("sunlight", sunlight);
        land.SetShaderParameter("time_s", (float)elapsed);
        land.SetShaderParameter("cloudy", ShowClouds);
        clouds.Visible = ShowClouds;
        sky.SetShaderParameter("sunlight", sunlight);
        sky.SetShaderParameter("time_s", (float)elapsed);
        var mark = !markers ? -1 : power.HasValue ? hover : Selected;
        var tint = power.HasValue && !world.CanApply(power.Value, mark) ? new Color("ff765d") : power switch
        {
            Blessing.Rain => new Color("8ee5ff"),
            Blessing.Village => new Color("ffd181"),
            _ => new Color("87ffb3")
        };
        land.SetShaderParameter("marker", tint);
        land.SetShaderParameter("reach", power.HasValue && world.CanApply(power.Value, mark) ?
            power.Value switch { Blessing.Rain => 3f, Blessing.Forest => 2f, _ => 0f } : 0f);
        land.SetShaderParameter("focus", mark < 0 ? 0f : .86f);
        land.SetShaderParameter("target", mark < 0 ? Vector3.Zero : power.HasValue ? CellNormal(mark) : Focus);
    }
}
