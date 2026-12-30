using Godot;
using System;
using System.Collections.Generic;

namespace EarthB.Planet;

// Four seed-crowned fawns. Their paths and animation are local scenery, independent of the world's clock.
internal partial class MeadowFauna : Node3D
{
    private readonly List<Fawn> herd = new();
    private Func<float, float, float> elevation = null!;
    private Random random = null!;
    private Vector2 origin;

    public void Populate(Func<float, float, float> ground, Vector3 center, int seed)
    {
        foreach (var fawn in herd) fawn.Root.QueueFree();
        herd.Clear();
        elevation = ground;
        origin = new Vector2(center.X, center.Z);
        random = new Random(seed);
        var model = new Model();
        foreach (var size in new[] { 1f, .76f, .93f, .64f })
        {
            for (var attempt = 0; attempt < 160; attempt++)
            {
                var angle = herd.Count * 2.4f + .55f + attempt * .71f;
                var point = origin + Vector2.FromAngle(angle) * Range(1.2f, 3.5f);
                if (!Safe(point, size) || !Clear(point, null)) continue;
                var fawn = new Fawn(model, size, point, Range(-.85f, .85f), Range(0f, 12f));
                AddChild(fawn.Root);
                herd.Add(fawn);
                Pose(fawn, 0);
                break;
            }
        }
    }

    private float Range(float low, float high) => low + (float)random.NextDouble() * (high - low);

    private bool Clear(Vector2 point, Fawn? self)
    {
        foreach (var other in herd)
            if (other != self && other.Position.DistanceSquaredTo(point) < 2.25f) return false;
        return true;
    }

    private bool Safe(Vector2 point, float size)
    {
        var y = elevation(point.X, point.Y);
        if (y <= .3f) return false;
        // Reserve a dry footprint in every direction, including while turning.
        for (var i = 0; i < 8; i++)
        {
            var edge = point + Vector2.FromAngle(i * Mathf.Tau / 8) * (.53f * size);
            var height = elevation(edge.X, edge.Y);
            if (height <= .3f || Mathf.Abs(height - y) > .22f * size) return false;
        }
        return true;
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;
        var dt = (float)Math.Min(.06, delta);
        foreach (var fawn in herd)
        {
            fawn.Time += dt;
            Walk(fawn, dt);
            Pose(fawn, dt);
        }
    }

    private void Walk(Fawn f, float dt)
    {
        f.Rest -= dt;
        if (f.Rest <= 0 && f.Position.DistanceTo(f.Goal) < .09f)
        {
            for (var attempt = 0; attempt < 16; attempt++)
            {
                var goal = origin + Vector2.FromAngle(Range(-Mathf.Pi, Mathf.Pi)) * Range(.6f, 3.9f);
                if (f.Position.DistanceTo(goal) < 1.3f || !Safe(goal, f.Size) || !Clear(goal, f)) continue;
                f.Goal = goal;
                break;
            }
            if (f.Position.DistanceTo(f.Goal) < .09f) f.Rest = 1;
        }
        var delta = f.Goal - f.Position;
        var speed = 0f;
        if (f.Rest <= 0)
        {
            f.Yaw = Mathf.RotateToward(f.Yaw, Mathf.Atan2(delta.X, delta.Y), dt * 1.45f);
            var course = new Vector2(Mathf.Sin(f.Yaw), Mathf.Cos(f.Yaw));
            var alignment = Mathf.Max(0, course.Dot(delta.Normalized()));
            speed = Mathf.Min(f.Size * .52f, delta.Length()) * alignment * alignment;
            var next = f.Position + course * (speed * dt);
            if (!Safe(next, f.Size) || !Clear(next, f) || next.DistanceSquaredTo(origin) > 16)
            {
                next = f.Position;
                speed = 0;
                f.Goal = next;
            }
            f.Position = next;
            if (next.DistanceTo(f.Goal) < .09f) f.Rest = Range(1.4f, 4.2f);
        }
        f.Stride = (f.Stride + speed * dt / (.53f * f.Size)) % 1;
        f.Motion = Mathf.MoveToward(f.Motion, Mathf.Clamp(speed / (.32f * f.Size), 0, 1), dt * 5);
    }

