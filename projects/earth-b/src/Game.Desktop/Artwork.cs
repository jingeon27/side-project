using System.Globalization;
using Avalonia;
using Avalonia.Media;
using EarthB.Core;
using EarthB.Session;

namespace EarthB.Desktop;

internal sealed partial class Artwork(DrawingContext context, Play game)
{
    public const string Ink = "#101F22", Paper = "#F2F0DE", Light = "#B1C8BD", Muted = "#8BA8A3",
        Accent = "#FFDA85", Water = "#82DBE0", Line = "#30474A", Panel = "#1A3033";
    private static readonly Dictionary<string, IBrush> Brushes = new();
    private static readonly FontFamily Sans = new(OperatingSystem.IsMacOS() ? "Apple SD Gothic Neo" : "Malgun Gothic");
    private static readonly FontFamily Serif = new("Georgia");
    private static readonly FontFamily Mono = new(OperatingSystem.IsMacOS() ? "Menlo" : "Consolas");
    private static readonly string[] Soil = { "#C09B65", "#B8925F", "#C7A46F", "#BD9864", "#B6905E", "#C59F69" };
    private static readonly string[] Damp = { "#658C74", "#65886E", "#547D6D", "#5D896F", "#61846B", "#648972" };
    private static readonly string[] Clothes = { "#BD4237", "#31649D", "#543F6D", "#386058", "#AF5B36", "#E2AF4C" };
    private static readonly string[] Skin = { "#F8BD85", "#E7A979", "#BC7655", "#E7B47D" };
    private static readonly string[] Hair = { "#402B29", "#704237", "#2F3137", "#754B26" };

    public static IBrush Paint(string color)
    {
        if (!Brushes.TryGetValue(color, out var brush)) Brushes[color] = brush = new SolidColorBrush(Color.Parse(color));
        return brush;
    }

    private string T(string ko, string en) => game.Text(ko, en);
    private void Box(double x, double y, double w, double h, string fill, double radius = 0, string? border = null, double thickness = 1) =>
        context.DrawRectangle(Paint(fill), border == null ? null : new Pen(Paint(border), thickness), new Rect(x, y, w, h), radius, radius);

