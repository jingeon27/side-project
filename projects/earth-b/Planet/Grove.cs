using Godot;
using EarthB.Session;
using static EarthB.Planet.Landscape;

namespace EarthB.Planet;

// One shared canopy, grass tuft or flower mesh is drawn as a batch. No scene nodes per blade.
internal sealed class Grove(Node3D root, Landscape surface)
{
    private readonly Random dice = new(surface.Seed);
    private readonly ShaderMaterial needles = Shader("needles"), grass = Shader("meadow");
    private readonly List<MultiMesh> thickets = new();
    private readonly List<Transform3D> pines = new();
    private readonly List<MultiMesh> flowers = new();
    private int permanent, previous = -1;
    private float flowerLife = 1;
    private float desiredPasture = 1, pasture = 1, desiredBloom = 1, bloom = 1;
    private float lastTime = -1, feeding;
    private Vector3 muzzle;
    private Vector4 patchX = Vector4.Zero, patchZ = Vector4.Zero, cropped;

    private MultiMesh? laneGrass, campGrass, fieldGrass;
    private ShaderMaterial? wild;
    private SeasonalGrove? deciduous;
    private ForestFloor? understory;
    private readonly ShaderMaterial boulders = Shader("weatherstone");
    private ShaderMaterial? bark;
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

    public void Settle(Settlement stage)
    {
        if (campGrass != null) campGrass.VisibleInstanceCount = stage >= Settlement.Camp ? 0 : -1;
        if (laneGrass != null) laneGrass.VisibleInstanceCount = stage >= Settlement.Farming ? 0 : -1;
        if (fieldGrass != null) fieldGrass.VisibleInstanceCount = stage == Settlement.Farming ? 0 : -1;
    }

    public void Grow(int forest)
    {
        if (forest == previous) return;
        previous = forest;
        wild?.SetShaderParameter("growth", forest * .01f);
        deciduous?.Grow(forest);
        foreach (var batch in thickets)
            batch.VisibleInstanceCount = permanent + (pines.Count - permanent) * Math.Clamp(forest, 0, 100) / 100;
    }

    public void Ecology(float pasture, float bloom, Vector3 grazed, float feeding, float litter = .4f, float microbes = .3f)
    {
        desiredPasture = Mathf.Clamp(pasture, 0, 1);
        desiredBloom = Mathf.Clamp(bloom, 0, 1);
        muzzle = grazed;
        this.feeding = Mathf.Clamp(feeding, 0, 1);
        understory?.Nutrients(litter, microbes);
    }

    private void Graze(float elapsed)
    {
        var dt = elapsed - lastTime;
        var jump = lastTime < 0 || dt < 0 || dt > 2;
        lastTime = elapsed;
        if (jump) cropped = Vector4.Zero;
        var mix = jump ? 1 : 1 - Mathf.Exp(-dt * 2.6f);
        pasture = Mathf.Lerp(pasture, desiredPasture, mix);
        bloom = Mathf.Lerp(bloom, desiredBloom, mix);
        // A tropical understorey and savanna stems persist through dry spells.
        var stubble = surface.Habitat switch
        {
            Biome.Savanna or Biome.Rainforest => .64f,
            Biome.Meadow => .26f,
            _ => .47f
        };
        grass.SetShaderParameter("pasture", Mathf.Lerp(stubble, 1, Mathf.Sqrt(pasture)));
        if (!jump && cropped == Vector4.Zero && feeding <= .01f) return;
        // Keep four recent feeding sites, independent of frame rate. Nearby bites
        // deepen the same patch. Once an animal moves on, the tufts grow back.
        var radius = surface.Habitat == Biome.Savanna ? 1.58f : .94f;
        var closest = radius * radius * .46f;
        var active = -1;
        var weakest = 0;
        for (var i = 0; i < 4; i++)
        {
            if (!jump) cropped[i] = Mathf.Max(0, cropped[i] - dt * .048f);
            if (cropped[i] < cropped[weakest]) weakest = i;
            var dx = muzzle.X - patchX[i];
            var dz = muzzle.Z - patchZ[i];
            var d2 = dx * dx + dz * dz;
            if (cropped[i] <= 0 || d2 > closest) continue;
            closest = d2;
            active = i;
        }
        if (feeding > .01f && dt > 0 && !jump)
        {
            if (active < 0)
            {
                active = weakest;
                patchX[active] = muzzle.X;
                patchZ[active] = muzzle.Z;
                cropped[active] = 0;
            }
            cropped[active] = Mathf.Min(1, cropped[active] + dt * feeding * 1.34f);
        }
        grass.SetShaderParameter("patch_x", patchX);
        grass.SetShaderParameter("patch_z", patchZ);
        grass.SetShaderParameter("cropped", cropped);
        grass.SetShaderParameter("radius_sq", radius * radius);
    }