    private void Pose(Fawn f, float dt)
    {
        var t = f.Time;
        var point = f.Position;
        var baseY = elevation(point.X, point.Y);
        f.Root.Position = new(point.X, baseY, point.Y);
        f.Root.Rotation = new(0, f.Yaw, 0);
        var bob = .009f * Mathf.Sin(t * 2.6f) + f.Motion * .017f * Mathf.Sin(f.Stride * Mathf.Tau * 2);
        f.Trunk.Position = new(0, .69f + bob, 0);
        f.Graze = Mathf.MoveToward(f.Graze, f.Rest > .55f && f.Rest < 2.7f ? 1 : 0, dt * 1.65f);
        f.Neck.Rotation = new(f.Graze * 1.58f + .045f * Mathf.Sin(t * 3.2f), .29f * Mathf.Sin(t * 1.08f), 0);
        f.Head.Rotation = new(.06f * Mathf.Sin(t * 4.8f), .12f * Mathf.Sin(t * .8f), .09f * Mathf.Sin(t * 1.4f));
        f.Tail.Rotation = new(-.72f + .21f * Mathf.Sin(t * 5), 0, .42f * Mathf.Sin(t * 3.3f));
        var blink = Mathf.Clamp(Mathf.Abs(t % 3.74f - 1.1f) * 12, .07f, 1);
        f.Eyes.Scale = new(1, blink, 1);
        for (var side = 0; side < 2; side++)
        {
            var twitch = Mathf.Pow(Mathf.Max(0, Mathf.Sin(t * 2.1f + side)), 18);
            f.Ears[side].Rotation = new(.13f, 0, (side == 0 ? 1 : -1) * (.93f + .23f * twitch));
        }

        for (var k = 0; k < 4; k++)
        {
            var fore = k < 2;
            var hip = new Vector3((k % 2 == 0 ? -.136f : .136f), .68f + bob, fore ? .27f : -.29f);
            var phase = (f.Stride + (k % 2) * .5f + (fore ? 0 : .25f)) % 1;
            // During stance the hoof moves backwards in local space at precisely walking speed.
            var swing = Mathf.Clamp((phase - .62f) / .38f, 0, 1);
            var travel = .53f * (.31f - phase + Mathf.SmoothStep(0, 1, swing)) * f.Motion;
            var foot = new Vector3(hip.X, 0, hip.Z + travel);
            var offset = foot.Rotated(Vector3.Up, f.Yaw) * f.Size;
            var sample = elevation(point.X + offset.X, point.Y + offset.Z);
            foot.Y = (sample - baseY) / f.Size + .052f + .092f * Mathf.Sin(Mathf.Pi * swing) * f.Motion;
            var span = foot - hip;
            var bend = Mathf.Sqrt(Mathf.Max(.0002f, .331f * .331f - span.LengthSquared() / 4));
            var knee = (foot + hip) * .5f + new Vector3(0, span.Z, -span.Y).Normalized() * (fore ? bend : -bend);
            Limb(f.Thighs[k], hip, knee);
            Limb(f.Shins[k], knee, foot);
            f.Hooves[k].Position = foot;
        }
    }

    private static void Limb(Node3D limb, Vector3 a, Vector3 b)
    {
        var delta = b - a;
        limb.Position = a;
        limb.Rotation = new(-Mathf.Atan2(delta.Z, -delta.Y), 0, 0);
        limb.Scale = new(1, delta.Length() / .331f, 1);
    }

    private sealed class Fawn
    {
        public readonly Node3D Root = new();
        public readonly Node3D Trunk, Neck, Head, Eyes, Tail;
        public readonly Node3D[] Ears = new Node3D[2];
        public readonly Node3D[] Thighs = new Node3D[4], Shins = new Node3D[4], Hooves = new Node3D[4];
        public readonly float Size;
        public Vector2 Position, Goal;
        public float Yaw, Time, Rest, Graze, Stride, Motion;

        public Fawn(Model model, float size, Vector2 point, float yaw, float time)
        {
            Size = size;
            Position = Goal = point;
            Yaw = yaw;
            Time = time;
            Rest = .75f + time * .17f;
            Root.Scale = Vector3.One * size;
            Trunk = Part(Root, model.Body, Vector3.Zero);
            Tail = Part(Trunk, model.Tail, new(0, .07f, -.45f));
            Neck = Part(Trunk, model.Neck, new(0, .022f, .26f));
            Head = Part(Neck, model.Head, new(0, .365f, .19f));
            Eyes = Part(Head, model.Eyes, new(0, .056f, 0));
            Ears[0] = Part(Head, model.Ear, new(-.15f, .148f, .012f));
            Ears[1] = Part(Head, model.Ear, new(.15f, .148f, .012f));
            for (var i = 0; i < 4; i++)
            {
                Thighs[i] = Part(Root, model.Thigh, Vector3.Zero);
                Shins[i] = Part(Root, model.Shin, Vector3.Zero);
                Hooves[i] = Part(Root, model.Hoof, Vector3.Zero);
            }
        }

