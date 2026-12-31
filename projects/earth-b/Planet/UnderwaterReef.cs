using Godot;
using static Godot.Mathf;

namespace EarthB.Planet;

// Substrate and attached organisms share one indexed mesh. The middle channel
// stays open for the shoal and the first two metres around the lens stay low.
internal sealed class UnderwaterReef(Random rng, bool marine, bool reef)
{
    private readonly List<Vector3> points = [], normals = [];
    private readonly List<Vector2> tags = [];
    private readonly List<Color> colors = [];
    private readonly List<int> indices = [];
    private const int Resolution = 512;
    private readonly byte[] contact = new byte[Resolution * Resolution];
    private readonly float seed = rng.NextSingle() * Tau;
    private static readonly Color[] Colonies =
    [
        new("ed794d"), new("f4a75a"), new("dd5f86"), new("b292c6"), new("cd5546"), new("f2c574")
    ];
    private static readonly Color[] Stones =
    [
        new("928878"), new("666660"), new("998b73"), new("737370"), new("b7ac9d")
    ];

    public Vector3 Remains => At(-.68f, 1.28f) + Vector3.Up * .029f;
    private float R(float min, float max) => Lerp(min, max, rng.NextSingle());
    private static Vector3 Ray(float a) => new(Cos(a), 0, Sin(a));

    private float Height(float x, float z)
    {
        var swell = Sin(1.4f * x + seed) * Cos(1.18f * z) + .38f * Sin(3.2f * z + .5f * x);
        var rim = SmoothStep(3.9f, 9, marine ? Sqrt(x*x + z*z) : Abs(z));
        return .062f * swell + .012f * Sin(9 * z + 2 * Sin(2*x)) +
            rim * ((marine ? .68f : 1.82f) + .33f * Sin(x + z * .7f));
    }

    private Vector3 At(float x, float z) => new(x, Height(x,z), z);
    private void Vertex(Vector3 p, Vector3 n, Color color, float kind, float weight = 0)
    {
        points.Add(p);
        normals.Add(n);
        colors.Add(color.SrgbToLinear());
        tags.Add(new Vector2(kind, weight));
    }

    private void Triangle(int a, int b, int c)
    {
        indices.Add(a);
        indices.Add(b);
        indices.Add(c);
    }

    private void Quad(int a, int b, int c, int d)
    {
        Triangle(a,b,c);
        Triangle(c,b,d);
    }

