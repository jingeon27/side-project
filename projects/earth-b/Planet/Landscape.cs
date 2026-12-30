using EarthB.Session;
using Godot;

namespace EarthB.Planet;

// The globe uses measured elevation. A meadow is a playable interpretation of one coarse cell.
// Its outer ridges sample the surrounding relief. The walkable foreground uses a deterministic finer scale.
internal sealed class Landscape
{
    public const float TownX = 12, TownZ = -15;
    private readonly FastNoiseLite noise;
    private readonly Vector2 region;
    private readonly float basin;
    private readonly int seed;
    public float Dryness { get; }
    public float Snowline { get; }
    public ShaderMaterial Material { get; }
    public int Seed => seed;
    public static float PathX(float z) => 6.6f - .37f * z + 1.7f * Mathf.Sin(z * .23f);
    public static float RoadDistance(float x, float z) => Mathf.Abs(x - PathX(z));
    public static float Clearing(float x, float z) => Mathf.Sqrt((x - TownX) * (x - TownX) + (z - TownZ) * (z - TownZ));

    public Landscape(Biosphere world, int cell)
    {
        seed = cell * 631 + world.Seed;
        region = Orbit.Coordinates(Orbit.CellNormal(cell));
        basin = PlanetTerrain.Elevation(region.X, region.Y);
        noise = new FastNoiseLite { Seed = seed, Frequency = .021f, FractalOctaves = 5, FractalGain = .52f };
        Dryness = Mathf.Clamp((55 - world.Terrain.Fertility(cell)) / 40f, 0, .85f);
        Snowline = Math.Clamp(38 - Math.Abs(region.Y) * .40f - basin * .002f, 10, 60);
        Material = Shader("ground");
        Material.SetShaderParameter("grass", Atlas("aerial_grass_rock_diff"));
        Material.SetShaderParameter("gravel", Atlas("rocky_terrain_02_diff"));
        Material.SetShaderParameter("crag", Atlas("rock_face_03_diff"));
        Material.SetShaderParameter("rugged", Atlas("rock_face_03_nor_gl"));
        Material.SetShaderParameter("snowline", Snowline);
        Material.SetShaderParameter("dryness", Dryness);
    }

    public static Texture2D Atlas(string name) => GD.Load<Texture2D>($"res://Atlas/{name}_1k.jpg");
    public static ShaderMaterial Shader(string name) => new() { Shader = GD.Load<Shader>($"res://Graphics/{name}.gdshader") };

    public float Height(float x, float z)
    {
        var r = Mathf.Sqrt(x * x + z * z);
        var hills = Mathf.SmoothStep(16, 67, r);
        var high = Mathf.SmoothStep(55, 148, r);
        var ridge = 1 - Mathf.Abs(noise.GetNoise2D(x * .77f - 260, z * .83f + 102));
        var raw = noise.GetNoise2D(x, z);
        var bench = 2.16f + .7f * raw + .28f * Mathf.Sin(.26f * x + .09f * z) + 1.25f * Mathf.SmoothStep(13, 34, r);
        var plateau = 1 - Mathf.SmoothStep(12, 26, Clearing(x, z));
        var rock = MathF.Pow(ridge, 2.3f);
        var relief = high == 0 ? 0 : PlanetTerrain.Elevation(region.X + x * .014, region.Y - z * .014);
        var massif = high * (21 + Mathf.Clamp((relief - basin) * .011f, -12, 26) + 23 * raw + rock * 32);
        var bluffs = hills * (2.8f + 5.4f * raw + 6.8f * rock) + massif * .62f;
        var coast = (x + 31 + .23f * z + 5 * noise.GetNoise2D(x + 132, z - 9)) / 25f;
        var shore = Mathf.Sqrt(coast * coast + Mathf.Pow((z + 14) / 38, 2));
        var lake = (1 - Mathf.SmoothStep(.62f, 1.19f, shore));
        var field = bench + bluffs - lake * (7 + bluffs * .9f) + noise.GetNoise2D(x * 3, z * 3) * (.29f + hills * .48f);
        return Mathf.Lerp(field, 3.25f + .049f * (TownZ - z) + .021f * x + .34f * raw, plateau);
    }

    public ArrayMesh Terrain()
    {
        // A denser grid near the camera gives the lakeside and footpaths an accurate silhouette.
        const int half = 190, side = half * 2 + 1;
        static float Width(float k) => k * .385f + Mathf.Sign(k) * Mathf.Pow(Mathf.Abs(k) / half, 5) * 345;
        var v = new Vector3[side * side];
        var normals = new Vector3[v.Length];
        var colors = new Color[v.Length];
        var uv = new Vector2[v.Length];
        var triangles = new int[(side - 1) * (side - 1) * 6];
        var n = 0;
        for (var j = 0; j < side; j++)
            for (var i = 0; i < side; i++)
            {
                var k = j * side + i;
                var x = Width(i - half);
                var z = Width(j - half);
                v[k] = new Vector3(x, Height(x, z), z);
                var path = RoadDistance(x, z) + Math.Max(0, -z - 17);
                colors[k] = new Color(.66f + .32f * noise.GetNoise2D(x * 2, z * 2), Mathf.Min(1, path * .35f), 0);
                uv[k] = new Vector2(x, z);
                if (i == 0 || j == 0) continue;
                triangles[n++] = k - side - 1; triangles[n++] = k - side; triangles[n++] = k;
                triangles[n++] = k - side - 1; triangles[n++] = k; triangles[n++] = k - 1;
            }
        for (var j = 0; j < side; j++)
            for (var i = 0; i < side; i++)
            {
                var k = j * side + i;
                var a = v[Math.Min(side - 1, i + 1) + j * side] - v[Math.Max(0, i - 1) + j * side];
                var b = v[i + Math.Min(side - 1, j + 1) * side] - v[i + Math.Max(0, j - 1) * side];
                normals[k] = b.Cross(a).Normalized();
            }
        var arrays = new Godot.Collections.Array();
        arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex] = v;
        arrays[(int)Mesh.ArrayType.Normal] = normals;
        arrays[(int)Mesh.ArrayType.Color] = colors;
        arrays[(int)Mesh.ArrayType.TexUV] = uv;
        arrays[(int)Mesh.ArrayType.Index] = triangles;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
        mesh.SurfaceSetMaterial(0, Material);
        return mesh;
    }
}
