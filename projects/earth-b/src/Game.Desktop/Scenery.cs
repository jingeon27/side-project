using Avalonia;
using Avalonia.Media;
using EarthB.Core;

namespace EarthB.Desktop;

internal sealed partial class Artwork
{
    // Decorative pixel landscape. The map and the population counts always come from the simulation.
    private void Landscape(double x, double y, bool rain)
    {
        using var clip = context.PushClip(new RoundedRect(new Rect(x, y, 288, 108), 9));
        using var pixels = context.PushRenderOptions(new RenderOptions { EdgeMode = EdgeMode.Aliased });
        void Block(int u, int v, int width, int height, string colour) =>
            Box(x + 3 * u, y + 3 * v, 3 * width, 3 * height, colour);

        var sky = rain ? new[] { "#416578", "#527889", "#649098", "#85ADA9", "#B9CDB3" }
            : new[] { "#629DA3", "#76B1AE", "#99C7B1", "#CED7A5", "#F6D998" };
        for (var i = 0; i < sky.Length; i++) Block(0, 4 * i, 96, 4, sky[i]);
        if (!rain)
        {
            for (var i = -6; i <= 6; i++)
            {
                var width = (int)Math.Sqrt(42 - i * i);
                Block(66 - width, 13 + i, width * 2 + 1, 1, i > 3 ? "#FFE398" : "#FFF0B1");
            }
        }

        void Cloud(int u, int v)
        {
            var white = rain ? "#A9BEC3" : "#FFF1C6";
            Block(u + 5, v, 6, 2, white);
            Block(u + 2, v + 1, 12, 2, white);
            Block(u, v + 3, 18, 1, white);
            Block(u + 7, v + 4, 14, 1, rain ? "#83A2AF" : "#C5DAC4");
        }
        Cloud(4, 4);
        Cloud(35, 8);
        Cloud(77, 2);
        if (rain) Cloud(57, 5);
        for (var u = 0; u < 96; u++)
        {
            var ridge = (int)(14 + 3 * Math.Sin(u * .145) + 2 * Math.Cos(u * .35));
            Block(u, ridge, 1, 22 - ridge, rain ? "#51757F" : "#75968B");
            var hill = (int)(18 + 3 * Math.Cos(u * .09 + 2.3) + Math.Sin(u * .26));
            Block(u, hill, 1, 24 - hill, rain ? "#3B626A" : "#456F64");
            var field = (int)(22 + 2 * Math.Sin(u * .075));
            Block(u, field, 1, 36 - field, rain ? "#719865" : "#C3AF56");
            Block(u, field, 1, 1, rain ? "#ABBB79" : "#FFDD7A");
            var front = (int)(29 - 2 * Math.Sin(.105 * u) - u / 22.0);
            Block(u, front, 1, 36 - front, rain ? "#35605B" : "#5B813F");
            Block(u, front, 1, 1, rain ? "#4B8D71" : "#9BAB4D");
            var grass = 32 + (int)(1.8 * Math.Sin(u * .14)) + (u * 17 % 3);
            Block(u, grass, 1, 36 - grass, "#244C42");
        }
        foreach (var (u, height) in new[] { (5, 10), (10, 14), (18, 8), (83, 10), (89, 15), (94, 7) })
        {
            Block(u, 26 - height, 1, height + 1, "#503F31");
            for (var i = 0; i < height - 2; i++)
            {
                var width = i / 3;
                Block(u - width, 26 - height + i, width * 2 + 1, 1, "#224F46");
                Block(u - width, 26 - height + i, width + 1, 1, "#336652");
            }
        }
        // A walking villager and a few foreground stalks visually connect the choice to the portrait.
        Person(x + 127, y + 73, game.Person.Id, 2.1);
        foreach (var u in new[] { 2, 16, 22, 65, 73, 80, 94 })
        {
            var h = u % 4 + 5;
            Block(u, 36 - h, 1, h, "#E7B545");
            Block(u - 1, 36 - h, 2, 3, "#F5CA54");
            Block(u, 35 - h, 1, 3, "#FFE599");
            Block(u + 1, 39 - h, 2, 1, "#F0C458");
        }
        if (rain)
            for (var i = 0; i < 40; i++)
            {
                var u = i * 37 % 96;
                var v = i * 23 % 31;
                Block(u, v, 1, 2, "#8BC5E3E0");
                Block(u - 1, v + 2, 1, 1, "#7CC5E3E0");
            }
    }

    private void Logo()
    {
        Disc(46, 33, 18, "#357572", "#8DCDAC", 1.5);
        Box(33, 23, 13, 5, "#BAE2A4");
        Box(32, 28, 17, 6, "#91CE92");
        Box(40, 33, 13, 6, "#91CE92");
        Box(44, 39, 6, 7, "#91CE92");
        Box(55, 26, 6, 5, "#B3DF98");
        Box(54, 12, 4, 7, Accent);
        Box(52, 14, 8, 3, Accent);
        Label(76, 13, "Earth B", 30, Paper, true, family: Serif);
    }

    private void Portrait(double x, double y, int id)
    {
        using var clip = context.PushClip(new RoundedRect(new Rect(x, y, 88, 88), 12));
        Box(x, y, 88, 88, "#427B73");
        Box(x, y + 17, 88, 49, "#609585");
        Box(x, y + 28, 88, 38, "#8CB29A");
        Box(x + 3, y + 13, 17, 4, "#CAE3B8");
        Box(x + 68, y + 31, 16, 4, "#D6DFAA");
        Box(x, y + 54, 88, 34, "#42644A");
        for (var i = 0; i <= 10; i++)
            Box(x + 8 * i, y + 46 + 3 * (i % 4), 8, 11, "#5F8354");
        Box(x, y + 72, 88, 16, "#344F3C");
        Person(x + 44, y + 47, id, 4.7);
    }

    private void Choice(int index, Fact drop)
    {
        var selected = drop.Grain == game.Target?.Grain;
        var y = 458 + 72 * index;
        var tint = game.Preview ? Water : Accent;
        Box(1032, y, 380, 62, selected ? game.Preview ? "#203F42" : "#343A2E" : Panel,
            9, selected ? tint : Line, selected ? 1.8 : 1);
        Box(1045, y + 14, 34, 34, selected ? tint : "#304747", 7);
        Label(1056, y + 19, index == 0 ? "A" : "B", 18, selected ? Ink : Light, true, family: Mono);
        Person(1105, y + 31, drop.Person, 2.1);
        Label(1132, y + 10, game.Name(drop.Person), 18, Paper, true, max: 200);
        Label(1132, y + 34, T($"{drop.Tick}틱에 내려놓은 낱알  #{drop.Grain}", $"Dropped at tick {drop.Tick}   #{drop.Grain}"), 15, Light, max: 219);
        Disc(1383, y + 31, 10, Ink, selected ? tint : "#57726D", 1.5);
        if (selected)
        {
            var pen = new Pen(Paint(tint), 2.4);
            context.DrawLine(pen, new Point(1378, y + 31), new Point(1382, y + 35));
            context.DrawLine(pen, new Point(1382, y + 35), new Point(1389, y + 27));
        }
    }
}
