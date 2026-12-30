using EarthB.Session;
using UnityEngine;
using UnityEngine.Rendering;

namespace EarthB.Game
{
    // Longitude wraps at the Pacific seam. All meshes, camera pivots and picks share this orientation.
    internal sealed class PlanetSurface
    {
        public const float Radius = PlanetGrid.Radius;
        private const int Columns = PlanetGrid.Columns, Rows = PlanetGrid.Rows;
        private readonly float[] radii = new float[(Columns + 1) * (Rows + 1)];
        public readonly Mesh Land;
        public readonly Mesh Ocean;

        public PlanetSurface()
        {
            var land = new Vector3[radii.Length];
            var water = new Vector3[radii.Length];
            var normals = new Vector3[radii.Length];
            var uv = new Vector2[radii.Length];
            var indices = new int[Rows * Columns * 6];
            var at = 0;
            for (var j = 0; j <= Rows; j++)
            {
                var latitude = 90.0 - j * (180.0 / Rows);
                for (var i = 0; i <= Columns; i++)
                {
                    var longitude = i * (360.0 / Columns) - 180.0;
                    var id = j * (Columns + 1) + i;
                    var n = Direction((float)longitude, (float)latitude);
                    var elevation = PlanetTerrain.Elevation(longitude, latitude);
                    var height = PlanetGrid.Relief(elevation);
                    normals[id] = n;
                    radii[id] = Radius + height;
                    land[id] = radii[id] * n;
                    water[id] = Radius * n;
                    uv[id] = new Vector2(elevation / 6000f, (float)latitude / 90);
                    if (j == Rows || i == Columns) continue;
                    var next = id + Columns + 1;
                    indices[at++] = id;
                    indices[at++] = id + 1;
                    indices[at++] = next;
                    indices[at++] = next;
                    indices[at++] = id + 1;
                    indices[at++] = next + 1;
                }
            }
            Land = new Mesh { name = "Relief", indexFormat = IndexFormat.UInt32, vertices = land, uv = uv, triangles = indices };
            Land.RecalculateNormals();
            var smooth = Land.normals;
            for (var j = 0; j <= Rows; j++)
            {
                var start = j * (Columns + 1);
                smooth[start] = smooth[start + Columns] = (smooth[start] + smooth[start + Columns]).normalized;
                if (j == 0 || j == Rows)
                    for (var i = 0; i <= Columns; i++) smooth[start + i] = normals[start + i];
            }
            Land.normals = smooth;
            Ocean = new Mesh { name = "Sea level", indexFormat = IndexFormat.UInt32, vertices = water,
                uv = uv, normals = normals, triangles = indices };
        }

        public static Vector3 Direction(float longitude, float latitude)
        {
            var (x, y, z) = PlanetGrid.Direction(longitude, latitude);
            return new Vector3(x, y, z);
        }

        public static int Cell(Vector3 point) => PlanetGrid.Pick(point.x, point.y, point.z);

        // Interpolate the same triangle rendered by the GPU to keep models on the ground.
        public Vector3 Position(float x, float y)
        {
            var u = Mathf.Repeat(x / Biosphere.Width, 1);
            var v = Mathf.Clamp01(y / Biosphere.Height);
            var fx = u * Columns;
            var fy = v * Rows;
            var ix = Mathf.Min((int)fx, Columns - 1);
            var iy = Mathf.Min((int)fy, Rows - 1);
            var k = iy * (Columns + 1) + ix;
            var below = k + Columns + 1;
            var a = fx - ix;
            var b = fy - iy;
            var radius = a + b <= 1
                ? radii[k] * (1 - a - b) + radii[k + 1] * a + radii[below] * b
                : radii[below + 1] * (a + b - 1) + radii[below] * (1 - a) + radii[k + 1] * (1 - b);
            return Direction(360 * u - 180, 90 - 180 * v) * radius;
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(Land);
            UnityEngine.Object.Destroy(Ocean);
        }
    }
}