    public ArrayMesh Build(ShaderMaterial material)
    {
        Array.Fill(contact, byte.MaxValue);
        const int width = 156;
        for (var j = 0; j <= width; j++)
        for (var i = 0; i <= width; i++)
        {
            var x = (i - width / 2) * .22f;
            var z = (j - width / 2) * .22f;
            var n = new Vector3(Height(x-.04f,z)-Height(x+.04f,z), .08f, Height(x,z-.04f)-Height(x,z+.04f));
            var a = points.Count;
            Vertex(At(x,z), n.Normalized(), Colors.White, 0);
            if (i < width && j < width) Quad(a,a+1,a+width+1,a+width+2);
        }

        // A pair of outcrops frames the foreground. In colder seas the same
        // attachment sites carry broad kelp, in freshwater rooted ribbon plants.
        Outcrop(At(-2.38f, 1.34f), .77f, 0);
        Outcrop(At(2.64f, .55f), .86f, 1);
        Outcrop(At(-1.83f,-3.6f), 1.08f, 2);
        Outcrop(At(2.34f,-3.52f), 1.23f, 3);
        Outcrop(At(1.31f,1.65f), .33f, 4);
        for (var i = 0; i < 48; i++)
        {
            var q = Ray(R(0,Tau)) * R(5.2f, 12);
            var size = R(.42f, 1.52f);
            if (q.LengthSquared() < 67) size = Min(size, .85f);
            Outcrop(At(q.X,q.Z), size, i);
        }
        for (var i = 0; i < (marine ? 330 : 980); i++)
        {
            var q = Ray(R(0,Tau)) * R(.32f, 8);
            var p = At(q.X,q.Z);
            if (p.DistanceSquaredTo(Remains) < .24f) continue;
            var r = R(.022f, marine ? .095f : .145f);
            Stone(p,r, R(.22f,.69f)*r);
        }
        for (var i = 0; i < 132; i++)
        {
            var q = Ray(R(0,Tau)) * R(.86f, 9.7f);
            var p = At(q.X,q.Z);
            if (p.DistanceSquaredTo(Remains) < .38f) continue;
            var shortPatch = Abs(q.Z)<2.9f && Abs(q.X)<4.9f;
            var h = R(.12f, shortPatch ? .32f : .84f);
            Grass(p,h, false);
        }
        for (var i = 0; i < 215; i++)
        {
            var q = Ray(R(0,Tau)) * R(.1f,5.4f);
            FallenLeaf(At(q.X,q.Z), R(.015f,.93f), R(.063f,.219f));
        }
        if (!marine)
        {
            Driftwood(At(1.73f,-1.36f));
            // Leaves collect on the upstream side of stones and in eddies.
            foreach (var loc in new[] { At(.62f,1.39f), At(-1.29f,.86f), At(.31f,-.68f), At(1.43f,-1.24f) })
            {
                for (var i = 0; i < 13; i++)
                {
                    var q = loc + Ray(R(0,Tau)) * R(.07f,.47f);
                    var p = At(q.X,q.Z);
                    if (i % 4 == 0) Needles(p,R(.04f,.65f));
                    else FallenLeaf(p,R(.03f,.74f),R(.17f,.355f));
                }
            }
        }
        Skeleton();
        using var image = Image.CreateFromData(Resolution,Resolution,false,Image.Format.L8,contact);
        image.GenerateMipmaps();
        material.SetShaderParameter("contact",ImageTexture.CreateFromImage(image));
        using var data = new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex] = points.ToArray();
        data[(int)Mesh.ArrayType.Normal] = normals.ToArray();
        data[(int)Mesh.ArrayType.TexUV] = tags.ToArray();
        data[(int)Mesh.ArrayType.Color] = colors.ToArray();
        data[(int)Mesh.ArrayType.Index] = indices.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, data);
        mesh.SurfaceSetMaterial(0,material);
        return mesh;
    }

    private void Shade(Vector3 center, float radius, float weight)
    {
        var u = (center.X/32 + .5f)*Resolution - .5f;
        var v = (center.Z/32 + .5f)*Resolution - .5f;
        var r = Max(1.32f, radius * Resolution/32);
        for (var y = Max(0,FloorToInt(v-r)); y <= Min(Resolution-1,CeilToInt(v+r)); y++)
        for (var x = Max(0,FloorToInt(u-r)); x <= Min(Resolution-1,CeilToInt(u+r)); x++)
        {
            var d = ((x-u)*(x-u)+(y-v)*(y-v))/(r*r);
            contact[y*Resolution+x] = (byte)(contact[y*Resolution+x] * (1-weight*(1-SmoothStep(.07f,1,d))));
        }
    }

    // Retain just the upper envelope of the generated geometry. A sloped
    // safety margin lets an orbit climb over a bank before the lens reaches it.
    internal float[,] Clearance()
    {
        var peaks = new float[41,41];
        var result = new float[41,41];
        foreach (var p in points)
        {
            var i = RoundToInt(p.X*2) + 20;
            var j = RoundToInt(p.Z*2) + 20;
            if (i is < 0 or > 40 || j is < 0 or > 40) continue;
            peaks[i,j] = Max(peaks[i,j],p.Y + .29f);
        }
        for (var i = 0; i <= 40; i++)
        for (var j = 0; j <= 40; j++)
        {
            var h = 1.02f;
            for (var u = Max(0,i-6); u <= Min(40,i+6); u++)
            for (var v = Max(0,j-6); v <= Min(40,j+6); v++)
            {
                var d = Sqrt((u-i)*(u-i)+(v-j)*(v-j));
                h = Max(h,peaks[u,v] - .67f * Max(0,d-1));
            }
            result[i,j] = Min(4.18f,h);
        }
        return result;
    }

    private void Outcrop(Vector3 p, float size, int variation)
    {
        var h = size * (marine ? .77f : .59f);
        Stone(p,size,h);
        for (var i = 0; i < 6; i++)
        {
            var side = p + Ray(i * 2.37f) * size * R(.64f,1.09f);
            var q = At(side.X,side.Z);
            Stone(q,size * R(.22f,.57f),h * R(.26f,.67f));
            Grass(q,size * R(.44f,.93f),marine && !reef);
        }
        var root = p + Vector3.Up * h * .76f;
        if (!marine)
        {
            for (var i = 0; i < 5; i++)
            {
                var q = p + Ray(i*1.26f) * size;
                Grass(At(q.X,q.Z), size * R(.66f,1.46f), false);
            }
            return;
        }
        if (!reef)
        {
            Grass(root, Min(2.21f,size * 2.31f), true);
            Grass(root + Vector3.Right * size * .33f, size * 1.38f, true);
            if (variation % 3 == 0) Sponges(root, size * .52f);
            return;
        }
        var tone = variation == 0 ? Colonies[2] : variation == 1 ? Colonies[0] : Colonies[rng.Next(Colonies.Length)];
        for (var i = 0; i < 3; i++)
        {
            var q = root + Ray(i * 2.09f) * size*.48f - Vector3.Up*size*.18f;
            Antler(q, (Vector3.Up + Ray(i * 2.09f)).Normalized(), size * .264f, Colonies[(variation+i)%6], 2);
        }
        if (variation % 3 != 1)
        {
            for (var i = 0; i < 5; i++)
            {
                var direction = (Vector3.Up + Ray(i * Tau / 5 + seed) * R(.25f,1.34f)).Normalized();
                Antler(root, direction, size * R(.31f,.449f), tone, 3);
            }
        }
        else
        {
            var support = root - Vector3.Up * size * .16f;
            for (var i = 0; i < 7; i++)
            {
                var stalk = root + Vector3.Up * (i * .089f * size);
                var center = stalk + Ray(i*2.4f)*size * .29f;
                Tube(support,stalk,size*.092f,size*.082f,tone.Darkened(.6f),tone.Darkened(.42f),3);
                Tube(support,center,size*.066f,size*.054f,tone.Darkened(.49f),tone.Darkened(.36f),3);
                Plate(center, size * R(.3f,.57f), tone);
                support = stalk;
            }
        }
        Sponges(root + Ray(variation) * size * .49f - Vector3.Up * .12f * size, size);
    }

    private void Stone(Vector3 p, float radius, float height)
    {
        Shade(p,radius*1.38f,.84f);
        var tone = Stones[rng.Next(Stones.Length)].Darkened(R(0,.23f));
        var around = radius >= .2f ? 13 : 7;
        var layers = radius >= .2f ? 6 : 3;
        var start = points.Count;
        var eccentricity = R(.61f,.97f);
        var phase = R(0,Tau);
        var axis = Ray(phase);
        var cross = Ray(phase + Pi * .5f);
        for (var k = 0; k <= layers; k++)
        {
            var tilt = Lerp(-.63f,Pi*.5f,k/(float)layers);
            for (var i = 0; i < around; i++)
            {
                var angle = i * Tau / around;
                var dir = axis * Cos(angle) + cross * (Sin(angle) * eccentricity);
                var n = (dir * Cos(tilt) * height/radius + Vector3.Up * Sin(tilt)).Normalized();
                var drift = 1 + .14f * Sin(3*angle + phase+tilt) + .082f * Cos(5*angle+tilt*3);
                var point = dir * (radius * Cos(tilt) * drift) + Vector3.Up * (height * Sin(tilt));
                var a = start + k*around + i;
                var b = start + k*around + (i+1)%around;
                Vertex(p+point,n,tone.Darkened(.39f * (1-Clamp(Sin(tilt),0,1))),1);
                if (k < layers) Quad(a,b,a+around,b+around);
            }
        }
    }

    private void Grass(Vector3 root, float length, bool kelp)
    {
        Shade(root,length*.33f,.32f);
        var tone = kelp ? new Color("b38832") : new Color("70b73b");
        var blades = kelp ? 7 : 10;
        for (var i = 0; i < blades; i++)
        {
            var dir = Ray(R(0,Tau));
            var side = dir.Cross(Vector3.Up);
            var h = length * R(.48f,1.13f);
            var span = h * (kelp ? .041f : .039f);
            var lean = R(.1f,.83f);
            var p = root + dir * R(0,.12f) - Vector3.Up * .068f;
            var shade = tone.Lerp(new Color("ccd262"), R(0,.34f));
            var steps = kelp ? 18 : 6;
            for (var j = 0; j <= steps; j++)
            {
                var t = j / (float)steps;
                var bend = t*t*lean;
                var mid = p + h*(Vector3.Up*(t-.23f*bend) + dir*(bend + .052f*Sin(t*8)));
                var edge = side * (span * (1-t*t) * (kelp ? 1.4f * Sin(t*Pi) + .19f : 1));
                if (kelp)
                {
                    edge = edge.Rotated(Vector3.Up,.58f*Sin(t*14 + i)) * (1+.29f*Cos(39*t+i));
                    mid += side * (.053f*h*Sin(t*8.4f+i)*t);
                }
                var n = (-dir + Vector3.Up * (t * lean + .24f * Cos(t*8))).Normalized();
                var a = points.Count;
                var hue = shade.Darkened((1-t) * .65f);
                Vertex(mid - edge,n,hue,2,t*t*h);
                Vertex(mid + edge,n,hue,2,t*t*h);
                if (j > 0) Quad(a-2,a-1,a,a+1);
            }
        }
    }

    private void Tube(Vector3 a, Vector3 b, float ra, float rb, Color tone, Color tip, int kind, int sides = 6)
    {
        var axis = (b - a).Normalized();
        var u = axis.Cross(Abs(axis.X) < .82f ? Vector3.Right : Vector3.Back).Normalized();
        var v = axis.Cross(u);
        var start = points.Count;
        for (var i = 0; i < sides; i++)
        {
            var angle = Tau * i / sides;
            var n = u * Cos(angle) + v * Sin(angle);
            var j = start + i*2;
            var k = start + ((i+1)%sides)*2;
            Vertex(a + n*ra,n,tone,kind);
            Vertex(b + n*rb,n,tip,kind);
            Quad(j,k,j+1,k+1);
        }
    }

    private void Antler(Vector3 a, Vector3 dir, float length, Color hue, int level)
    {
        var end = a + dir * length;
        var tip = level == 0 ? hue.Lightened(.69f) : hue;
        Tube(a - dir * (.1f*length), end, .17f*length, .12f*length, hue.Darkened(.21f), tip, 3);
        if (level == 0)
        {
            Tube(end, end + dir * length * .14f, length * .12f, 0, tip, Colors.Ivory, 3);
            return;
        }
        var split = Ray(R(0,Tau));
        Antler(end, (dir + .27f*Vector3.Up + .63f*split).Normalized(), length * .76f, hue, level-1);
        Antler(end - dir * length * .21f, (dir + .46f*Vector3.Up - .8f*split).Normalized(), length * .68f, hue, level-1);
    }

    private void Plate(Vector3 p, float radius, Color tone)
    {
        var start = points.Count;
        const int sides = 25;
        var phase = R(0,Tau);
        for (var i = 0; i < sides; i++)
        {
            var a = i * Tau / sides;
            var r = radius * (1 + .084f*Sin(4*a+phase) + .064f*Cos(7*a));
            var edge = p + Ray(a) * r + Vector3.Up * r * (.25f + .14f * Sin(a*3+phase));
            var n = (Vector3.Up - .29f*Ray(a)).Normalized();
            Vertex(p,Vector3.Up,tone.Darkened(.58f),3);
            Vertex(edge.Lerp(p,.1f),n,tone,3);
            Vertex(edge,n,tone.Lightened(.58f),3);
            var j = start + i*3;
            var k = start + ((i+1)%sides)*3;
            Triangle(j,j+1,k+1);
            Quad(j+1,j+2,k+1,k+2);
        }
    }

    private void Sponges(Vector3 origin, float size)
    {
        var orange = new Color("ef8c2f");
        for (var i = 0; i < 7; i++)
        {
            var dir = Ray(i * 2.39f);
            var p = origin + dir * R(.04f,.17f) * size;
            var end = p + (Vector3.Up + dir*.39f) * size * R(.27f,.55f);
            var r = size * R(.038f,.07f);
            var rim = end + Vector3.Up * r * .24f;
            Tube(p - Vector3.Up * size * .13f,end,r * .73f,r,orange.Darkened(.53f),orange,4,10);
            Tube(end,rim,r,r*.68f,orange,orange.Lightened(.35f),4,10);
            Tube(rim,end.Lerp(p,.32f),r*.68f,0,orange.Darkened(.49f),new Color("3b2015"),4,10);
        }
    }

    private void FallenLeaf(Vector3 p, float threshold, float length)
    {
        var dir = Ray(R(0,Tau));
        var side = dir.Cross(Vector3.Up);
        var shade = new Color("e68b32").Lerp(new Color("81502b"),R(0,.83f));
        var curl = R(.03f,.21f);
        for (var i = 0; i <= 10; i++)
        {
            var t = i / 10f;
            var q = p + dir * (t * length);
            var mid = At(q.X,q.Z) + Vector3.Up * (.013f + length*curl*t*t);
            var edge = side * (length * (marine ? .13f : .26f) * Sin(Pi*t) * (i%2==1 ? .95f : 1.0f));
            var fold = Vector3.Up * (length * .087f * Sin(Pi*t));
            var a = points.Count;
            shade.A = t;
            Vertex(mid - edge + fold,(Vector3.Up + .33f*side).Normalized(),shade,4.64f,threshold);
            Vertex(mid,Vector3.Up,shade,5,threshold);
            Vertex(mid + edge + fold*(1-t),(Vector3.Up - .33f*side).Normalized(),shade,5.36f,threshold);
            if (i == 0) continue;
            Quad(a-3,a-2,a,a+1);
            Quad(a-2,a-1,a+1,a+2);
        }
    }

    private void Needles(Vector3 p, float threshold)
    {
        var dir = Ray(R(0,Tau));
        var side = dir.Cross(Vector3.Up);
        var shade = new Color("bd772a").Darkened(R(.09f,.44f));
        var length = R(.23f,.44f);
        for (var i = 0; i < 16; i++)
        {
            var t = i/15f;
            var q = p + dir * (length*t);
            var mid = At(q.X,q.Z) + Vector3.Up * (.016f+.023f*t*t);
            var a = points.Count;
            Vertex(mid - side*.003f,Vector3.Up,shade,8,threshold);
            Vertex(mid + side*.003f,Vector3.Up,shade,8,threshold);
            if (i > 0) Quad(a-6,a-5,a,a+1);
            var pin = side * R(.032f,.085f);
            Vertex(mid-dir*.007f,Vector3.Up,shade,8,threshold);
            Vertex(mid+dir*.007f,Vector3.Up,shade,8,threshold);
            Vertex(mid+pin+dir*.042f,Vector3.Up,shade,8,threshold);
            Vertex(mid-pin+dir*.038f,Vector3.Up,shade,8,threshold);
            Triangle(a+2,a+3,a+4);
            Triangle(a+2,a+3,a+5);
        }
    }

    private void Driftwood(Vector3 p)
    {
        var bark = new Color("634832");
        var dir = new Vector3(.63f,.055f,-.84f);
        Tube(p,p + dir * 2.2f,.13f,.074f,bark.Darkened(.32f),bark,7,11);
        for (var i = 0; i < 8; i++)
        {
            var branch = p + dir * R(.1f,2.1f);
            var end = branch + Ray(R(0,Tau)) * R(.2f,.63f) + Vector3.Up * R(.14f,.51f);
            Tube(branch,end,.048f,.016f,bark,bark.Lightened(.17f),7);
            Tube(end,end + dir*.23f,.018f,.003f,bark,bark,7);
        }
    }

    private void Skeleton()
    {
        var bone = new Color("d3be9c");
        var axis = Ray(Pi * .5f + 1.21f);
        var side = axis.Cross(Vector3.Up);
        var p = Remains + Vector3.Up * .012f;
        Tube(p - axis * .21f,p + axis * .27f,.012f,.007f,bone,bone,6);
        for (var i = 0; i < 13; i++)
        {
            var center = p + axis * (-.16f + i*.028f);
            var span = .067f * Sin(.37f + i*.19f);
            for (var n = -1; n <= 1; n += 2)
                Tube(center,center + side * (n*span) + axis*.024f,.005f,.002f,bone,bone,6,4);
        }
    }
}
