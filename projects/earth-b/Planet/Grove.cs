using Godot;
using static EarthB.Planet.Landscape;

namespace EarthB.Planet;

// One shared canopy, grass tuft or flower mesh is drawn as a batch. No scene nodes per blade.
internal sealed class Grove(Node3D root, Landscape surface)
{
    private readonly Random dice = new(surface.Seed);
    private readonly ShaderMaterial needles = Shader("needles"), grass = Shader("meadow");
    private readonly List<MultiMesh> thickets = new();
    private readonly List<Transform3D> pines = new();
    private int permanent;
    private float R(float min, float max) => min + (max - min) * dice.NextSingle();
    private static Vector3 Radial(float angle) => new(Mathf.Cos(angle), 0, Mathf.Sin(angle));

    private MultiMesh Batch(Mesh mesh, List<Transform3D> items, bool shadow = true)
    {
        var batch = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = items.Count };
        for (var i = 0; i < items.Count; i++) batch.SetInstanceTransform(i, items[i]);
        root.AddChild(new MultiMeshInstance3D
        {
            Multimesh = batch,
            CastShadow = shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off
        });
        return batch;
    }

    public void Grow(int forest)
    {
        foreach (var batch in thickets)
            batch.VisibleInstanceCount = permanent + (pines.Count - permanent) * Math.Clamp(forest, 0, 100) / 100;
    }

    public void Animate(float elapsed)
    {
        grass.SetShaderParameter("wind", elapsed);
        needles.SetShaderParameter("wind", elapsed);
    }

    public void Plant()
    {
        needles.SetShaderParameter("twig", Atlas("fir_tree_01_twig_diff"));
        needles.SetShaderParameter("mask_tex", Atlas("fir_tree_01_twig_alpha"));
        grass.SetShaderParameter("drought", surface.Dryness);
        var trunks = new CylinderMesh
        {
            BottomRadius = .19f,
            TopRadius = .055f,
            Height = 6.7f,
            RadialSegments = 7,
            Rings = 1,
            Material = new StandardMaterial3D { AlbedoColor = new Color("593f2c"), Roughness = 1 }
        };
        var rocks = new List<Transform3D>();
        var tufts = new List<Transform3D>();
        var blooms = new List<Transform3D>[] { new(), new(), new() };
        for (var i = 0; i < 65000; i++)
        {
            var x = R(-30, 30);
            var z = R(-29, 30);
            var height = surface.Height(x, z);
            if (height < 1.07f || RoadDistance(x, z) < R(.9f, 1.44f) || Clearing(x, z) < 10f) continue;
            var at = new Vector3(x, height - .05f, z);
            var scale = R(.38f, 1.22f);
            tufts.Add(new Transform3D(new Basis(Vector3.Up, R(0, 6.28f)).Scaled(new Vector3(scale, R(.51f, 1.28f), scale)), at));
            if (i % 8 == 0 && Mathf.Sin(.9f * x + .36f * z) + Mathf.Sin(z * 1.86f) > .49f)
                blooms[dice.Next(3)].Add(new Transform3D(new Basis(Vector3.Up, x).Scaled(Vector3.One * R(.53f, 1.28f)), at));
        }
        Batch(GrassMesh(), tufts, false);
        for (var i = 0; i < 3; i++) Batch(Flowers(i), blooms[i], false);

        void Tree(float x, float z, float size)
        {
            var height = surface.Height(x, z);
            pines.Add(new Transform3D(new Basis(Vector3.Up, R(0, Mathf.Tau)).Scaled(Vector3.One * size), new Vector3(x, height - .18f, z)));
        }
        for (var i = 0; i < 1400; i++)
        {
            var x = R(-103, 103);
            var z = R(-95, 90);
            var y = surface.Height(x, z);
            if (x * x + z * z < 18 * 18 || y < .6f || y > surface.Snowline - 2 || Clearing(x, z) < 15) continue;
            if ((i % 4 == 0 && y < 8f) || y < 1.6f)
            {
                var scale = R(.28f, 1.8f);
                rocks.Add(new Transform3D(new Basis(Vector3.Up, R(0, 6.28f)).Scaled(new Vector3(scale, scale * R(.65f, 1.8f), scale * R(.57f, .95f))), new Vector3(x, y - .35f, z)));
            }
            if (y > 1.15f && Mathf.Sin(x * .13f) + Mathf.Sin(.18f * z - .17f * x) > -.1f) Tree(x, z, R(.49f, 1.36f));
        }
        Tree(10.5f, 5, 1.23f); Tree(12, 10, 1.6f); Tree(-8, 5, 1.42f); Tree(-8.4f, -3, .87f);
        permanent = pines.Count;
        for (var i = 0; i < 175; i++)
        {
            var a = R(0, Mathf.Tau);
            var d = R(11, 40);
            var x = d * Mathf.Cos(a); var z = d * Mathf.Sin(a);
            if (surface.Height(x, z) > .74f && Clearing(x, z) > 13 && (z < 0 || MathF.Abs(x) > 9) && RoadDistance(x, z) > 2) Tree(x, z, R(.46f, 1.14f));
        }
        var trunkTransforms = pines.Select(p => p.TranslatedLocal(Vector3.Up * 3.35f)).ToList();
        thickets.Add(Batch(trunks, trunkTransforms));
        thickets.Add(Batch(Canopy(), pines));
        var stone = new SphereMesh
        {
            RadialSegments = 9,
            Rings = 4,
            Radius = 1,
            Height = 1.28f,
            Material = new StandardMaterial3D { AlbedoTexture = Atlas("rock_face_03_diff"), AlbedoColor = new Color("aebec4"), Roughness = 1 }
        };
        Batch(stone, rocks);
    }

    private ArrayMesh GrassMesh()
    {
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetMaterial(grass);
        for (var n = 0; n < 11; n++)
        {
            var axis = Radial(n * 2.4f);
            var start = axis * R(.01f, .22f);
            var width = axis.Cross(Vector3.Up) * R(.015f, .039f);
            var end = start + Vector3.Up * R(.22f, .55f) + axis * R(.13f, .32f);
            tool.SetColor(new Color(R(.61f, 1), R(.74f, 1), R(.48f, 1)));
            tool.SetNormal(Vector3.Up);
            tool.SetUV(Vector2.Zero); tool.AddVertex(start - width);
            tool.SetUV(Vector2.Right); tool.AddVertex(start + width);
            tool.SetUV(Vector2.Down); tool.AddVertex(end);
        }
        return tool.Commit();
    }

    private static ArrayMesh Flowers(int type)
    {
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetMaterial(new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            Roughness = .95f
        });
        var tint = new Color(new[] { "ff9c28", "f3f9ff", "ba82fa" }[type]);
        var top = Vector3.Up * (.46f + .053f * type);
        tool.SetNormal(Vector3.Up);
        tool.SetColor(new Color("659943")); tool.AddVertex(Vector3.Left * .009f);
        tool.AddVertex(Vector3.Right * .009f); tool.AddVertex(top);
        for (var j = 0; j < 7; j++)
        {
            var axis = Radial(j * Mathf.Tau / 7);
            var side = axis.Cross(Vector3.Up) * .037f;
            var tip = top + axis * .081f + Vector3.Up * .034f;
            tool.SetColor(new Color("ffad25")); tool.AddVertex(top);
            tool.SetColor(tint); tool.AddVertex(tip + side); tool.AddVertex(tip - side);
        }
        return tool.Commit();
    }

    private ArrayMesh Canopy()
    {
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetMaterial(needles);
        for (var level = 0; level < 17; level++)
        {
            var fraction = level / 17f;
            var y = 1.02f + fraction * 5.93f;
            var span = (1.94f - 1.42f * fraction) * R(.85f, 1.19f);
            var count = level > 13 ? 6 : 10;
            for (var j = 0; j < count; j++)
            {
                var axis = Radial(j * Mathf.Tau / count + level * 1.35f + R(-.16f, .16f));
                var length = span * R(.8f, 1.24f);
                var start = Vector3.Up * (y + R(-.15f, .15f));
                var end = start + axis * length + Vector3.Up * length * (fraction * .87f - .26f);
                var lateral = axis.Cross(Vector3.Up);
                tool.SetColor(new Color(.54f + fraction * .45f, .67f + fraction * .31f, .64f + fraction * .23f));
                for (var plane = 0; plane < 2; plane++)
                {
                    var wing = (plane == 0 ? lateral : (lateral * .59f + Vector3.Up * (j % 2 == 0 ? .71f : -.71f))) * length * .53f;
                    tool.SetNormal((Vector3.Up + axis * .76f).Normalized());
                    void Point(Vector3 p, float u, float v)
                    {
                        tool.SetUV(new Vector2(u, v));
                        tool.SetUV2(new Vector2(0, fraction));
                        tool.AddVertex(p);
                    }
                    Point(start - wing, .63f, .84f); Point(start + wing, .976f, .84f); Point(end + wing, .976f, .435f);
                    Point(start - wing, .63f, .84f); Point(end + wing, .976f, .435f); Point(end - wing, .63f, .435f);
                }
            }
        }
        return tool.Commit();
    }
}