    public void Animate(float elapsed, Vector2 wind, float snow, float wet, float temperature = 20, int tick = 0, int cell = Earth.Home)
    {
        understory?.Animate(elapsed, lastTime < 0 ? -1 : elapsed - lastTime, temperature, wet, snow, wind);
        Graze(elapsed);
        // The list is already seeded in random order. Withdrawing the far end
        // thins blossoms gradually rather than making them all vanish on one tick.
        var life = bloom * Mathf.SmoothStep(0, 8, temperature) * (1 - Mathf.SmoothStep(.01f, .19f, snow));
        if (!Mathf.IsEqualApprox(life, flowerLife))
        {
            flowerLife = life;
            foreach (var batch in flowers) batch.VisibleInstanceCount = (int)(batch.InstanceCount * life);
        }
        deciduous?.Animate(elapsed, wind, snow, wet, tick, cell);
        Bend(grass);
        if (bark != null)
        {
            Bend(needles);
            Bend(bark);
        }
        if (wild != null) Bend(wild);
        boulders.SetShaderParameter("snow", snow);
        boulders.SetShaderParameter("wet", wet);

        void Bend(ShaderMaterial material)
        {
            material.SetShaderParameter("wind", elapsed);
            material.SetShaderParameter("wind_ms", wind);
            material.SetShaderParameter("snow", snow);
            material.SetShaderParameter("wet", wet);
        }
    }

    internal static bool Waterhole(Biome habitat, float x, float z) =>
        habitat == Biome.Savanna && new Vector2(x + 9.4f, z - 3.4f).LengthSquared() < 25;

