using System.Collections.Generic;
using System.IO;
using EarthB.Session;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace EarthB.Game
{
    internal sealed class PlanetScene
    {
        private readonly GameObject root = new GameObject("Living Earth");
        private readonly List<Object> assets = new List<Object>();
        private readonly Camera camera;
        private readonly PlanetSurface surface;
        private readonly Biosphere world;
        private readonly PlanetLife life;
        private readonly Texture2D atlas;
        private readonly Texture2D coverage;
        private readonly Color32[] pixels;
        private readonly Light sun;
        private readonly Mesh rain;
        private readonly LineRenderer target;
        private readonly List<Vector3> streaks = new List<Vector3>();
        private readonly List<int> triangles = new List<int>();
        private readonly List<Color> streams = new List<Color>();
        private float seconds;
        private int lastWeather = -1;
        public readonly PlanetCamera Lens;
        public bool Clouds = true;

        public PlanetScene(Camera camera, Biosphere world)
        {
            this.camera = camera;
            this.world = world;
            surface = new PlanetSurface();
            Lens = new PlanetCamera(camera, surface);
            atlas = Texture(PlanetGrid.Textures[0]);
            atlas.wrapModeV = TextureWrapMode.Clamp;
            pixels = new Color32[Biosphere.Width * Biosphere.Height];
            coverage = Keep(new Texture2D(Biosphere.Width, Biosphere.Height, TextureFormat.RGBA32, false, true));
            coverage.wrapModeV = TextureWrapMode.Clamp;
            var ground = ShaderMaterial("EarthGround");
            ground.mainTexture = atlas;
            ground.SetTexture("_Grass", Texture(PlanetGrid.Textures[1]));
            ground.SetTexture("_Rock", Texture(PlanetGrid.Textures[2]));
            ground.SetTexture("_Life", coverage);
            var land = Model("Continents", surface.Land, ground);
            land.AddComponent<MeshCollider>().sharedMesh = surface.Land;
            var ocean = Model("Ocean", surface.Ocean, ShaderMaterial("EarthOcean"));
            ocean.AddComponent<SphereCollider>().radius = PlanetSurface.Radius;
            var air = Model("Cloud layer", surface.Ocean, ShaderMaterial("EarthAir"));
            air.transform.localScale = Vector3.one * 1.044f;
            RenderSettings.skybox = ShaderMaterial("EarthSky");
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.62f, .72f, .83f);
            RenderSettings.ambientEquatorColor = new Color(.31f, .45f, .53f);
            RenderSettings.ambientGroundColor = new Color(.31f, .30f, .39f);
            sun = Child("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, .925f, .77f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowNormalBias = .18f;
            sun.shadowBias = .025f;
            RenderSettings.sun = sun;
            QualitySettings.antiAliasing = 4;
            QualitySettings.shadowDistance = 42;
            QualitySettings.shadows = ShadowQuality.All;
            // A serialized instanced material keeps the GPU variant alive during player shader stripping.
            var village = Keep(new Material(Resources.Load<Material>("EarthVillageInstances")));
            life = new PlanetLife(surface, world, village);
            rain = Keep(new Mesh { name = "Weather", indexFormat = IndexFormat.UInt32 });
            rain.MarkDynamic();
            var drops = ShaderMaterial("EarthRain");
            Model("Rainfall", rain, drops);
            target = Child("Target").AddComponent<LineRenderer>();
            target.useWorldSpace = true;
            target.loop = true;
            target.positionCount = 40;
            target.sharedMaterial = drops;
            target.shadowCastingMode = ShadowCastingMode.Off;
            target.enabled = false;
        }

        private T Keep<T>(T asset) where T : Object { assets.Add(asset); return asset; }

        private Texture2D Texture(string file)
        {
            var atlasTile = Keep(new Texture2D(2, 2, TextureFormat.RGB24, true));
            var source = Path.Combine(Application.streamingAssetsPath, file);
            if (!atlasTile.LoadImage(File.ReadAllBytes(source), true)) throw new InvalidDataException("Invalid texture: " + file);
            atlasTile.anisoLevel = 6;
            return atlasTile;
        }

        private Material ShaderMaterial(string name)
        {
            var shader = Resources.Load<Shader>(name);
            if (shader == null) throw new FileNotFoundException("Missing Unity shader: " + name);
            return Keep(new Material(shader));
        }

        private GameObject Child(string name)
        {
            var result = new GameObject(name);
            result.transform.SetParent(root.transform, false);
            return result;
        }

        private GameObject Model(string name, Mesh mesh, Material material)
        {
            var model = Child(name);
            model.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = model.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (mesh != surface.Land) renderer.shadowCastingMode = ShadowCastingMode.Off;
            return model;
        }

        public void SetVisible(bool show)
        {
            root.SetActive(show);
            camera.clearFlags = show ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            camera.cullingMask = show ? -1 : 0;
        }

        public void Invalidate()
        {
            lastWeather = -1;
            life.Invalidate();
        }

        public void Update(float dt, bool orbit, bool paused)
        {
            Lens.Place(dt, orbit);
            if (!paused) seconds += dt;
            var toSun = (camera.transform.position.normalized + .74f * camera.transform.up - .82f * camera.transform.right).normalized;
            sun.transform.rotation = Quaternion.LookRotation(-toSun);
            Shader.SetGlobalVector("_EarthLight", toSun);
            Shader.SetGlobalFloat("_EarthTime", seconds);
            Shader.SetGlobalFloat("_EarthClose", Lens.NearView);
            Shader.SetGlobalFloat("_EarthClouds", Clouds ? 1 : 0);
            if (world.Tick != lastWeather) RefreshWeather();
            life.Draw(camera);
        }

        private void RefreshWeather()
        {
            lastWeather = world.Tick;
            streaks.Clear();
            triangles.Clear();
            streams.Clear();
            for (var i = 0; i < pixels.Length; i++)
            {
                var raining = world.RainUntil[i] > world.Tick;
                pixels[i] = new Color32((byte)(world.Moisture[i] * 255 / 100),
                    (byte)(world.Forest[i] * 255 / 100), raining ? (byte)255 : (byte)0, 255);
                if (!raining) continue;
                var local = world.BlessedUntil[i] > world.Tick;
                for (var j = 0; j < (local ? 17 : 5); j++)
                {
                    var variation = EarthB.Core.Draw.At(world.Seed, 0, i, j, 921);
                    var pos = surface.Position(i % Biosphere.Width + (variation & 255) / 256f,
                        i / Biosphere.Width + ((variation >> 8) & 255) / 256f);
                    if (pos.sqrMagnitude < PlanetSurface.Radius * PlanetSurface.Radius) continue;
                    var up = pos.normalized;
                    var width = Vector3.Cross(up, Vector3.up).normalized * .009f;
                    var start = streaks.Count;
                    var phase = ((variation >> 16) & 255) / 256f;
                    var color = new Color(phase, local ? 1 : 0, 0, 1);
                    streaks.Add(pos - width);
                    streaks.Add(pos + width);
                    streaks.Add(pos + .14f * up + width * 2);
                    for (var k = 0; k < 3; k++) { triangles.Add(start + k); streams.Add(color); }
                }
            }
            coverage.SetPixels32(pixels);
            coverage.Apply(false);
            rain.Clear();
            if (streaks.Count == 0) return;
            rain.SetVertices(streaks);
            rain.SetColors(streams);
            rain.SetTriangles(triangles, 0);
            rain.bounds = new Bounds(Vector3.zero, Vector3.one * 24);
        }

        public void Highlight(int cell, bool allowed)
        {
            target.enabled = cell >= 0;
            if (cell < 0) return;
            target.startColor = target.endColor = allowed ? new Color(.72f, 1f, 1f) : new Color(1f, .45f, .42f);
            target.widthMultiplier = Mathf.Lerp(.033f, .006f, Lens.NearView);
            for (var j = 0; j < target.positionCount; j++)
            {
                var angle = j * (Mathf.PI * 2 / target.positionCount);
                var pos = surface.Position(cell % Biosphere.Width + .5f + .48f * Mathf.Sin(angle),
                    cell / Biosphere.Width + .5f + .48f * Mathf.Cos(angle));
                target.SetPosition(j, pos.normalized * (Mathf.Max(PlanetSurface.Radius, pos.magnitude) + .035f));
            }
        }

        public void Dispose()
        {
            Object.Destroy(root);
            surface.Dispose();
            life.Dispose();
            foreach (var asset in assets) Object.Destroy(asset);
        }
    }
}
