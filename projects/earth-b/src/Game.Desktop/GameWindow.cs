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

internal sealed partial class GameWindow : Window
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly Dictionary<string, Button> controls = new();
    private readonly Canvas stage = new() { Width = 1440, Height = 840 };
    private readonly TextBox seed = new() { Width = 474, Height = 46, FontSize = 19, MaxLength = 9, VerticalContentAlignment = VerticalAlignment.Center };
    private readonly Surface scene;
    private readonly string directory;
    internal Play Game { get; }
    internal Button Button(string id) => controls[id];
    private string T(string ko, string en) => Game.Text(ko, en);

    public GameWindow(string folder, Metrics? recorder = null)
    {
        directory = folder;
        Game = new Play(folder, recorder);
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
        seed.TextChanged += (_, _) => UpdateSeed();
        hint = new MapHint(Game) { Width = 1440, Height = 840, IsHitTestVisible = false };
        AttachMapInput();
        AddHandler(KeyDownEvent, HandleKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        timer.Tick += (_, _) =>
        {
            var pair = Game.CanPair;
            var steps = Game.Speed == 16 ? 4 : 1;
            for (var i = 0; i < steps && Game.Playing; i++) Game.Next();
            scene.InvalidateVisual();
            hint.InvalidateVisual();
            if (pair != Game.CanPair || !Game.Playing || Game.Pair ||
                Math.Abs(Game.Tick - Game.ChoiceTick) <= steps) Refresh();
        };
        Closed += (_, _) => timer.Stop();
        Refresh();
    }

    private void UpdateSeed()
    {
        if (!Game.NewWorld || !controls.TryGetValue("generate", out var button)) return;
        var valid = seed.Text is { Length: > 0 } input && input.All(char.IsAsciiDigit);
        button.IsEnabled = valid;
        seed.BorderBrush = Paint(valid ? "#63897D" : Peach);
        button.Content = valid ? T("시드로 시작", "Use seed") : T("숫자 1~9자리 입력", "Enter 1–9 digits");
    }

    private void HandleKey(object? sender, KeyEventArgs e)
    {
        if (scrubbing) return;
        if (e.Key == Key.Escape && (Game.Dialog || Game.Preview)) Game.Run(Intent.Cancel, Game.Cancel);
        else if (Game.Dialog) return;
        else if (Game.IsOriginal && e.Key is Key.A or Key.B && Game.Choices.Count > (e.Key == Key.A ? 0 : 1))
            Game.Run(Game.Preview ? Intent.Preview : Intent.Pin, () => Choose(e.Key == Key.A ? 0 : 1));
        else if (Game.Preview) return;
        else if (e.Key == Key.F && !Game.Pair) Game.Run(Intent.Follow, Game.ToggleFollow);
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
        var transparent = color == Clear;
        var primary = color == Accent || color == Water;
        button.BorderBrush = Paint(color == Artwork.Panel ? "#40605A" : color);
        button.BorderThickness = new Thickness(1.3);
        button.Resources["ButtonBackgroundPointerOver"] = Paint(transparent ? "#1447FDF3" :
            color == Accent ? "#FFE5A6" : color == Water ? "#AEF1F0" : "#2D4C4C");
        button.Resources["ButtonBackgroundPressed"] = Paint(transparent ? "#2547FDF3" :
            primary ? "#C2DDAE" : "#244241");
        button.Resources["ButtonForegroundPointerOver"] = button.Foreground;
        button.Resources["ButtonForegroundPressed"] = button.Foreground;
        button.Resources["ButtonBorderBrushPointerOver"] = Paint(primary ? Paper : "#88ACA0");
        AutomationProperties.SetName(button, description ?? text);
        Canvas.SetLeft(button, x);
        Canvas.SetTop(button, y);
    }

    private void Refresh()
    {
        scene.InvalidateVisual();
        hint.InvalidateVisual();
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
            UpdateSeed();
            seed.Focus();
            seed.SelectAll();
        }
        else
        {
            Add("language", T("EN", "한국어"), 1342, 14, 70, 38, Intent.Language, Game.Language);
            if (!Game.Preview)
            {
                var hasSlot = Game.SaveExists;
                var offset = hasSlot ? 0 : 122;
                if (ResearchWindow.Included)
                    Add("research", T("연구 기록", "Research"), 884 + offset, 14, 113, 38, Intent.Replay, () =>
                    {
                        if (Game.Playing) Game.Toggle();
                        var viewer = new ResearchWindow(ResearchWindow.Bundled(), Game.English);
                        viewer.Show(this);
                    });
                Add("new", T("새 세계", "New"), 1007 + offset, 14, 92, 38, Intent.View, () =>
                {
                    seed.Text = Random.Shared.Next(1, 1000000).ToString();
                    Game.OpenNew();
                });
                var replace = hasSlot && !Game.OwnsSlot;
                Add("save", T("저장", "Save"), 1109 + offset, 14, 101, 38, replace ? Intent.View : Intent.Save,
                    replace ? () => Game.Request(Intent.Save) : Game.Save);
                if (hasSlot)
                    Add("restore", T("불러오기", "Restore"), 1220, 14, 112, 38, Intent.View,
                        () => Game.Request(Intent.Restore));
                if (!Game.Pair)
                    Add("follow", Game.Following ? T("전체 지도", "Full map") : T("따라가기", "Follow"),
                        1282, 87, 130, 38, Intent.Follow, Game.ToggleFollow, Game.Following ? Water : Artwork.Panel);
                Add("previous", "‹", 24, 770, 50, 44, Intent.Step, () => Game.Seek(Game.Tick - 1), Artwork.Panel, 24, T("이전 틱", "Previous tick"));
                Add("play", Game.Playing ? T("일시정지", "Pause") : T("재생", "Play"), 84, 770, 113, 44,
                    Game.Playing ? Intent.Pause : Intent.Play, Game.Toggle, Water);
                Add("next", "›", 207, 770, 50, 44, Intent.Step, SingleStep, Artwork.Panel, 24, T("다음 틱", "Next tick"));
                Add("speed", Game.Speed + "×", 270, 770, 78, 44, Intent.Speed, Game.CycleSpeed);
            }
            if (Game.ShowExportFolder)
                Add("folder", T("폴더 열기", "Open folder"), 842, 92, 123, 36, Intent.View, () =>
                {
                    try
                    {
                        using var process = System.Diagnostics.Process.Start(
                            new System.Diagnostics.ProcessStartInfo(directory) { UseShellExecute = true });
                    }
                    catch (System.ComponentModel.Win32Exception error)
                    {
                        throw new IOException("Cannot open the export folder.", error);
                    }
                }, Artwork.Panel, 14);
            if (Game.IsOriginal) OriginalControls();
            else BranchControls();
        }
        foreach (var id in previous)
            if (controls[id].Tag == null) controls[id].IsVisible = false;
    }

    private const string Clear = "#00000000";

    private void Choose(int index)
    {
        var preview = Game.Preview;
        Game.Choose(Game.Choices[index]);
        if (preview) Game.Prepare();
    }

    private void OriginalControls()
    {
        var g = Game;
        if (!g.Preview && g.Session.Branches.Count > 1)
            Add("switch", T("최근 분기 열기", "Last branch"), 1144, 87, 128, 38, Intent.Switch,
                () => g.Switch(g.Session.Branches.Count - 1), Artwork.Panel, 14);
        for (var i = 0; i < Math.Min(2, g.Choices.Count); i++)
        {
            var fact = g.Choices[i];
            var letter = i == 0 ? "A" : "B";
            var label = T($"{letter}     {g.Name(fact.Person)}    {fact.Tick}틱에 내려놓음",
                $"{letter}    {g.Name(fact.Person)}    Dropped at tick {fact.Tick}");
            var index = i;
            var selected = g.Target?.Grain == fact.Grain ? T("선택됨  ", "Selected  ") : "";
            Add("choice" + letter, "", 1032, 458 + 72 * i, 380, 62,
                g.Preview ? Intent.Preview : Intent.Pin, () => Choose(index), Clear, description: selected + label);
        }
        if (!g.Target.HasValue)
        {
            Add("find", T("다음 사건 찾기", "Find next event"), 1032, 655, 380, 59, Intent.Seek, () =>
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
            Add("rain", T("비 내리고 비교하기", "Rain and compare"), 1156, 655, 256, 59,
                g.Session.Branches.Count > 1 ? Intent.Rebranch : Intent.Branch, g.Rain, Water, 18);
        }
        else if (g.Tick != g.ChoiceTick)
            Add("rewind", T($"{g.ChoiceTick}틱으로 돌아가기", $"Rewind to tick {g.ChoiceTick}"), 1032, 655, 380, 59,
                Intent.Seek, () => g.Seek(g.ChoiceTick), Accent, 19);
        else if (g.Tick == g.Session.Original.Tick)
            Add("extend", T("원본을 55틱 더 관찰하기", "Observe 55 more ticks"), 1032, 655, 380, 59,
                Intent.Play, g.Extend, Accent, 18);
        else Add("preview", T("비 내릴 곳 확인하기", "Preview rain"), 1032, 655, 380, 59,
            Intent.Preview, g.Prepare, Accent, 19);
    }

    private void BranchControls()
    {
        var g = Game;
        if (g.Alternate is { } outcome)
        {
            if (g.Pair)
            {
                void Scene(string id, string label, int tick, int column, int focus = -1)
                {
                    if (tick < 0) return;
                    var selected = g.Tick == tick + 1;
                    var title = label + T($"  {tick}틱", $"  T{tick}");
                    Add(id, title, 357 + column * 128, 662, 118, 51, Intent.Seek, () =>
                    {
                        if (focus >= 0) g.Pin(focus);
                        g.Seek(tick + 1);
                    }, selected ? Water : Artwork.Panel, 15);
                }
                Scene("rainStart", T("강우", "Rain"), g.Selected.ForkTick, 0);
                Scene("sprout", T("발아", "Sprout"), outcome.SproutTick, 1);
                Scene("maturity", T("성숙", "Ripe"), outcome.MatureTick, 2);
                Scene("pickup", T("회수", "Pickup"), outcome.PickTick, 3, outcome.Picker);
                Scene("meal", T("식사", "Meal"), outcome.EatTick, 4, outcome.Eater);
                Add("showMap", T("분기 지도 확대", "Expand map"), 1270, 87, 142, 38, Intent.View, g.TogglePair, Artwork.Panel, 15);
            }
            else
                Add("showPair", T("지도 비교", "Compare"), 1144, 87, 128, 38, Intent.Compare, g.TogglePair);
            if (g.CanPair) Add("export", T("비교 카드 저장", "Export comparison"), 24, 668, 288, 46, Intent.Export, Export);
            if (g.OtherChoice is { } next)
                Add("alternative", T($"{g.Name(next.Person)}의 낱알로 다시 시도", $"Try {g.Name(next.Person)}'s grain"),
                    1032, 594, 380, 48, Intent.Alternative, g.TryOther);
        }
        if (g.Session.Branches.Count > 2 && (g.Pair || g.Alternate == null))
            Add("switch", T("다음 분기", "Next branch"), 1144, 87, 116, 38, Intent.Switch,
                () => g.Switch(g.Selected.Id % (g.Session.Branches.Count - 1) + 1), Artwork.Panel, 14);
        Add("original", T("원본으로 돌아가기", "Return to original"), 1032, 655, 380, 59,
            Intent.Return, () => g.Switch(0), Accent, 19);
    }

    private void Export()
    {
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, $"EarthB-{Game.Selected.Id}-{Guid.NewGuid():N}.png");
        using var picture = new RenderTargetBitmap(new PixelSize(1440, 746));
        using (var drawing = picture.CreateDrawingContext())
            new Artwork(drawing, Game).Draw(card: true);
        picture.Save(path);
        Game.Exported();
    }
}