    public void Plant()
    {
        var habitat = surface.Habitat;
        var evergreen = !surface.Polar && habitat is Biome.Meadow or Biome.Alpine or Biome.Boreal;
        var winter = habitat == Biome.Alpine;
        var woodland = ForestFloor.Suitable(surface);
        grass.SetShaderParameter("drought", surface.Dryness);
        grass.SetShaderParameter("biome", (int)habitat);
        boulders.SetShaderParameter("cliff", Atlas("rock_face_03_diff"));
        boulders.SetShaderParameter("lichen", Atlas("aerial_grass_rock_diff"));
        boulders.SetShaderParameter("dryness", surface.Dryness);
        var rocks = new List<Transform3D>();
        var tufts = new List<Transform3D>();
        var fringe = new List<Transform3D>();
        var clearing = new List<Transform3D>();
        var hearth = new List<Transform3D>();
        var barley = new List<Transform3D>();
        var blooms = new List<Transform3D>[] { new(), new(), new() };
        var density = habitat switch { Biome.Desert => 8100, Biome.Alpine => 22300, Biome.Boreal => 30000, _ => 65000 };
        if (surface.Polar) density = 0;
        using var tussocks = new FastNoiseLite { Seed = surface.Seed + 537, Frequency = .156f, FractalOctaves = 3 };
        for (var i = 0; i < density; i++)
        {
            var x = R(-30, 30);
            var z = R(-29, 30);
            var height = surface.Height(x, z);
            if (height < 1.07f || Waterhole(habitat, x, z)) continue;
            var lane = RoadDistance(x, z) < R(.9f, 1.44f) || Clearing(x, z) < 10f;
            var fire = new Vector2(x - 5.3f, z + 4.6f).LengthSquared() < 3.15f ||
                new Vector2(x - 1.95f, z + 7.8f).LengthSquared() < 3.9f;
            var field = x is > 9.8f and < 14.5f && z is > -5.6f and < -1.7f;
            var at = new Vector3(x, height - .05f, z);
            var scale = R(.38f, 1.22f);
            var lowGrass = Mathf.SmoothStep(.61f, 2.82f,
                new Vector2(x + .54f, z - 6.83f).Length() + .31f * Mathf.Sin(z * 4 + x * 1.9f));
            if (woodland) lowGrass = Math.Min(lowGrass, ForestFloor.Clearance(x, z));
            var blade = R(.51f, 1.22f) * Mathf.Lerp(.22f, 1, lowGrass);
            if (habitat == Biome.Alpine)
            {
                var patch = tussocks.GetNoise2D(x, z);
                if (patch < R(-.29f, .29f)) continue;
                blade *= .41f + .43f * Mathf.SmoothStep(-.1f, .58f, patch);
            }
            if (habitat == Biome.Savanna) blade *= 1.24f;
            if (habitat == Biome.Desert && height > 1.95f)
            {
                if (tussocks.GetNoise2D(x, z) < .25f) continue;
                blade *= .74f;
            }
            // Thin the outskirts gradually, keeping full blades around the animals
            // and settlement. Scale is randomized independently for each tuft.
            var border = 21 + 6 * scale;
            var sparse = x * x + z * z > border * border;
            var grassGroup = fire ? hearth : field ? barley : lane ? clearing : sparse ? fringe : tufts;
            grassGroup.Add(new Transform3D(new Basis(Vector3.Up, R(0, 6.28f)).Scaled(new Vector3(scale, blade, scale)), at));
            if (!fire && !field && !lane && habitat is not (Biome.Desert or Biome.Alpine or Biome.Savanna) && lowGrass > .55f && i % 8 == 0 && Mathf.Sin(.9f * x + .36f * z) + Mathf.Sin(z * 1.86f) > .49f)
                blooms[dice.Next(3)].Add(new Transform3D(new Basis(Vector3.Up, x).Scaled(Vector3.One * R(.53f, 1.28f)), at));
        }
        var tuft = GrassMesh();
        if (tufts.Count > 0) Batch(tuft, tufts, false);
        if (clearing.Count > 0) laneGrass = Batch(tuft, clearing, false);
        if (hearth.Count > 0) campGrass = Batch(tuft, hearth, false);
        if (barley.Count > 0) fieldGrass = Batch(tuft, barley, false);
        for (var i = 0; i < 3; i++) if (blooms[i].Count > 0) flowers.Add(Batch(Flowers(i), blooms[i], false));

        if (!surface.Polar && habitat is Biome.Meadow or Biome.Boreal)
            deciduous = new SeasonalGrove(root, surface);

        void Tree(float x, float z, float size, bool growing = false, bool fir = false)
        {
            var height = surface.Height(x, z);
            var shape = Mathf.Sin(1.71f * x + .253f * z);
            var spread = size * (.96f + .16f * shape);
            var scale = new Vector3(spread, size * (1 - .091f * shape), spread);
            var tree = new Transform3D(new Basis(Vector3.Up, R(0, Mathf.Tau)).Scaled(scale), new Vector3(x, height - .18f, z));
            if (fir || deciduous?.Mix(tree, growing) != true) pines.Add(tree);
        }
        for (var i = 0; i < 1400; i++)
        {
            var x = R(-103, 103);
            var z = R(-95, 90);
            var y = surface.Height(x, z);
            if (x * x + z * z < 18 * 18 || y < .6f || y > (winter ? 17 : surface.Snowline - 2) || Clearing(x, z) < 15) continue;
            if ((i % 4 == 0 && y < 8f) || y < 1.6f)
            {
                var scale = R(.28f, 1.8f);
                rocks.Add(new Transform3D(new Basis(Vector3.Up, R(0, 6.28f)).Scaled(new Vector3(scale, scale * R(.65f, 1.8f), scale * R(.57f, .95f))), new Vector3(x, y - .35f, z)));
            }
            if (evergreen && y > 1.15f && Mathf.Sin(x * .13f) + Mathf.Sin(.18f * z - .17f * x) > (habitat == Biome.Boreal ? -.94f : winter ? .55f : -.1f))
                Tree(x, z, R(.49f, 1.36f));
        }
        if (evergreen)
        {
            if (habitat == Biome.Boreal)
            {
                for (var n = 0; n < 65; n++)
                {
                    var x = R(-22, 26);
                    var z = R(-36, -6);
                    if (Clearing(x, z) > 11 && surface.Height(x, z) > 1 && RoadDistance(x, z) > 1.8f) Tree(x, z, R(.78f, 1.56f));
                }
            }
            if (deciduous == null)
            {
                Tree(10.5f, 5, 1.23f); Tree(-8, 5, 1.42f); Tree(-8.4f, -3, .87f);
            }
            Tree(12, 10, 1.6f, fir: true);
            permanent = pines.Count;
            for (var i = 0; i < 175; i++)
            {
                var a = R(0, Mathf.Tau);
                var d = R(11, 40);
                var x = d * Mathf.Cos(a); var z = d * Mathf.Sin(a);
                if (surface.Height(x, z) > .74f && Clearing(x, z) > 13 && (z < 0 || MathF.Abs(x) > 9) && RoadDistance(x, z) > 2) Tree(x, z, R(.46f, 1.14f), growing: true);
            }
            deciduous?.Build();
            needles.SetShaderParameter("twig", Atlas("fir_tree_01_twig_diff"));
            needles.SetShaderParameter("mask_tex", Atlas("fir_tree_01_twig_alpha"));
            bark = Shader("weatherbark");
            bark.SetShaderParameter("bark_tex", Atlas("rock_face_03_diff"));
            bark.SetShaderParameter("grain", Atlas("rock_face_03_nor_gl"));
            var trunks = new CylinderMesh
            {
                BottomRadius = .19f,
                TopRadius = .055f,
                Height = 6.7f,
                RadialSegments = 10,
                Rings = 12,
                Material = bark
            };
            var trunkTransforms = pines.Select(p => p.TranslatedLocal(Vector3.Up * 3.35f)).ToList();
            thickets.Add(Batch(trunks, trunkTransforms));
            thickets.Add(Batch(Canopy(), pines));
        }
        else if (!surface.Polar) wild = WildFlora.Plant(root, surface, habitat);
        // Cluster gravel around the wet shoreline, without blocking the settlement paths.
        for (var i = 0; i < 1150; i++)
        {
            var x = R(-42, 42);
            var z = R(-45, 32);
            var y = surface.Height(x, z);
            if (y < -.2f || y > 1.42f || Clearing(x, z) < 11 || RoadDistance(x, z) < 1.5f) continue;
            for (var j = 0; j < 5; j++)
            {
                var dx = x + R(-.75f, .75f);
                var dz = z + R(-.75f, .75f);
                var scale = R(.036f, .28f);
                if (Waterhole(habitat, dx, dz)) continue;
                var basis = new Basis(Vector3.Up, R(0, Mathf.Tau)).Scaled(new Vector3(scale, scale, scale * R(.47f, .96f)));
                rocks.Add(new Transform3D(basis, new Vector3(dx, surface.Height(dx, dz) - .03f, dz)));
            }
        }
        if (habitat is Biome.Alpine or Biome.Desert) PlantScree(rocks, winter);
        var stone = new SphereMesh
        {
            RadialSegments = 15,
            Rings = 9,
            Radius = 1,
            Height = 1.28f,
            Material = boulders
        };
        if (rocks.Count > 0) Batch(stone, rocks);
        if (fringe.Count > 0) Batch(GrassMesh(6), fringe, false);
        if (woodland) understory = new ForestFloor(root, surface);
    }

