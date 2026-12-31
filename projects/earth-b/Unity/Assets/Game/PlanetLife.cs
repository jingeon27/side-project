using System.Collections.Generic;
using EarthB.Session;
using UnityEngine;
using UnityEngine.Rendering;

namespace EarthB.Game
{
    internal sealed class PlanetLife
    {
        private sealed class Group
        {
            public readonly Mesh Mesh;
            public readonly List<Matrix4x4> Locations = new List<Matrix4x4>();
            public Group(Mesh mesh) { Mesh = mesh; }
        }

        private readonly Group[] groups =
        {
            new Group(PlanetModels.Tree(false)), new Group(PlanetModels.Tree(true)),
            new Group(PlanetModels.House(false)), new Group(PlanetModels.House(true)),
            new Group(PlanetModels.Farm())
        };
        private readonly Matrix4x4[] batch = new Matrix4x4[1023];
        private readonly PlanetSurface surface;
        private readonly Biosphere world;
        private readonly Material material;
        private int last = -1;

        public PlanetLife(PlanetSurface surface, Biosphere world, Material material)
        {
            this.surface = surface;
            this.world = world;
            this.material = material;
            material.enableInstancing = SystemInfo.supportsInstancing;
        }

        public void Invalidate() => last = -1;

        private void Refresh()
        {
            if (last == world.Tick / 4) return;
            last = world.Tick / 4;
            foreach (var group in groups) group.Locations.Clear();
            for (var i = 0; i < world.Town.Length; i++)
            {
                var town = world.Town[i];
                var farm = world.Farms[i];
                var count = town > 0 ? town * 2 + 1 : farm ? 4 : world.Forest[i] / 10;
                if (count == 0) continue;
                var x = i % Biosphere.Width;
                var y = i / Biosphere.Width;
                for (var j = 0; j < count; j++)
                {
                    var random = EarthB.Core.Draw.At(world.Seed, 0, i, j, 920);
                    // The first building always occupies the habitable sample at the cell center.
                    var site = (4 + j * 5) % 9;
                    var u = .5f + (site % 3 - 1) * .294f;
                    var v = .5f + (site / 3 - 1) * .294f;
                    if (farm)
                    {
                        u = .27f + (j % 2) * .46f;
                        v = .27f + (j / 2) * .46f;
                    }
                    else if (town == 0)
                    {
                        u = .04f + (random & 255) / 277f;
                        v = .04f + ((random >> 8) & 255) / 277f;
                    }
                    var position = surface.Position(x + u, y + v);
                    if (position.sqrMagnitude <= PlanetSurface.Radius * PlanetSurface.Radius) continue;
                    var axis = position.normalized;
                    var heading = farm ? 0 : town > 0 ? (random % 4) * 90f : random % 360;
                    var rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.up, axis), axis)
                        * Quaternion.Euler(0, heading, 0);
                    var kind = farm ? 4 : town > 0 ? (j == 0 && town >= 3 ? 3 : 2)
                        : (Mathf.Abs(axis.y) > .66f || random % 3 == 0 ? 1 : 0);
                    var size = farm ? .20f : town > 0 ? .127f : .074f + ((random >> 16) & 255) * .00029f;
                    groups[kind].Locations.Add(Matrix4x4.TRS(position, rotation, Vector3.one * size));
                }
            }
        }

        public void Draw(Camera camera)
        {
            Refresh();
            var eye = camera.transform.position;
            var instanced = material.enableInstancing;
            var cutoff = PlanetSurface.Radius * (PlanetSurface.Radius - .55f);
            foreach (var group in groups)
            {
                var used = 0;
                void Submit()
                {
                    if (used == 0) return;
                    Graphics.DrawMeshInstanced(group.Mesh, 0, material, batch, used, null,
                        ShadowCastingMode.On, true, 0, camera, LightProbeUsage.Off);
                    used = 0;
                }
                foreach (var matrix in group.Locations)
                {
                    var point = new Vector3(matrix.m03, matrix.m13, matrix.m23);
                    if (Vector3.Dot(eye, point) < cutoff) continue;
                    if (!instanced) { Graphics.DrawMesh(group.Mesh, matrix, material, 0, camera); continue; }
                    batch[used++] = matrix;
                    if (used == batch.Length) Submit();
                }
                Submit();
            }
        }

        public void Dispose()
        {
            foreach (var group in groups) Object.Destroy(group.Mesh);
        }
    }
}
