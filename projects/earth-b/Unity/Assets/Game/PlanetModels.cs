using System;
using System.Collections.Generic;
using UnityEngine;

namespace EarthB.Game
{
    // Build reusable silhouettes with per-vertex gradients. Every visible tree and roof is real geometry.
    internal sealed class PlanetModels
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<int> indices = new List<int>();

        private void Tier(Vector3 p, Vector2 lower, Vector2 upper, float height, Color bottom, Color top,
            int sides = 9, float irregularity = 0)
        {
            var start = vertices.Count;
            for (var i = 0; i < sides; i++)
            {
                var angle = Mathf.PI * (2 * i + 1) / sides;
                var factor = (1 + irregularity * Mathf.Sin(31 * i + p.y)) * (sides == 4 ? 1.414214f : 1);
                var x = Mathf.Sin(angle) * factor;
                var z = Mathf.Cos(angle) * factor;
                var outer = p + new Vector3(x * lower.x, irregularity * Mathf.Sin(7 * i) * .24f, z * lower.y);
                var inner = p + new Vector3(x * upper.x, height, z * upper.y);
                vertices.Add(outer);
                vertices.Add(inner);
                colors.Add(bottom);
                colors.Add(top);
                var a = start + i * 2;
                var b = start + ((i + 1) % sides) * 2;
                Face(a, b, a + 1);
                Face(a + 1, b, b + 1);
                if (i > 0 && i < sides - 1)
                {
                    Face(start, b, a);
                    Face(start + 1, a + 1, b + 1);
                }
            }
        }

        private void Face(int a, int b, int c)
        {
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }

        private static Color Paint(int rgb) =>
            new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);

        private void Box(float x, float y, float z, float dx, float dy, float dz, int paint)
        {
            var span = new Vector2(dx / 2, dz / 2);
            var color = Paint(paint);
            Tier(new Vector3(x, y, z), span, span, dy, color * .77f, color, 4);
        }

        private Mesh Finish(string label)
        {
            var mesh = new Mesh { name = label };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            return mesh;
        }

        public static Mesh Tree(bool pine)
        {
            var model = new PlanetModels();
            model.Tier(Vector3.down * .09f, Vector2.one * .066f, Vector2.one * .032f, .75f,
                Paint(0x492a21), Paint(0x88523a), 6);
            if (pine)
            {
                for (var i = 0; i < 4; i++)
                {
                    var baseColor = Color.Lerp(Paint(0x12504b), Paint(0x479963), i / 3f);
                    model.Tier(Vector3.up * (.18f + i * .185f), Vector2.one * (.32f - .047f * i),
                        Vector2.one * .025f, .42f - i * .015f, baseColor, Paint(0x99cf72), 10, .17f);
                }
            }
            else
            {
                for (var i = 0; i < 6; i++)
                {
                    var angle = 2.4f * i;
                    var r = i == 5 ? 0 : .18f;
                    var pos = new Vector3(r * Mathf.Sin(angle), i == 5 ? .55f : .27f + .07f * (i % 3), r * Mathf.Cos(angle));
                    var middle = Color.Lerp(Paint(0x398255), Paint(0x8aba48), i / 6f);
                    model.Tier(pos, Vector2.one * .105f, Vector2.one * .26f, .21f, Paint(0x27634a), middle, 7, .12f);
                    model.Tier(pos + Vector3.up * .21f, Vector2.one * .26f, Vector2.one * .119f, .23f, middle,
                        Color.Lerp(middle, Paint(0xd4ea78), .6f), 7, .12f);
                }
            }
            return model.Finish(pine ? "Silver fir" : "Green oak");
        }

        public static Mesh House(bool tower)
        {
            var model = new PlanetModels();
            var roof = tower ? 1.13f : .54f;
            var width = tower ? .54f : .82f;
            model.Box(0, -.18f, 0, width + .045f, .3f, .66f, 0x766456);
            model.Box(0, .09f, 0, width, roof - .09f, .61f, 0xffdb95);
            for (var side = -1; side <= 1; side += 2)
            {
                model.Box(0, .095f, side * .31f, .145f, .27f, .04f, 0x804832);
                for (var k = -1; k <= 1; k += 2)
                {
                    var x = k * width * .305f;
                    model.Box(x, roof - .27f, side * .31f, .118f, .15f, .022f, 0x4c3532);
                    model.Box(x, roof - .25f, side * .33f, .082f, .108f, .02f, 0xffc54c);
                    model.Box(k * (width / 2 - .018f), .1f, side * .29f, .055f, roof - .1f, .055f, 0x78482e);
                }
            }
            model.Tier(Vector3.up * (roof - .025f), new Vector2(width * .63f, .415f),
                tower ? Vector2.one * .022f : new Vector2(.385f, .035f),
                tower ? .61f : .34f, Paint(tower ? 0x29405d : 0x913e32), Paint(tower ? 0x517399 : 0xec814a), 4);
            if (tower)
            {
                model.Box(0, roof + .5f, 0, .034f, .4f, .034f, 0x493c32);
                model.Box(.145f, roof + .75f, 0, .26f, .135f, .018f, 0xec6630);
            }
            else model.Box(-.235f, .56f, -.12f, .118f, .33f, .113f, 0xd19a75);
            return model.Finish(tower ? "Bell tower" : "Tile roof");
        }

        public static Mesh Farm()
        {
            var field = new PlanetModels();
            field.Box(0, -.11f, 0, .94f, .132f, .92f, 0x977439);
            for (var i = 0; i < 7; i++)
                field.Box(.122f * (i - 3), .013f, 0, .083f, .067f, .84f, i % 2 == 0 ? 0xebbc4a : 0xc8a535);
            return field.Finish("Terraced grain");
        }
    }
}