    // Low, irregular islands allow the open mountain and dune silhouettes to read.
    // The fine chips and the plants each share a single mesh and a single draw batch.
    private void PlantScree(List<Transform3D> rocks, bool alpine)
    {
        var pebbles = new List<Transform3D>();
        var cushions = new List<Transform3D>();
        var sedges = new List<Transform3D>();
        var scale = alpine ? 1f : .74f;

        bool Open(float x, float z) => Clearing(x, z) > 12.4f && RoadDistance(x, z) > 1.73f &&
            !(x is > -1 and < 8 && z is > -11 and < -1) &&
            !(x is > 9 and < 15 && z is > -6 and < 0);

        void Place(List<Transform3D> batch, float x, float z, Vector3 shape, float sink)
        {
            if (!Open(x, z)) return;
            var h = surface.Height(x, z);
            if (h < .035f) return;
            var basis = new Basis(Vector3.Up, R(0, Mathf.Tau)).Scaled(shape);
            batch.Add(new Transform3D(basis, new Vector3(x, h - sink, z)));
        }

        void Patch(float x, float z, float radius)
        {
            if (!Open(x, z)) return;
            var height = surface.Height(x, z);
            if (height < .07f) return;
            // Keep the sightlines to the herd, camp and mountain pass clear.
            if (Mathf.Abs(x) < 1.8f && z > -12) radius = Mathf.Min(.14f, radius);
            var reach = .51f + radius * 1.58f;
            for (var j = 0; j < 11; j++)
            {
                var angle = R(0, Mathf.Tau);
                var d = j == 0 ? 0 : R(.26f, 1.04f) * reach;
                var r = j == 0 ? radius : j < 3 ? radius * R(.22f, .52f) : R(.029f, .119f);
                var thick = r * R(.57f, alpine ? 1.21f : .88f);
                Place(r > .185f ? rocks : pebbles, x + Mathf.Cos(angle) * d, z + Mathf.Sin(angle) * d,
                    new Vector3(r, thick, r * R(.43f, .91f)), thick * .135f);
            }
            if (surface.Polar) return;
            var count = alpine ? 7 : 4;
            for (var j = 0; j < count; j++)
            {
                var size = R(.46f, 1.19f);
                var offset = Radial(R(0, Mathf.Tau)) * R(radius * .74f, reach);
                Place(j % 3 == 0 ? cushions : sedges, x + offset.X, z + offset.Z,
                    new Vector3(size, size * R(.78f, 1.21f), size), .026f * size);
            }
        }

        // A near flank of scree with a second, smaller group opposite the path.
        Patch(alpine ? -3.63f : -4.66f, 7.65f, .68f * scale);
        Patch(2.46f, 8.64f, .45f * scale);
        Patch(-1.37f, 9.41f, .14f);
        Patch(3.27f, 3.69f, .36f * scale);
        Patch(-5.84f, 2.34f, .92f * scale);
        for (var i = 0; i < (alpine ? 142 : 86); i++)
        {
            var x = R(-36, 36);
            var z = R(-38, 34);
            var far = x * x + z * z > 15 * 15;
            var radius = far ? R(.32f, 1.59f) : R(.098f, .56f);
            Patch(x, z, radius * scale);
        }
        // Reeds follow the inner bank, without extending through the water.
        for (var i = 0; !surface.Polar && i < 610; i++)
        {
            var x = R(-36, 31);
            var z = R(-36, 30);
            if (surface.Height(x, z) is < .08f or > .68f) continue;
            for (var j = 0; j < 4; j++)
                Place(sedges, x + R(-.36f, .36f), z + R(-.46f, .46f), new Vector3(.87f, R(.98f, 1.74f), .87f), .034f);
        }
        if (pebbles.Count > 0) Batch(new SphereMesh
        {
            RadialSegments = 7,
            Rings = 3,
            Radius = 1,
            Height = 1.37f,
            Material = boulders
        }, pebbles);
        if (sedges.Count > 0) Batch(Sedge(alpine), sedges, false);
        if (cushions.Count > 0) Batch(Cushion(alpine), cushions);
    }