    private void Bar(double x, double y, double end, string color = Line, double width = 1) =>
        context.DrawLine(new Pen(Paint(color), width), new Point(x, y), new Point(end, y));
    private void Disc(double x, double y, double r, string fill, string? trim = null, double stroke = 1) =>
        context.DrawEllipse(Paint(fill), trim == null ? null : new Pen(Paint(trim), stroke), new Point(x, y), r, r);
    private void Label(double x, double y, string text, double size = 17, string color = Paper, bool bold = false,
        bool right = false, FontFamily? family = null, double max = 0)
    {
        var type = new Typeface(family ?? Sans, FontStyle.Normal, bold ? FontWeight.Bold : FontWeight.Normal);
        var line = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, type, size, Paint(color));
        if (max > 0 && line.Width > max) line.SetFontSize(size * max / line.Width);
        context.DrawText(line, new Point(right ? x - line.Width : x, y));
    }

    private void Person(double x, double y, int id, double p = 1, bool step = false)
    {
        var shirt = Clothes[id % Clothes.Length];
        var skin = Skin[id / 3 % Skin.Length];
        var hair = Hair[id / 7 % Hair.Length];
        void Pixel(double dx, double dy, double w, double h, string color) =>
            Box(x + dx * p, y + dy * p, w * p, h * p, color);
        Pixel(-5, 6, 11, 2, "#6234271D");
        Pixel(-3, 4, 2, step ? 2 : 3, "#352931");
        Pixel(1, 4, 2, 3, "#352931");
        Pixel(-4, 0, 8, 5, "#372E34");
        Pixel(-3, 0, 6, 4, shirt);
        Pixel(-2, 0, 4, 1, "#FCDFAC");
        Pixel(-5, 1, 2, 2, skin);
        Pixel(3, 1, 2, 2, skin);
        Pixel(-4, -6, 8, 6, hair);
        Pixel(-3, -7, 6, 1, hair);
        Pixel(-3, -5, 5, 1, "#AD7046");
        Pixel(-3, -4, 6, 4, skin);
        Pixel(-2, -3, 1, 2, Ink);
        Pixel(1, -3, 1, 2, Ink);
        if (id % 3 == 2)
        {
            Pixel(-5, -6, 10, 1, "#FFDF8C");
            Pixel(-3, -8, 6, 2, "#E4A34A");
        }
    }

    private void Crop(double x, double y, Stage stage)
    {
        if (stage == Stage.Grain)
        {
            Box(x - 4, y + 2, 7, 2, "#71532E");
            Box(x - 3, y - 1, 5, 4, "#F1B734");
            Box(x - 2, y - 2, 4, 3, "#FFEEA1");
            Box(x + 1, y - 3, 2, 2, "#FFF1B7");
            return;
        }
        if (stage == Stage.Empty) return;
        Box(x - 4, y + 5, 9, 2, "#45371E");
        Box(x - 1, y - 4, 2, 10, "#284E36");
        Box(x - 5, y - 2, 5, 3, "#244C36");
        Box(x - 5, y - 3, 4, 2, "#B9E374");
        Box(x + 1, y - 4, 5, 3, "#3B6539");
        Box(x + 2, y - 5, 4, 2, "#CDE777");
        if (stage == Stage.Sprout) return;
        for (var i = -1; i <= 1; i++)
        {
            var dx = x + i * 4;
            var dy = y - 1 - (i == 0 ? 3 : 0);
            Box(dx - 1, dy, 2, 7, "#8B5D25");
            Box(dx - 2, dy - 4, 4, 6, "#B2691D");
            Box(dx - 1, dy - 5, 3, 5, "#FFD42F");
            Box(dx, dy - 6, 2, 3, "#FFF89B");
        }
    }

    public const int MapX = 352, MapY = 85, Tile = 20;
    private static (int X, int Y) Position(int cell) =>
        (MapX + cell % 32 * Tile + 10, MapY + cell / 32 * Tile + 10);

    public const int PairLeft = 358, PairGap = 325, PairTop = 135, PairSize = 304;

    private void CompareMaps()
    {
        for (var side = 0; side < 2; side++)
        {
            var history = side == 0 ? game.Session.Original : game.Selected;
            var frame = history.At(game.Tick);
            var left = PairLeft + side * PairGap;
            var tint = side == 0 ? Accent : Water;
            Label(left, 91, side == 0 ? T("원본", "Original") : T("비가 내린 역사", "Rain history"), 21, tint, true);
            Label(left + PairSize, 95, T($"{game.Tick}틱", $"Tick {game.Tick}"), 16, Light, right: true);
            const double scale = PairSize / 640.0;
            using (context.PushTransform(new Matrix(scale, 0, 0, scale, left - MapX * scale, PairTop - MapY * scale)))
                Board(history);
            if (game.Selected.RainCell is not int center) continue;
            var tile = frame.Cells[center];
            var state = tile.Stage switch
            {
                Stage.Empty => T("빈칸", "Empty"),
                Stage.Grain => T("낱알", "Grain"),
                Stage.Sprout => T("싹", "Sprout"),
                _ => T($"성숙  {tile.Count}개", $"Ripe  × {tile.Count}")
            };
            Label(left, 468, T("선택한 칸", "Selected tile"), 16, Light);
            Label(left + PairSize, 468, (tile.Wet ? T("젖은 땅", "Wet") : T("마른 땅", "Dry")) + "  /  " + state, 16, tint, true, true);
            // Zoom both views around the very same terrain coordinate, including across a map edge.
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -3; dx <= 3; dx++)
            {
                var id = ((center / 32 + dy + 32) % 32) * 32 + (center % 32 + dx + 32) % 32;
                var cell = frame.Cells[id];
                var x = left + 152 + dx * 43;
                var y = 569 + dy * 43;
                Box(x - 21, y - 21, 42, 42, cell.Wet ? Damp[0] : Soil[1], 1);
                using (context.PushTransform(new Matrix(2.1, 0, 0, 2.1, x, y)))
                    Crop(0, 0, cell.Stage);
                var person = frame.People.FirstOrDefault(p => p.Cell == id);
                if (frame.People[person.Id].Cell == id)
                    Person(x + (cell.Count > 0 ? 7 : 0), y, person.Id, 1.7);
                if (id == center) Box(x - 20, y - 20, 40, 40, "#00000000", 1, tint, 3);
            }
        }
    }

    private void Board(History history)
    {
        var frame = history.At(game.Tick);
        Box(MapX - 5, MapY - 5, 650, 650, "#0C181B", 5, "#486053");
        for (var i = 0; i < frame.Cells.Count; i++)
        {
            var cell = frame.Cells[i];
            var (x, y) = Position(i);
            var salt = EarthB.Core.Draw.At(game.Session.Seed, 0, i, 0, 110);
            var wet = cell.Wet;
            var soil = wet ? Damp : Soil;
            Box(x - 10, y - 10, 20, 20, soil[salt % soil.Length]);
            var a = (int)(salt % 12) - 7;
            var b = (int)(salt / 521 % 12) - 7;
            if (wet)
            {
                Box(x + a, y + b, 5, 1.5, "#88B092");
                Box(x + a + 1, y + b - 2, 2, 2, "#88B092");
                if (i < 32 || !frame.Cells[i - 32].Wet) Box(x - 10, y - 10, 20, 2, "#496C56");
            }
            else
            {
                Box(x + a, y + b, 3, 2, "#A88353");
                Box(x - a, y - b, 2, 2, "#D2B07A");
            }
            if (cell.RainUntil > game.Tick)
                Box(x - 10, y - 10, 20, 20, "#50B1C4", 0, Water);
            Crop(x, y, cell.Stage);
        }
        var focus = frame.People[game.Person.Id];
        var (fx, fy) = Position(focus.Cell);
        for (var t = Math.Max(history.OldestTick, game.Tick - 15); t < game.Tick; t++)
        {
            var prior = Position(history.At(t).People[focus.Id].Cell);
            var next = Position(history.At(t + 1).People[focus.Id].Cell);
            if (Math.Abs(prior.X - next.X) + Math.Abs(prior.Y - next.Y) != Tile) continue;
            context.DrawLine(new Pen(Paint("#A9FFF1B7"), 2.5), new Point(prior.X, prior.Y), new Point(next.X, next.Y));
            Disc(prior.X, prior.Y, 2, Paper);
        }
        foreach (var person in frame.People)
        {
            if (person.Id == focus.Id) continue;
            var (x, y) = Position(person.Cell);
            Person(x, y, person.Id, 1, (frame.Tick + person.Id) % 2 == 0);
        }
        Disc(fx, fy, 14, "#86121E25", Paper, 2);
        Person(fx, fy, focus.Id, 1.25);
        if (game.IsOriginal && game.Tick == game.ChoiceTick)
        {
            if (game.Preview)
                foreach (var drop in game.Choices)
                {
                    var pos = Position(drop.Cell);
                    Box(pos.X - 9, pos.Y - 9, 18, 18, "#2000FFFF", 3, Water, 1.5);
                }
            for (var n = 0; n < Math.Min(game.Choices.Count, 2); n++)
            {
                var drop = game.Choices[n];
                var (x, y) = Position(drop.Cell);
                var ty = y > MapY + 30 ? y - 24 : y + 24;
                Disc(x, ty, 10, Ink, Accent, 1.5);
                Label(x - 4.6, ty - 8, n == 0 ? "A" : "B", 14, Accent, true, family: Mono);
            }
        }
        if (game.Target is not { } chosen || game.IsOriginal && game.Tick != game.ChoiceTick) return;
        var center = Position(chosen.Cell);
        var tint = game.Preview || !game.IsOriginal ? Water : Accent;
        Box(center.X - 10, center.Y - 10, 20, 20, "#2000FFFF", 2, Ink, 4);
        Box(center.X - 10, center.Y - 10, 20, 20, "#2000FFFF", 2, tint, 2);
    }
}
