using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using EarthB.Core;
using EarthB.Presentation;
using static EarthB.Desktop.Artwork;

namespace EarthB.Desktop;

// Keep pointer feedback on a separate layer. It never becomes part of a saved comparison card.
internal sealed class MapHint(Play game) : Control
{
    private Point? point;

    public void ShowAt(Point? next)
    {
        if (next == point) return;
        point = next;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        if (point is { } p && !game.Dialog)
            new Artwork(context, game).Describe(p);
    }
}

internal sealed partial class Artwork
{
    public static bool OnTrack(Point p) => p.X >= SeekX - 9 && p.X <= SeekEnd + 9 && Math.Abs(p.Y - SeekY) < 25;

    public void Describe(Point p)
    {
        if (!game.Preview && OnTrack(p))
        {
            var x = Math.Clamp(p.X - 47, SeekX, SeekEnd - 94);
            var t = TimeAt(game, p.X);
            Box(x, 751, 94, 32, Ink, 7, Line);
            Label(x + 12, 757, T($"{t}틱", $"Tick {t}"), 15, Paper, true, max: 70);
            return;
        }
        if (game.Pair || !MapArea.Contains(p)) return;
        var camera = game.Camera;
        var cell = TileAt(camera, p);
        var pos = camera.Position(cell);
        var size = Tile * camera.Scale;
        var left = MapX + pos.X * size;
        var top = MapY + pos.Y * size;
        var tile = game.Frame.Cells[cell];
        var people = game.Frame.People.Where(resident => resident.Cell == cell).ToArray();
        var crop = tile.Stage switch
        {
            Stage.Grain => T("낱알", "Grain"),
            Stage.Sprout => T("싹", "Sprout"),
            Stage.Ripe => T($"성숙 {tile.Count}개", $"Ripe × {tile.Count}"),
            _ => T("빈칸", "Empty")
        };
        var names = string.Join(", ", people.Take(2).Select(person => game.Name(person.Id)));
        if (people.Length > 2) names += $"  +{people.Length - 2}";
        var soil = tile.Wet ? T("젖은 땅", "Wet soil") : T("마른 땅", "Dry soil");
        var x0 = Math.Clamp(left - 92 + size / 2, MapX + 6, MapX + 418);
        var y0 = top > MapY + 94 ? top - 82 : top + size + 12;
        Box(left + 1, top + 1, size - 2, size - 2, "#19FFFFCC", 2, Paper, 2);
        Box(x0, y0, 216, 70, "#F8112427", 9, "#536F67");
        Label(x0 + 13, y0 + 11, $"{soil}    {crop}", 16, Paper, true, max: 186);
        Label(x0 + 13, y0 + 38, $"({cell % 32}, {cell / 32})   {names}", 15, Water, max: 189);
    }
}

internal sealed partial class GameWindow
{
    private readonly MapHint hint;
    private bool scrubbing;
    private static readonly Cursor Hand = new(StandardCursorType.Hand);

    private void AttachMapInput()
    {
        stage.Children.Add(hint);
        scene.PointerMoved += (_, e) =>
        {
            var p = e.GetPosition(scene);
            if (scrubbing) { Scrub(p); return; }
            var track = !Game.Preview && OnTrack(p);
            var map = Game.Pair ? PairHit(p) != null : MapArea.Contains(p);
            scene.Cursor = !Game.Dialog && (track || map) ? Hand : Cursor.Default;
            hint.ShowAt(!Game.Dialog && (track || map) ? p : null);
        };
        scene.PointerExited += (_, _) => hint.ShowAt(null);
        scene.PointerPressed += HandlePointer;
        scene.PointerReleased += (_, e) =>
        {
            if (!scrubbing) return;
            Scrub(e.GetPosition(scene));
            FinishScrub();
            e.Pointer.Capture(null);
        };
        scene.PointerCaptureLost += (_, _) => FinishScrub();
    }

    private void Scrub(Point p)
    {
        var time = TimeAt(Game, p.X);
        if (time == Game.Tick) return;
        Game.Seek(time);
        Refresh();
    }

    private void FinishScrub()
    {
        if (!scrubbing) return;
        scrubbing = false;
        Game.EndScrub();
        Refresh();
    }

    private (int Side, int Cell)? PairHit(Point point)
    {
        for (var i = 0; i < 2; i++)
        {
            var left = PairLeft + i * PairGap;
            if (new Rect(left, PairTop, PairSize, PairSize).Contains(point))
                return (i, (int)((point.X - left) * 32 / PairSize) + 32 * (int)((point.Y - PairTop) * 32 / PairSize));
            if (Game.Selected.RainCell is int center && new Rect(left + 1.5, 504.5, 301, 129).Contains(point))
            {
                var dx = (int)((point.X - left - 1.5) / 43) - 3;
                var dy = (int)((point.Y - 504.5) / 43) - 1;
                return (i, (center / 32 + dy + 32) % 32 * 32 + (center % 32 + dx + 32) % 32);
            }
        }
        return null;
    }

    private void HandlePointer(object? sender, PointerPressedEventArgs e)
    {
        if (Game.Dialog || scrubbing || !e.GetCurrentPoint(scene).Properties.IsLeftButtonPressed) return;
        var p = e.GetPosition(scene);
        hint.ShowAt(null);
        if (!Game.Preview && OnTrack(p))
        {
            e.Pointer.Capture(scene);
            scrubbing = true;
            Game.StartScrub();
            Game.Seek(TimeAt(Game, p.X));
        }
        else if (Game.Pair)
        {
            if (PairHit(p) is not { } hit) return;
            var history = hit.Side == 0 ? Game.Session.Original : Game.Selected;
            var people = history.At(Game.Tick).People.Where(a => a.Cell == hit.Cell).ToArray();
            if (people.Length == 0) return;
            var next = (Array.FindIndex(people, a => a.Id == Game.Person.Id) + 1) % people.Length;
            Game.Run(Intent.Pin, () => Game.Pin(people[next].Id));
        }
        else if (MapArea.Contains(p))
        {
            var cell = TileAt(Game.Camera, p);
            Game.Run(Game.Preview ? Intent.Preview : Intent.Pin, () => Game.SelectCell(cell));
        }
        Refresh();
    }
}
