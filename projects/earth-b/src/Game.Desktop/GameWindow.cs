using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using EarthB.Presentation;
using static EarthB.Desktop.Artwork;

namespace EarthB.Desktop;

internal sealed class Surface(Play game) : Control
{
    public override void Render(DrawingContext context) => new Artwork(context, game).Draw();
}

internal sealed class GameWindow : Window
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly Dictionary<string, Button> controls = new();
    private readonly Canvas stage = new() { Width = 1440, Height = 840 };
    private readonly TextBox seed = new() { Width = 474, Height = 46, FontSize = 19, MaxLength = 9 };
    private readonly Surface scene;
    private readonly string directory;
    internal Play Game { get; }
    internal Button Button(string id) => controls[id];
    private string T(string ko, string en) => Game.Text(ko, en);

    public GameWindow(string folder)
    {
        directory = folder;
        Game = new Play(folder);
        Title = "Earth B";
        Width = 1296;
        Height = 756;
        MinWidth = 960;
        MinHeight = 560;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        RequestedThemeVariant = ThemeVariant.Dark;
        Background = Paint(Ink);
        Content = new Viewbox { Stretch = Stretch.Uniform, Child = stage };
        scene = new Surface(Game) { Width = 1440, Height = 840 };
        stage.Children.Add(scene);
        Canvas.SetLeft(seed, 482);
        Canvas.SetTop(seed, 348);
        AutomationProperties.SetName(seed, "지형 시드 / Terrain seed");
        stage.Children.Add(seed);
        scene.PointerPressed += HandlePointer;
        AddHandler(KeyDownEvent, HandleKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        timer.Tick += (_, _) =>
        {
            var pair = Game.CanPair;
            var steps = Game.Speed == 16 ? 4 : 1;
            for (var i = 0; i < steps && Game.Playing; i++) Game.Next();
            scene.InvalidateVisual();
            if (pair != Game.CanPair || !Game.Playing || Game.Tick == Game.ChoiceTick || Game.Tick == Game.ChoiceTick + 1) Refresh();
        };
        Closed += (_, _) => timer.Stop();
        Refresh();
    }

    private void HandlePointer(object? sender, PointerPressedEventArgs e)
    {
        if (Game.Dialog || !e.GetCurrentPoint(scene).Properties.IsLeftButtonPressed) return;
        var p = e.GetPosition(scene);
        if (Game.Pair)
        {
            for (var i = 0; i < 2; i++)
            {
                var left = PairLeft + i * PairGap;
                if (!new Rect(left, PairTop, PairSize, PairSize).Contains(p)) continue;
                var cell = (int)((p.X - left) * 32 / PairSize) + 32 * (int)((p.Y - PairTop) * 32 / PairSize);
                var history = i == 0 ? Game.Session.Original : Game.Selected;
                foreach (var person in history.At(Game.Tick).People)
                    if (person.Cell == cell) { Game.Run(Intent.Pin, () => Game.Pin(person.Id)); break; }
            }
        }
        else if (new Rect(MapX, MapY, 32 * Tile, 32 * Tile).Contains(p))
        {
            var cell = (int)((p.X - MapX) / Tile) + (int)((p.Y - MapY) / Tile) * 32;
            Game.Run(Game.Preview ? Intent.Preview : Intent.Pin, () => Game.SelectCell(cell));
        }
        if (!Game.Preview && p.X >= SeekX && p.X <= SeekEnd && Math.Abs(p.Y - SeekY) < 30)
        {
            var h = Game.Selected;
            Game.Run(Intent.Seek, () => Game.Seek(h.OldestTick +
                (int)Math.Round((p.X - SeekX) * (h.Tick - h.OldestTick) / (SeekEnd - SeekX))));
        }
        Refresh();
    }

    private void HandleKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && (Game.Dialog || Game.Preview)) Game.Run(Intent.Cancel, Game.Cancel);
        else if (Game.Dialog || Game.Preview) return;
        else if (e.Key == Key.Left) Game.Run(Intent.Step, () => Game.Seek(Game.Tick - 1));
        else if (e.Key == Key.Right) Game.Run(Intent.Step, SingleStep);
        else if (e.Key == Key.Space) Game.Run(Game.Playing ? Intent.Pause : Intent.Play, Game.Toggle);
        else if (e.Key == Key.Home) Game.Run(Intent.Seek, () => Game.Seek(Game.Selected.OldestTick));
        else if (e.Key == Key.End) Game.Run(Intent.Seek, () => Game.Seek(Game.Selected.Tick));
        else return;
        e.Handled = true;
        Refresh();
    }

    private void SingleStep()
    {
        if (Game.Playing) Game.Toggle();
        Game.Next();
    }

    private void Add(string id, string text, int x, int y, int w, int h, Intent intent, Action action,
        string color = Artwork.Panel, int size = 16, string? description = null)
    {
        if (!controls.TryGetValue(id, out var button))
        {
            button = new Button
            {
                CornerRadius = new CornerRadius(8),
                FontWeight = FontWeight.SemiBold,
                Padding = new Thickness(7, 2),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = new Cursor(StandardCursorType.Hand)
            };
            button.Click += (_, _) =>
            {
                if (button.Tag is not Action perform) return;
                perform();
                Refresh();
            };
            stage.Children.Add(button);
            controls.Add(id, button);
        }
        button.IsVisible = true;
        button.Width = w;
        button.Height = h;
        button.Content = text;
        button.FontSize = size;
        button.Tag = (Action)(() => Game.Run(intent, action));
        button.Background = Paint(color);
        button.Foreground = Paint(color == Accent || color == Water ? Ink : Paper);
        button.BorderBrush = Paint(color == Artwork.Panel ? "#3F5A59" : color);
        button.BorderThickness = new Thickness(1);
        AutomationProperties.SetName(button, description ?? text);
        Canvas.SetLeft(button, x);
        Canvas.SetTop(button, y);
    }

    private void Refresh()
    {
        scene.InvalidateVisual();
        timer.Interval = TimeSpan.FromMilliseconds(Game.Speed == 1 ? 250 : 62.5);
        timer.IsEnabled = Game.Playing;
        var previous = controls.Where(p => p.Value.IsVisible).Select(p => p.Key).ToHashSet();
        foreach (var control in controls.Values) control.Tag = null;
        seed.IsVisible = Game.NewWorld;
        if (Game.Pending.HasValue)
        {
            var saving = Game.Pending == Intent.Save;
            Add("dismiss", T("취소", "Cancel"), 482, 494, 224, 48, Intent.Cancel, Game.Cancel);
            Add("confirm", saving ? T("저장 교체", "Replace save") : T("불러오기", "Restore"),
                720, 494, 236, 48, Game.Pending.Value, saving ? Game.Save : Game.Restore, Accent);
        }
        else if (Game.NewWorld)
        {
            Add("dismiss", T("취소", "Cancel"), 482, 534, 104, 48, Intent.Cancel, Game.Cancel);
            Add("tutorial", T("마지막 한 줌", "Tutorial"), 598, 534, 162, 48, Intent.Create, () => Game.Create(null));
            Add("generate", T("시드로 시작", "Use seed"), 772, 534, 184, 48, Intent.Create, () =>
            {
                if (!int.TryParse(seed.Text, out var value) || value < 0) throw new ArgumentException("Invalid seed.");
                Game.Create(value);
            }, Accent);
        }
        else
        {
            Add("language", T("EN", "한국어"), 1334, 12, 70, 37, Intent.Language, Game.Language);
            if (!Game.Preview)
            {
                if (ResearchWindow.Included)
                    Add("research", T("연구 재생", "Research"), 387, 12, 116, 37, Intent.Replay, () =>
                    {
                        if (Game.Playing) Game.Toggle();
                        var viewer = new ResearchWindow(ResearchWindow.Bundled(), Game.English);
                        viewer.Show(this);
                    });
                Add("new", T("새 세계", "New"), 1006, 12, 92, 37, Intent.View, () =>
                {
                    seed.Text = Random.Shared.Next(1, 1000000).ToString();
                    Game.OpenNew();
                });
                var replace = Game.SaveExists && !Game.OwnsSlot;
                Add("save", T("저장", "Save"), 1108, 12, 92, 37, replace ? Intent.View : Intent.Save,
                    replace ? () => Game.Request(Intent.Save) : Game.Save);
                if (Game.SaveExists)
                    Add("restore", T("불러오기", "Restore"), 1210, 12, 114, 37, Intent.View,
                        () => Game.Request(Intent.Restore));
                Add("previous", "‹", 32, 770, 50, 44, Intent.Step, () => Game.Seek(Game.Tick - 1), Artwork.Panel, 24, T("이전 틱", "Previous tick"));
                Add("play", Game.Playing ? T("일시정지", "Pause") : T("재생", "Play"), 92, 770, 105, 44,
                    Game.Playing ? Intent.Pause : Intent.Play, Game.Toggle, Water);
                Add("next", "›", 207, 770, 50, 44, Intent.Step, SingleStep, Artwork.Panel, 24, T("다음 틱", "Next tick"));
                Add("speed", Game.Speed + "×", 270, 770, 78, 44, Intent.Speed, Game.CycleSpeed);
            }
            if (Game.IsOriginal) OriginalControls();
            else BranchControls();
        }
        foreach (var id in previous)
            if (controls[id].Tag == null) controls[id].IsVisible = false;
    }

    private void OriginalControls()
    {
        var g = Game;
        if (!g.Preview && g.Session.Branches.Count > 1)
            Add("switch", T("다른 역사 열기", "View branch"), 206, 686, 116, 39, Intent.Switch,
                () => g.Switch(g.Session.Branches.Count - 1), Artwork.Panel, 14);
        for (var i = 0; i < Math.Min(2, g.Choices.Count); i++)
        {
            var fact = g.Choices[i];
            var letter = i == 0 ? "A" : "B";
            var label = T($"{letter}     {g.Name(fact.Person)}    {fact.Tick}틱에 내려놓음",
                $"{letter}    {g.Name(fact.Person)}    Dropped at tick {fact.Tick}");
            Add("choice" + letter, label, 1032, 495 + 53 * i, 372, 45,
                g.Preview ? Intent.Preview : Intent.Pin, () =>
                {
                    var wasPreview = g.Preview;
                    g.Choose(fact);
                    if (wasPreview) g.Prepare();
                }, g.Target?.Grain == fact.Grain ? "#365451" : Artwork.Panel);
        }
        if (!g.Target.HasValue)
        {
            Add("find", T("다음 사건 찾기", "Find next event"), 1032, 655, 372, 59, Intent.Seek, () =>
            {
                for (var n = 0; n < 32; n++)
                {
                    g.Next();
                    g.Seek(g.Tick);
                    if (g.Target != null) return;
                }
            }, Water);
            return;
        }
        if (g.Preview)
        {
            Add("cancel", T("취소", "Cancel"), 1032, 655, 112, 59, Intent.Cancel, g.Cancel);
            Add("rain", T("비 내리고 비교하기", "Rain and compare"), 1156, 655, 248, 59,
                g.Session.Branches.Count > 1 ? Intent.Rebranch : Intent.Branch, g.Rain, Water, 18);
        }
        else if (g.Tick != g.ChoiceTick)
            Add("rewind", T($"{g.ChoiceTick}틱으로 돌아가기", $"Rewind to tick {g.ChoiceTick}"), 1032, 655, 372, 59,
                Intent.Seek, () => g.Seek(g.ChoiceTick), Accent, 19);
        else if (g.Tick == g.Session.Original.Tick)
            Add("extend", T("원본을 55틱 더 관찰하기", "Observe 55 more ticks"), 1032, 655, 372, 59,
                Intent.Play, g.Extend, Accent, 18);
        else Add("preview", T("비 내릴 곳 확인하기", "Preview rain"), 1032, 655, 372, 59,
            Intent.Preview, g.Prepare, Accent, 19);
    }

    private void BranchControls()
    {
        var g = Game;
        if (g.Alternate is { } outcome)
        {
            if (g.Pair)
            {
                Add("rainStart", T("강우 직후", "Rain"), 358, 673, 134, 44, Intent.Seek, () => g.Seek(g.Selected.ForkTick + 1));
                if (outcome.SproutTick >= 0)
                    Add("sprout", T("발아 장면", "Sprout"), 502, 673, 138, 44, Intent.Seek, () => g.Seek(outcome.SproutTick + 1));
                if (outcome.MatureTick >= 0)
                    Add("maturity", T("성숙 장면", "Ripe"), 650, 673, 138, 44, Intent.Seek, () => g.Seek(outcome.MatureTick + 1));
                Add("showMap", T("분기 지도 확대", "Expand map"), 798, 673, 189, 44, Intent.View, g.TogglePair);
            }
            else if (g.CanPair)
                Add("showPair", T("지도 비교", "Compare maps"), 804, 674, 174, 44, Intent.Compare, g.TogglePair);
            Add("export", T("비교 카드 저장", "Export comparison"), 32, 678, 278, 46, Intent.Export, Export);
            if (outcome.Picker >= 0)
                Add("pickup", T("회수 장면", "First pickup"), 1032, 551, 178, 45, Intent.Seek, () =>
                {
                    g.Pin(outcome.Picker);
                    g.Seek(outcome.PickTick + 1);
                });
            if (outcome.Eater >= 0)
                Add("meal", T("식사 장면", "First meal"), 1224, 551, 180, 45, Intent.Seek, () =>
                {
                    g.Pin(outcome.Eater);
                    g.Seek(outcome.EatTick + 1);
                });
        }
        if (g.Session.Branches.Count > 2)
            Add("switch", T("다른 분기로 이동", "Next branch"), 1032, 608, 372, 37, Intent.Switch,
                () => g.Switch(g.Selected.Id % (g.Session.Branches.Count - 1) + 1));
        Add("original", T("원본으로 돌아가기", "Return to original"), 1032, 655, 372, 59,
            Intent.Return, () => g.Switch(0), Accent, 19);
    }

    private void Export()
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"EarthB-{Game.Selected.Id}-{Guid.NewGuid():N}.png");
        using var picture = new RenderTargetBitmap(new PixelSize(1440, 840));
        picture.Render(scene);
        picture.Save(path);
        Game.Exported(path);
    }
}
