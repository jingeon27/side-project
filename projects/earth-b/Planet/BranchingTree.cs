using Godot;
using static Godot.Mathf;

namespace EarthB.Planet;

// Geometry is built once per species and level of detail. All branch forks are
// attached to their parent's curve so the leafless winter silhouette holds up.
internal sealed class BranchingTree(bool silver, int detail, int seed)
{
    private readonly Random random = new(seed);
    private readonly PlantSurface wood = new(), foliage = new();
    private readonly List<Vector3> tips = new();
    private float R(float a, float b) => Lerp(a, b, random.NextSingle());
    private static Vector3 Axis(float a) => new(Cos(a), 0, Sin(a));
    private static Vector3 Up => Vector3.Up;
    public IReadOnlyList<Vector3> Tips => tips;

    private readonly record struct Bow(Vector3 A, Vector3 B, Vector3 C)
    {
        public Vector3 Point(float t) => A.Lerp(B, t).Lerp(B.Lerp(C, t), t);
        public Vector3 Tangent(float t) => (B - A).Lerp(C - B, t).Normalized();
    }

    public (ArrayMesh Limbs, ArrayMesh Leaves) Build(ShaderMaterial bark, ShaderMaterial leaves)
    {
        var height = silver ? 7.24f : 5.95f;
        var width = silver ? .233f : .332f;
        var tilt = Axis(R(0, Tau));
        var trunk = new Bow(-Up * .14f, Up * (height * .46f) + tilt * .49f, Up * height - tilt * .31f);
        Limb(trunk, width, .033f, 4 + detail * 4, 4 + detail * 3, true);
        if (detail == 2)
        {
            for (var j = 0; j < 7; j++)
            {
                var side = Axis(j * Tau / 7);
                Limb(new Bow(trunk.Point(.147f), side * .28f + Up * .21f, side * R(.68f, 1.21f) - Up * .24f),
                    width * .54f, .035f, 5, 4);
            }
        }

        var count = detail switch { 2 => 14, 1 => 10, _ => 8 };
        for (var i = 0; i < count; i++)
        {
            var t = (i + R(.05f, .85f)) / count;
            var origin = trunk.Point((silver ? .272f : .232f) + .665f * t);
            var radial = Axis(i * 2.399963f + R(-.18f, .18f));
            var side = radial.Cross(Up);
            var spread = (silver ? 1.79f : 2.34f) * R(.75f, 1.18f) * (1 - .69f * t * t);
            var elbow = origin + radial * (spread * .44f) + Up * R(.26f, .93f) + side * R(-.34f, .34f);
            var end = origin + radial * spread + Up * (R(.59f, 1.39f) + .31f * t);
            var limb = new Bow(origin, elbow, end);
            var collar = width * (.47f - .34f * t);
            Limb(limb, collar, .018f, 3 + detail * 2, 2 + detail);
            var offshoots = detail == 2 ? 5 : detail == 1 ? 3 : 2;
            for (var j = 0; j < offshoots; j++)
            {
                var along = .29f + .71f * j / (offshoots - 1);
                var fork = limb.Point(along);
                var direction = radial.Rotated(Up, j == offshoots - 1 ? R(-.33f, .33f) :
                    (j % 2 == 0 ? -1 : 1) * R(.66f, 1.42f));
                var length = R(.61f, 1.11f) * (silver ? .79f : 1);
                var target = fork + direction * length + Up * (R(.38f, .93f) + .11f * t);
                var twig = new Bow(fork, fork + direction * (length * .68f) + Up * .084f, target);
                if (detail > 0) Limb(twig, Lerp(collar, .026f, along) * .54f, .009f, 3 + detail, detail + 1);
                else target = fork;
                var shoots = detail == 1 ? 4 : 3;
                for (var k = 0; k < shoots; k++)
                {
                    var root = detail == 0 ? target : twig.Point(1 - k * .287f);
                    var lateral = direction.Rotated(Up, k switch { 0 => R(-.36f, .36f), 3 => R(1.71f, 2.32f), _ => (k == 1 ? 1 : -1) * R(.75f, 1.31f) });
                    var tip = root + lateral * R(.27f, .61f) + Up * R(-.21f, .47f);
                    var twiglet = new Bow(root, root.Lerp(tip, .54f) + Up * .083f, tip);
                    if (detail == 2)
                    {
                        Limb(twiglet, .015f, .003f, 3, 2);
                        var tine = twiglet.Point(.68f);
                        Limb(new Bow(tine, tine + Up * .13f, tine + Up * .24f + side * .086f), .009f, .002f, 3, 1);
                        tips.Add(tip);
                    }
                    var light = .57f + .28f * t + .092f * along;
                    var blade = detail switch { 2 => .81f, 1 => 1.43f, _ => 1.87f };
                    var reach = R(.78f, 1.27f) * blade;
                    var stem = detail == 2 ? twiglet.Point(.37f) : root;
                    Spray(stem, lateral, reach, R(-.46f, .79f) * reach, light, false);
                    if (detail < 2) continue;
                    if (k == 0) Spray(root, lateral.Rotated(Up, 1.08f), reach * .87f, .54f, light, false);
                    for (var leaf = 0; leaf < 5; leaf++)
                    {
                        var dir = lateral.Rotated(Up, (leaf - 2) * .89f);
                        Spray(twiglet.Point(.39f + .15f * leaf), dir, R(.121f, .237f), R(-.147f, .163f), light, true);
                    }
                }
            }
        }
        return (wood.Bake(bark), foliage.Bake(leaves));
    }

