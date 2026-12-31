using Godot;
using static Godot.Mathf;

namespace EarthB.Planet;

// Longitudinal sections in metres: nose to caudal peduncle, half-width,
// half-height, centre line. The tail and lateral fins hinge in the vertex shader.
internal static class Trout
{
    private static readonly Vector4[] Body =
    [
        new(-.266f,.003f,.003f,-.009f), new(-.249f,.021f,.017f,-.007f),
        new(-.216f,.032f,.035f,-.001f), new(-.171f,.045f,.052f,.001f),
        new(-.133f,.051f,.061f,.002f), new(-.071f,.054f,.069f,.002f),
        new(-.011f,.051f,.069f,.002f), new(.057f,.043f,.060f,.004f),
        new(.11f,.032f,.044f,.004f), new(.155f,.023f,.031f,.005f),
        new(.204f,.014f,.021f,.004f), new(.228f,.009f,.022f,.003f)
    ];

    public static ArrayMesh Mayfly()
    {
        using var tool = new SurfaceTool();
        tool.Begin(Godot.Mesh.PrimitiveType.Triangles);
        tool.SetMaterial(new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            Roughness = .37f
        });
        void Point(float x, float y, float z, Color color)
        {
            tool.SetNormal(Vector3.Up);
            tool.SetColor(color);
            tool.AddVertex(new Vector3(x, y, z));
        }
        for (var side = -1; side <= 1; side += 2)
        {
            var body = new Color("44290d");
            var wing = new Color("badecb");
            Point(0,0,-.026f,body); Point(.008f*side,0,0,body); Point(0,.01f,.032f,body);
            Point(0,0,-.008f,body); Point(.034f*side,.024f,-.014f,wing); Point(.025f*side,.018f,.018f,wing);
        }
        return tool.Commit();
    }

    public static ArrayMesh Mesh(ShaderMaterial material)
    {
        using var shape = new SurfaceTool();
        shape.Begin(Godot.Mesh.PrimitiveType.Triangles);
        shape.SetMaterial(material);
        void V(Vector3 p, Vector3 normal, Color tone, float detail = 0)
        {
            shape.SetNormal(normal);
            shape.SetColor(tone.SrgbToLinear());
            shape.SetUV(new Vector2(detail, 0));
            shape.AddVertex(p);
        }
        const int sides = 16;
        void Ring(int i, int n)
        {
            var r = Body[i];
            var a = Tau * n / sides;
            var point = new Vector3(Cos(a) * r.Y, r.W + Sin(a) * r.Z, r.X);
            var from = Body[Math.Max(0, i - 1)];
            var to = Body[Math.Min(Body.Length - 1, i + 1)];
            var slope = (from.Z - to.Z) / (to.X - from.X);
            V(point, new Vector3(Cos(a), .78f * Sin(a), slope).Normalized(), Colors.White);
        }
        for (var i = 0; i < Body.Length - 1; ++i)
        for (var n = 0; n < sides; n++)
        {
            Ring(i,n); Ring(i+1,n); Ring(i+1,n+1);
            Ring(i,n); Ring(i+1,n+1); Ring(i,n+1);
        }
        void Fin(Vector3 anchor, Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            var normal = (b - anchor).Cross(a - anchor).Normalized();
            V(anchor, normal, color.Darkened(.28f), 1); V(a, normal, color, 1); V(b, normal, color, 1);
            V(anchor, normal, color.Darkened(.28f), 1); V(b, normal, color, 1); V(c, normal, color, 1);
        }
        var smoke = new Color("766040");
        var copper = new Color("c57e41");
        Fin(new(0,.060f,-.035f), new(0,.115f,.011f), new(0,.074f,.069f), new(0,.048f,.061f), smoke);
        Fin(new(0,-.033f,.096f), new(0,-.064f,.131f), new(0,-.036f,.159f), new(0,-.016f,.155f), copper);
        for (var side = -1; side <= 1; side += 2)
        {
            Fin(new(0,0,.202f), new(0,.023f * side,.222f), new(0,.078f * side,.328f),
                new(0,0,.281f), smoke);
            Fin(new(.039f*side,-.02f,-.147f), new(.112f*side,-.044f,-.068f),
                new(.084f*side,-.05f,-.049f), new(.045f*side,-.037f,-.098f), copper);
            Fin(new(.016f*side,-.05f,.011f), new(.054f*side,-.082f,.083f),
                new(.026f*side,-.069f,.087f), new(.017f*side,-.048f,.057f), smoke);
            // Raised amber iris, pupil and catchlight.
            var normal = new Vector3(side, .22f, -.26f).Normalized();
            var center = new Vector3(.036f * side, .01f, -.209f);
            void Disc(float radius, Color color)
            {
                Vector3 Rim(float a) => center + radius * (Vector3.Up * Cos(a) + new Vector3(.26f*side,0,1) * Sin(a));
                for (var index = 0; index < 12; index++)
                {
                    V(center + normal * .001f, normal, color, 2);
                    V(Rim(index * Tau / 12), normal, color, 2);
                    V(Rim((index+1) * Tau / 12), normal, color, 2);
                }
                center += normal * .0014f;
            }
            Disc(.0104f, new Color("dbba6e"));
            Disc(.0069f, new Color("061317"));
            center += new Vector3(0,.0035f,-.0025f);
            Disc(.0018f, Colors.White);
        }
        return shape.Commit();
    }
}