        private static MeshInstance3D Part(Node3D parent, Mesh mesh, Vector3 position)
        {
            var part = new MeshInstance3D { Mesh = mesh, Position = position };
            parent.AddChild(part);
            return part;
        }
    }

    // Bake one colored mesh per moving part, then reuse those meshes across the herd.
    private sealed class Model
    {
        private static readonly Color Cream = new("fff2d4"), Milk = new("fffbe9"), Coral = new("ec7758"),
            Honey = new("ffd367"), Gold = new("dc8333"), Peach = new("ffb881"), Ink = new("302737"),
            Mint = new("35c9bb"), Cocoa = new("704339");

        public readonly Mesh Body, Neck, Head, Eyes, Ear, Tail, Thigh, Shin, Hoof;

        public Model()
        {
            var coat = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                VertexColorIsSrgb = true,
                Roughness = .72f,
                RimEnabled = true,
                Rim = .28f,
                RimTint = .45f
            };
            Mesh Bake(Action<Sculpt> draw)
            {
                using var tool = new SurfaceTool();
                tool.Begin(Mesh.PrimitiveType.Triangles);
                tool.SetMaterial(coat);
                draw(new Sculpt(tool));
                return tool.Commit();
            }

            Body = Bake(m =>
            {
                m.Oval(new(0, .005f, -.022f), new(.255f, .283f, .51f), Milk, Peach, rings: 12);
                m.Oval(new(0, .015f, .258f), new(.222f, .255f, .234f), Milk, Cream);
                foreach (var side in new[] { -1, 1 })
                {
                    // The back markings follow the ellipsoid, so they stay flush even at grazing angles.
                    foreach (var (y, z, radius) in new[] { (.10f, -.30f, .042f), (.178f, -.19f, .034f),
                        (.112f, -.09f, .048f), (.186f, .028f, .035f), (.09f, .12f, .029f) })
                    {
                        var x = .255f * Mathf.Sqrt(1 - Mathf.Pow((y - .005f) / .283f, 2) - Mathf.Pow((z + .022f) / .51f, 2));
                        m.Oval(new(side * (x - .008f), y, z), new(.019f, radius, radius), Milk, Milk,
                            new(0, -side * z, side * y * 3.8f), rings: 5);
                    }
                }
            });
            Neck = Bake(m =>
            {
                m.Oval(new(0, .175f, .085f), new(.155f, .277f, .159f), Cream, Milk, new(.48f, 0, 0));
                m.Oval(new(0, .198f, .109f), new(.166f, .043f, .165f), new("118e90"), Mint, new(.48f, 0, 0));
                m.Oval(new(0, .079f, .258f), new(.041f, .052f, .037f), Gold, Honey);
            });
            Head = Bake(m =>
            {
                m.Oval(new(0, .035f, .066f), new(.252f, .225f, .24f), Cream, Peach, rings: 12);
                m.Oval(new(0, -.048f, .27f), new(.139f, .09f, .117f), Cream, Milk);
                m.Oval(new(0, -.02f, .375f), new(.046f, .033f, .025f), Ink, Cocoa);
                m.Oval(new(-.011f, -.008f, .398f), new(.012f, .006f, .004f), Peach, Milk, rings: 4);
                m.Oval(new(0, .154f, .258f), new(.032f, .059f, .014f), Milk, Cream, new(-.54f, 0, 0));
                foreach (var s in new[] { -1, 1 })
                {
                    m.Oval(new(.173f * s, -.013f, .233f), new(.043f, .018f, .013f), Coral, Peach, new(0, s * .75f, 0));
                    m.Branch(new(0, -.068f, .384f), new(.039f * s, -.077f, .377f), .006f, Cocoa);
                    m.Branch(new(.039f * s, -.077f, .377f), new(.065f * s, -.063f, .37f), .006f, Cocoa);
                    var root = new Vector3(s * .091f, .211f, .035f);
                    var fork = new Vector3(s * .138f, .345f, -.012f);
                    var tip = new Vector3(s * .118f, .455f, -.04f);
                    var bud = new Vector3(s * .211f, .388f, -.013f);
                    m.Branch(root, fork, .032f, Gold);
                    m.Branch(fork, tip, .024f, Honey);
                    m.Branch(fork, bud, .02f, Honey);
                    m.Oval(tip, new(.03f, .038f, .03f), Honey, Milk);
                    m.Oval(bud, new(.026f, .028f, .026f), Gold, Honey);
                    m.Oval(root + new Vector3(.032f * s, .018f, .029f), new(.033f, .074f, .023f),
                        new("119b98"), Mint, new(.18f, 0, -s * .93f));
                }
            });
            Eyes = Bake(m =>
            {
                foreach (var s in new[] { -1, 1 })
                {
                    var yaw = new Vector3(0, s * .60f, 0);
                    var center = new Vector3(s * .139f, .006f, .264f);
                    m.Oval(center, new(.048f, .062f, .028f), Cocoa, Ink, yaw);
                    m.Oval(center + new Vector3(s * .013f, -.012f, .02f), new(.032f, .037f, .011f), Mint, Ink, yaw);
                    m.Oval(center + new Vector3(s * .017f, .002f, .026f), new(.025f, .037f, .012f), Ink, Ink, yaw);
                    m.Oval(center + new Vector3(s * .023f - .009f, .023f, .035f), new(.013f, .014f, .01f), Milk, Milk, rings: 5);
                }
            });
            Ear = Bake(m =>
            {
                m.Oval(new(0, .114f, 0), new(.084f, .153f, .049f), Peach, Cream, taper: -.30f);
                m.Oval(new(0, .123f, .032f), new(.054f, .108f, .023f), Coral, Peach, taper: -.38f);
            });
            Tail = Bake(m =>
            {
                m.Oval(new(0, .119f, 0), new(.104f, .17f, .12f), Coral, Peach, taper: .18f);
                m.Oval(new(0, .228f, -.012f), new(.089f, .119f, .098f), Cream, Milk, taper: -.45f);
            });
            Thigh = Bake(m => m.Oval(new(0, -.129f, 0), new(.078f, .234f, .098f), Cream, Peach, taper: .47f));
            Shin = Bake(m => m.Oval(new(0, -.163f, 0), new(.049f, .20f, .051f), Coral, Cream, taper: .19f));
            Hoof = Bake(m => m.Oval(new(0, .001f, .014f), new(.06f, .054f, .082f), Ink, Cocoa));
        }
    }

    private sealed class Sculpt(SurfaceTool mesh)
    {
        private int vertex;

        public void Branch(Vector3 a, Vector3 b, float width, Color color)
        {
            var axis = (b - a).Normalized();
            var cross = Vector3.Up.Cross(axis);
            var rotation = cross.LengthSquared() < .00001f
                ? Basis.Identity : new Basis(cross.Normalized(), Vector3.Up.AngleTo(axis));
            Ellipsoid((a + b) * .5f, new(width, a.DistanceTo(b) * .5f + width, width),
                color, color.Lightened(.18f), rotation, 6, 0);
        }

        public void Oval(Vector3 center, Vector3 radii, Color bottom, Color top, Vector3 rotation = default,
            int rings = 8, float taper = 0) =>
            Ellipsoid(center, radii, bottom, top, Basis.FromEuler(rotation), rings, taper);

        private void Ellipsoid(Vector3 center, Vector3 radii, Color bottom, Color top, Basis basis,
            int rings, float taper)
        {
            var segments = rings * 2;
            for (var row = 0; row <= rings; row++)
            {
                var v = Mathf.Pi * (row / (float)rings - .5f);
                var h = Mathf.Sin(v);
                var r = Mathf.Cos(v);
                var width = r * (1 + taper * h);
                var slope = h * (1 + taper * h) - taper * r * r;
                for (var i = 0; i < segments; i++)
                {
                    var u = Mathf.Tau * i / segments;
                    var x = Mathf.Cos(u);
                    var z = Mathf.Sin(u);
                    var normal = new Vector3(r * x, slope, r * z) / radii;
                    mesh.SetNormal(basis * normal.Normalized());
                    mesh.SetColor(bottom.Lerp(top, (h + 1) * .5f));
                    mesh.AddVertex(center + basis * (new Vector3(width * x, h, width * z) * radii));
                    vertex++;
                }
                if (row == 0) continue;
                var start = vertex - segments;
                for (var i = 0; i < segments; i++)
                {
                    var a = start + i;
                    var b = start + (i + 1) % segments;
                    if (row > 1) Triangle(a - segments, b - segments, a);
                    if (row < rings) Triangle(b - segments, b, a);
                }
            }
        }

        private void Triangle(int a, int b, int c)
        {
            mesh.AddIndex(a);
            mesh.AddIndex(b);
            mesh.AddIndex(c);
        }
    }
}