    private void Limb(Bow line, float start, float end, int sides, int spans, bool trunk = false)
    {
        var vector = (line.C - line.A).Normalized();
        var right = vector.Cross(Abs(vector.Y) > .91f ? Vector3.Back : Up).Normalized();
        var length = line.A.DistanceTo(line.C);
        for (var j = 0; j <= spans; j++)
        {
            var t = j / (float)spans;
            var p = line.Point(t);
            var along = line.Tangent(t);
            var side = along.Cross(right).Normalized();
            right = side.Cross(along).Normalized();
            var r = Lerp(start, end, t) * (trunk ? 1 + .47f * Pow(1 - t, 11) : 1);
            for (var k = 0; k <= sides; k++)
            {
                var angle = Tau * k / sides;
                var n = right * Cos(angle) + side * Sin(angle);
                var radius = r * (1 + .076f * Sin(angle * 3 + t * 2.6f) + .025f * Cos(angle * 5 - t * 5));
                var index = wood.Add(p + n * radius, n, new Vector2(k / (float)sides, length * t), new Vector2(radius, silver ? 1 : 0));
                if (k > 0 && j > 0) wood.Quad(index - sides - 2, index - sides - 1, index - 1, index);
            }
        }
    }

    // Fold the blade about its midrib, and vary the pitch of its two sides.
    private void Spray(Vector3 root, Vector3 axis, float length, float rise, float sun, bool single)
    {
        var span = length * (single ? .46f : .56f);
        var along = (axis * length + Up * rise).Normalized();
        var wing = axis.Cross(Up).Rotated(along, R(-.94f, .94f));
        var normal = wing.Cross(along);
        var tint = new Vector2(R(.03f, .97f), sun * R(.84f, 1.15f));
        var baseUv = new Vector2(silver ? .5f : 0, single ? 0 : .5f);
        var tip = root + axis * length + Up * rise;
        var steps = detail == 2 ? 2 : 1;
        for (var j = 0; j <= steps; j++)
        {
            var t = j / (float)steps;
            var center = root.Lerp(tip, t) + Up * (t * (1 - t) * length * .38f);
            for (var k = -1; k <= 1; k++)
            {
                var point = center + wing * span * k - normal * Abs(k) * span * .23f;
                var n = (normal + wing * k * .29f + axis * (t - .5f) * .33f).Normalized();
                var uv = baseUv + new Vector2(.25f + .25f * k, .5f * t);
                var index = foliage.Add(point, n, uv, tint);
                if (j > 0 && k > -1) foliage.Quad(index - 4, index - 3, index - 1, index);
            }
        }
    }
}
