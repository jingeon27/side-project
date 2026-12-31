using Godot;
using static Godot.Mathf;

namespace EarthB.Planet;

// A single draw for the mineral bank, sedges, submerged ribbons and floating plants.
internal sealed class WaterMargin(Landscape ground)
{
    private readonly Random random = new(ground.Seed ^ 0x70ad);
    private readonly List<Vector3> points = [], normals = [];
    private readonly List<Vector2> tags = [];
    private readonly List<Color> colors = [];
    private readonly List<int> indices = [];
    private float R(float min, float max) => Lerp(min, max, random.NextSingle());
    private static Vector3 At(Vector2 point, float height) => new(point.X, height, point.Y);
    private static Vector3 Ray(float angle) => new(Cos(angle), 0, Sin(angle));

    public static ShaderMaterial? Plant(Node3D parent, Landscape ground) => new WaterMargin(ground).Create(parent);

    private void Vertex(Vector3 p, Vector3 n, Color color, int kind = 0, float flexibility = 0)
    {
        points.Add(p);
        normals.Add(n);
        tags.Add(new Vector2(kind, flexibility));
        colors.Add(color.SrgbToLinear());
    }

    private void Triangle(int a, int b, int c)
    {
        indices.Add(a); indices.Add(b); indices.Add(c);
    }