    private ArrayMesh Sedge(bool alpine)
    {
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetMaterial(grass);
        var rootColor = new Color(alpine ? "595431" : "816038").SrgbToLinear();
        var tipColor = new Color(alpine ? "a3a269" : "d0ad70").SrgbToLinear();
        for (var i = 0; i < 26; i++)
        {
            var axis = Radial(i * 2.4f);
            var spread = R(.08f, .31f);
            var start = axis * R(.01f, .087f);
            var width = axis.Cross(Vector3.Up) * R(.004f, .013f);
            var height = R(.18f, alpine ? .42f : .56f) * (1.14f - spread);
            var tip = start + axis * spread + Vector3.Up * height;
            var elbow = start + axis * spread * .34f + Vector3.Up * height * .78f;
            var color = rootColor.Lerp(tipColor, R(.56f, 1));
            tool.SetNormal((Vector3.Up - axis * .37f).Normalized());
            tool.SetUV2(new Vector2(1, .79f));
            void Point(Vector3 p, float u, float v)
            {
                tool.SetColor(rootColor.Lerp(color, v));
                tool.SetUV(new Vector2(u, v));
                tool.AddVertex(p);
            }
            Point(start - width, 0, 0); Point(start + width, 1, 0);
            Point(elbow - width * .61f, .14f, .67f); Point(elbow + width * .61f, .86f, .67f);
            Point(tip, .5f, 1);
            var k = i * 5;
            tool.AddIndex(k); tool.AddIndex(k + 1); tool.AddIndex(k + 2);
            tool.AddIndex(k + 2); tool.AddIndex(k + 1); tool.AddIndex(k + 3);
            tool.AddIndex(k + 2); tool.AddIndex(k + 3); tool.AddIndex(k + 4);
        }
        return tool.Commit();
    }