    private ShaderMaterial? Create(Node3D parent)
    {
        var pond = ground.Habitat == Biome.Savanna;
        var rock = ground.Habitat == Biome.Alpine || ground.Polar;
        var desert = ground.Habitat == Biome.Desert;
        var lilies = ground.Habitat is Biome.Meadow or Biome.Rainforest;
        for (var z = -45; z < 34; z++)
        for (var x = -45; x < 39; x++)
        {
            var p = new Vector2(x + R(-.48f,.48f), z + R(-.48f,.48f));
            if (pond && p.X > -10 && p.Y > 0 && p.Y < 8) continue;
            var h = ground.Bed.At(p);
            if (h < -1.6f || h > .44f) continue;
            var patch = Sin(p.X * .75f + p.Y * .91f) + Cos(p.Y * .57f - p.X * .85f);
            if (h > -.66f && (rock || patch < .1f) && random.NextSingle() < .56f)
            {
                for (var k = 0; k < 5; k++)
                {
                    var q = p + Vector2.FromAngle(R(0,Tau)) * R(.02f,.48f);
                    var size = R(.037f, rock ? .27f : .153f);
                    Stone(At(q,ground.Bed.At(q) - .019f), size, desert);
                }
            }
            if (rock) continue;
            if (h < -.62f && h > -1.37f && lilies && patch > .68f && random.NextSingle() < .5f)
            {
                Pad(p, random.NextSingle() < .22f);
                continue;
            }
            if (patch < (desert ? .47f : .08f) || h > .26f || h < -.94f) continue;
            var submerged = h < -.32f;
            var count = submerged ? 9 : 15;
            var height = submerged ? -h * .72f : R(.39f,.93f);
            for (var k = 0; k < count; k++)
            {
                var q = p + Vector2.FromAngle(R(0,Tau)) * R(.01f,.21f);
                var floor = ground.Bed.At(q);
                if (Abs(floor - h) > .23f) continue;
                Reed(At(q,floor - .08f), R(.62f,1.22f)*height, submerged, !submerged && k == 0);
            }
        }
        if (points.Count == 0) return null;
        var material = Landscape.Shader("bank");
        using var data = new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        data[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        data[(int)Mesh.ArrayType.TexUV] = tags.ToArray();
        data[(int)Mesh.ArrayType.Color] = colors.ToArray();
        data[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
        mesh.SurfaceSetMaterial(0, material);
        parent.AddChild(new MeshInstance3D
        {
            Mesh = mesh, ExtraCullMargin = .32f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
        return material;
    }

    private void Stone(Vector3 center, float radius, bool desert)
    {
        var hue = desert ? new Color("bb986f") : new Color("8b8c7e");
        hue = hue.Darkened(R(0,.46f));
        var phase = R(0,Tau);
        var tall = R(.49f,.82f);
        var start = points.Count;
        for (var n = 0; n < 7; n++)
        {
            var dir = Ray(phase + n * Tau / 7);
            var lower = dir * R(.88f,1.14f);
            Vertex(center + radius * (lower - .61f * Vector3.Up), dir, hue.Darkened(.35f));
            Vertex(center + radius * (lower * .86f + tall * Vector3.Up * R(.28f,.71f)),
                (dir + Vector3.Up * .89f).Normalized(), hue);
            var a = start + n * 2;
            var b = start + (n + 1) % 7 * 2;
            Triangle(a, b, a+1); Triangle(a+1, b, b+1); Triangle(a+1, b+1, start+14);
        }
        Vertex(center + Vector3.Up * (tall * radius), Vector3.Up, hue.Lightened(.1f));
    }

    private void Reed(Vector3 p, float height, bool submerged, bool seedHead)
    {
        var color = submerged ? new Color("58783c") : new Color("7e9534").Lerp(new Color("c0a052"), R(0,.47f));
        var direction = Ray(R(0,Tau));
        var cross = direction.Cross(Vector3.Up);
        var bend = seedHead ? .08f : R(.16f,.63f);
        var span = submerged ? .026f : seedHead ? .009f : R(.012f,.023f);
        for (var j = 0; j <= 4; j++)
        {
            var t = j * .25f;
            var point = p + height * (Vector3.Up * (t - .37f * bend * t * t) + direction * (t*t*bend));
            var edge = cross * span * (seedHead ? 1 : 1 - t*t);
            var normal = (Vector3.Up * bend * t - direction).Normalized();
            var tint = color.Darkened(.54f * (1 - t));
            var first = points.Count;
            Vertex(point - edge, normal, tint, 1, t*t);
            Vertex(point + edge, normal, tint, 1, t*t);
            if (j == 0) continue;
            Triangle(first-2, first, first-1); Triangle(first-1, first, first+1);
            if (seedHead && j == 4)
            {
                var head = new Color("724426");
                for (var side = 0; side < 4; side++)
                {
                    var u = Ray(side * Pi / 2);
                    var v = Ray((side+1) * Pi / 2);
                    var i = points.Count;
                    Vertex(point + u*.023f, u, head, 1, 1);
                    Vertex(point + v*.023f, v, head, 1, 1);
                    Vertex(point + u*.017f + Vector3.Up*.145f, u, head, 1, 1);
                    Vertex(point + v*.017f + Vector3.Up*.145f, v, head, 1, 1);
                    Triangle(i,i+1,i+2); Triangle(i+1,i+3,i+2);
                }
            }
        }
    }

    private void Pad(Vector2 center, bool bloom)
    {
        var p = At(center, .023f);
        var radius = R(.115f,.25f);
        var phase = R(0,Tau);
        var first = points.Count;
        Vertex(p,Vector3.Up,new Color("66932e"),2);
        for (var k = 0; k <= 21; k++)
        {
            var ray = Ray(phase + k * .28f);
            Vertex(p + ray * radius + Vector3.Up * R(.003f,.018f), Vector3.Up,
                new Color("457233").Lightened(k%2 * .037f), 2);
            if (k > 0) Triangle(first, first+k, first+k+1);
        }
        if (!bloom) return;
        p += Vector3.Up * .032f;
        for (var k = 0; k < 14; k++)
        {
            var dir = Ray(k * 2.4f);
            var side = dir.Cross(Vector3.Up) * .024f;
            var mid = p + .048f * dir + .03f * Vector3.Up;
            var i = points.Count;
            Vertex(p,Vector3.Up,new Color("f7a128"),2);
            Vertex(mid - side,Vector3.Up,new Color("fed8cf"),2);
            Vertex(mid + side,Vector3.Up,new Color("fed8cf"),2);
            Vertex(p + .079f * dir + .083f * Vector3.Up,Vector3.Up,Colors.White,2);
            Triangle(i,i+1,i+2); Triangle(i+1,i+3,i+2);
        }
    }
}