    private ArrayMesh Cushion(bool alpine)
    {
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetMaterial(grass);
        var dark = new Color(alpine ? "39492f" : "635938").SrgbToLinear();
        var light = new Color(alpine ? "89904e" : "9b9a68").SrgbToLinear();
        var bloom = new Color(alpine ? "d2cda8" : "b89560").SrgbToLinear();
        void Leaf(Vector3 root, Vector3 end, Vector3 width, Color color)
        {
            var middle = root.Lerp(end, .61f) + Vector3.Up * width.Length() * .38f;
            var n = (end - root).Cross(width).Normalized();
            tool.SetNormal(((n.Y < 0 ? -n : n) + Vector3.Up * .22f).Normalized());
            tool.SetUV2(new Vector2(1, .22f));
            tool.SetColor(color.Darkened(.37f));
            tool.SetUV(Vector2.Zero); tool.AddVertex(root);
            tool.SetColor(color);
            tool.SetUV(new Vector2(0, .56f)); tool.AddVertex(middle - width);
            tool.SetUV(new Vector2(1, .56f)); tool.AddVertex(middle + width);
            tool.AddVertex(middle + width); tool.AddVertex(middle - width);
            tool.SetUV(new Vector2(.5f, 1)); tool.AddVertex(end);
        }
        for (var i = 0; i < 12; i++)
        {
            var axis = Radial(i * 2.39996f);
            var offset = axis * R(.074f, .31f);
            var top = offset + Vector3.Up * (R(.17f, .33f) - .31f * offset.Length());
            Leaf(Vector3.Zero, top, axis.Cross(Vector3.Up) * .012f, dark);
            for (var j = 0; j < 5; j++)
            {
                var direction = Radial(j * 2.4f + i);
                var start = top * (.34f + j * .135f);
                var extent = R(.044f, .104f);
                var end = start + direction * extent + Vector3.Up * R(.042f, .091f);
                Leaf(start, end, direction.Cross(Vector3.Up) * extent * .42f, dark.Lerp(light, R(.3f, 1)));
            }
            if (i % 3 != 0) continue;
            for (var j = 0; j < 5; j++)
            {
                var direction = Radial(j * Mathf.Tau / 5);
                Leaf(top, top + direction * .028f + Vector3.Up * .012f, direction.Cross(Vector3.Up) * .011f, bloom);
            }
        }
        return tool.Commit();
    }

    private ArrayMesh GrassMesh(int blades = 11)
    {
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetMaterial(grass);
        for (var n = 0; n < blades; n++)
        {
            var axis = Radial(n * 2.4f);
            var start = axis * R(.01f, .22f);
            var width = axis.Cross(Vector3.Up) * R(.005f, .0145f) * (blades == 6 ? 1.36f : 1);
            var height = R(.19f, .48f);
            var reach = R(.11f, .31f);
            var end = start + Vector3.Up * height + axis * reach;
            var bend = start + Vector3.Up * (height * .69f) + axis * (reach * .29f);
            tool.SetColor(new Color(R(.61f, 1), R(.74f, 1), R(.48f, 1)));
            tool.SetNormal((Vector3.Up - axis * .53f).Normalized());
            tool.SetUV(Vector2.Zero); tool.AddVertex(start - width);
            tool.SetUV(Vector2.Right); tool.AddVertex(start + width);
            tool.SetNormal((Vector3.Up - axis * .29f).Normalized());
            tool.SetUV(new Vector2(.19f, .59f)); tool.AddVertex(bend - width * .62f);
            tool.SetUV(new Vector2(.81f, .59f)); tool.AddVertex(bend + width * .62f);
            tool.SetNormal(Vector3.Up);
            tool.SetUV(new Vector2(.5f, 1)); tool.AddVertex(end);
            var first = n * 5;
            tool.AddIndex(first); tool.AddIndex(first + 1); tool.AddIndex(first + 2);
            tool.AddIndex(first + 2); tool.AddIndex(first + 1); tool.AddIndex(first + 3);
            tool.AddIndex(first + 2); tool.AddIndex(first + 3); tool.AddIndex(first + 4);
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
        var tint = new Color(new[] { "d89b4c", "dedcca", "aa93c4" }[type]).SrgbToLinear();
        var top = Vector3.Up * (.43f + .049f * type) + Radial(type * 2.39f) * .071f;
        var leaf = new Color("74883d").SrgbToLinear();
        var pollen = new Color("cf912d").SrgbToLinear();
        tool.SetNormal(Vector3.Up);
        tool.SetColor(leaf.Darkened(.24f));
        for (var j = 0; j < 2; j++)
        {
            var axis = Radial(j * Mathf.Pi * .5f);
            var stalk = axis * .004f;
            tool.AddVertex(-stalk); tool.AddVertex(stalk); tool.AddVertex(top + stalk);
            tool.AddVertex(top + stalk); tool.AddVertex(top - stalk); tool.AddVertex(-stalk);
            var root = top * (.34f + .15f * j);
            var mid = root + axis * .057f + Vector3.Up * .058f;
            var width = axis.Cross(Vector3.Up) * .022f;
            tool.SetColor(leaf);
            tool.AddVertex(root); tool.AddVertex(mid + width); tool.AddVertex(mid - width);
            tool.AddVertex(mid + width); tool.AddVertex(mid - width);
            tool.AddVertex(root + axis * .123f + Vector3.Up * .072f);
        }
        var count = type == 1 ? 9 : 6;
        for (var j = 0; j < count; j++)
        {
            var axis = Radial(j * Mathf.Tau / count);
            var next = Radial((j + 1) * Mathf.Tau / count);
            var side = axis.Cross(Vector3.Up) * .019f;
            var basePoint = top + axis * .012f;
            var rim = top + axis * .041f + Vector3.Up * (.014f + .009f * Mathf.Sin(j * 2.39f));
            var tip = top + axis * .054f + Vector3.Up * (.016f + type * .006f);
            tool.SetNormal((Vector3.Up - axis * .32f).Normalized());
            tool.SetColor(pollen); tool.AddVertex(top + Vector3.Up * .011f);
            tool.AddVertex(basePoint); tool.AddVertex(top + next * .012f);
            tool.SetColor(tint.Darkened(.24f)); tool.AddVertex(basePoint);
            tool.SetColor(tint); tool.AddVertex(rim + side); tool.AddVertex(rim - side);
            tool.AddVertex(rim - side); tool.AddVertex(rim + side); tool.AddVertex(tip);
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
