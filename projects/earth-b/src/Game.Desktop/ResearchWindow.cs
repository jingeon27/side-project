using System.Runtime.InteropServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using EarthB.Presentation;
using EarthB.Viewer;
using static EarthB.Desktop.Artwork;

namespace EarthB.Desktop;

// The two films only read CLI records. They share the Unity viewer's validation, event index and pixels.
internal sealed class ResearchWindow : Window
{
    private readonly ReplayData[] records;
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private readonly Canvas canvas = new() { Width = 1192, Height = 818 };
    private readonly TextBlock status = new();
    private readonly TextBlock[] captions = [new(), new()];
    private readonly TextBlock[] details = [new(), new()];
    private readonly Landscape[] maps = [new(), new()];
    private readonly WriteableBitmap[] images = new WriteableBitmap[2];
    private readonly Slider slider = new() { Width = 610, Minimum = 0, Maximum = 256, TickFrequency = 1, IsSnapToTickEnabled = true };
    private readonly Button play;
    private readonly Metrics metrics = new(replay: true);
    private readonly bool english;
    private int person;
    private int control = 1;
    public int Tick { get; private set; }
    public string ControlName => records[control].condition;
    private string T(string ko, string en) => english ? en : ko;
    public static bool Included => typeof(ResearchWindow).Assembly.GetManifestResourceNames().Contains("replay-learned-10000.json");

    public static ReplayData[] Bundled() => Read(name =>
        typeof(ResearchWindow).Assembly.GetManifestResourceStream(name) ?? throw new InvalidDataException("Missing record."));

    public static ReplayData[] Read(Func<string, Stream> open)
    {
        var json = new JsonSerializerOptions { IncludeFields = true };
        var films = new List<ReplayData>();
        foreach (var condition in new[] { "learned", "random", "reactive" })
        {
            using var stream = open($"replay-{condition}-10000.json");
            var film = JsonSerializer.Deserialize<ReplayData>(stream, json) ?? throw new InvalidDataException("Empty record.");
            film.Validate();
            if (film.condition != condition || films.Count > 0 && !films[0].Comparable(film))
                throw new InvalidDataException("Cannot compare the selected maps.");
            films.Add(film);
        }
        return films.ToArray();
    }

    public ResearchWindow(ReplayData[] films, bool useEnglish)
    {
        records = films;
        english = useEnglish;
        Width = 1073;
        Height = 736;
        MinWidth = 820;
        MinHeight = 565;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Title = T("Earth B  /  연구 기록", "Earth B  /  Research replay");
        Background = Paint(Ink);
        RequestedThemeVariant = ThemeVariant.Dark;
        Content = new Viewbox { Child = canvas };
        void Place(Control item, double x, double y)
        {
            Canvas.SetLeft(item, x);
            Canvas.SetTop(item, y);
            canvas.Children.Add(item);
        }
        Button Command(int x, int y, int width, string name, Intent intent, Action run)
        {
            var button = new Button
            {
                Width = width, Height = 40, FontSize = 16, Content = name, Background = Paint(Artwork.Panel),
                Foreground = Paint(Paper), CornerRadius = new CornerRadius(7), HorizontalContentAlignment = HorizontalAlignment.Center
            };
            button.Click += (_, _) =>
            {
                var type = button == play && timer.IsEnabled ? Intent.Pause : intent;
                metrics.Click(type);
                run();
                metrics.Complete(type);
            };
            Place(button, x, y);
            return button;
        }
        Place(new TextBlock
        {
            FontSize = 22, FontWeight = FontWeight.Bold, Foreground = Paint(Paper),
            Text = T("읽기 전용 연구 기록", "Read-only research replay") + $"     /     SEED {films[0].seed}     /     {films[0].population}" +
                T("명", " residents")
        }, 54, 25);
        Command(906, 16, 230, T("대조 정책 바꾸기", "Switch control"), Intent.Switch, CycleControl);
        for (var i = 0; i < 2; i++)
        {
            var index = i;
            var x = 54 + i * 570;
            captions[i].FontSize = 18;
            captions[i].Foreground = Paint(i == 0 ? Accent : Water);
            Place(captions[i], x, 82);
            var length = films[i].size * 16;
            images[i] = new WriteableBitmap(new PixelSize(length, length), new Vector(96, 96), PixelFormat.Rgba8888, AlphaFormat.Opaque);
            var view = new Image { Source = images[i], Width = 512, Height = 512 };
            RenderOptions.SetBitmapInterpolationMode(view, BitmapInterpolationMode.None);
            view.PointerPressed += (_, e) =>
            {
                var point = e.GetPosition(view);
                var size = films[0].size;
                var cell = (int)(point.Y * size / 512) * size + (int)(point.X * size / 512);
                var here = Film(index).frames[Tick].people.Where(p => p.cell == cell).ToArray();
                if (here.Length == 0) return;
                metrics.Click(Intent.Pin);
                person = here[(Array.FindIndex(here, p => p.id == person) + 1) % here.Length].id;
                Seek(Tick);
                metrics.Complete(Intent.Pin);
            };
            Place(view, x, 121);
            details[i].FontSize = 16;
            details[i].Foreground = Paint(Paper);
            Place(details[i], x, 650);
        }
        Command(54, 702, 53, "‹", Intent.Step, () => PauseAt(Tick - 1));
        play = Command(117, 702, 108, T("재생", "Play"), Intent.Play, Toggle);
        Command(235, 702, 53, "›", Intent.Step, () => PauseAt(Tick + 1));
        Command(302, 702, 90, "1× / 4×", Intent.Speed, () =>
            timer.Interval = TimeSpan.FromMilliseconds(timer.Interval.TotalMilliseconds > 100 ? 62.5 : 250));
        slider.ValueChanged += (_, _) =>
        {
            var value = (int)Math.Round(slider.Value);
            if (value == Tick) return;
            metrics.Click(Intent.Seek);
            PauseAt(value);
            metrics.Complete(Intent.Seek);
        };
        Place(slider, 420, 705);
        status.Foreground = Paint(Accent);
        status.FontSize = 16;
        Place(status, 1052, 711);
        var markers = new ReplayIndex(records[0]).Markers;
        var labels = english ? new[] { "First sprout", "First pickup", "Reinvestment", "Other picker" } :
            new[] { "첫 발아", "첫 회수", "재투입", "타인 회수" };
        for (var i = 0; i < markers.Length; i++)
        {
            var to = markers[i];
            if (to >= 0) Command(54 + i * 191, 760, 176, labels[i] + $"   T{to - 1}", Intent.Seek, () => PauseAt(to));
        }
        Command(950, 760, 186, T("게임으로 복귀", "Back to game"), Intent.Return, Close);
        timer.Tick += (_, _) => Seek(Tick + 1);
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Left) PauseAt(Tick - 1);
            else if (e.Key == Key.Right) PauseAt(Tick + 1);
            else if (e.Key == Key.Space) Toggle();
            else if (e.Key == Key.Escape) Close();
            else return;
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        Closed += (_, _) =>
        {
            timer.Stop();
            foreach (var image in images) image.Dispose();
        };
        Seek(0);
    }

    private ReplayData Film(int i) => records[i == 0 ? 0 : control];

    public void CycleControl()
    {
        control = control == 1 ? 2 : 1;
        Seek(Tick);
    }

    private void Toggle()
    {
        if (Tick == 256) Seek(0);
        timer.IsEnabled = !timer.IsEnabled;
        play.Content = timer.IsEnabled ? T("일시정지", "Pause") : T("재생", "Play");
    }

    private void PauseAt(int time)
    {
        timer.Stop();
        play.Content = T("재생", "Play");
        Seek(time);
    }

    public void Seek(int time)
    {
        Tick = Math.Clamp(time, 0, 256);
        if (Tick == 256) { timer.Stop(); play.Content = T("재생", "Play"); }
        slider.Value = Tick;
        status.Text = $"{Tick} / 256";
        for (var i = 0; i < 2; i++)
        {
            var data = Film(i);
            var frame = data.frames[Tick];
            var resident = frame.people[person];
            var path = data.frames.Skip(Math.Max(0, Tick - 15)).Take(Math.Min(Tick + 1, 16)).Select(f => f.people[person].cell).ToArray();
            maps[i].Render(frame, data.size, person, -1, false, path);
            using (var output = images[i].Lock())
            {
                var side = maps[i].Side;
                for (var y = 0; y < side; y++)
                    Marshal.Copy(maps[i].Pixels, (side - y - 1) * side * 4, output.Address + y * output.RowBytes, side * 4);
            }
            var name = i == 0 ? T("학습 동결", "Frozen") : control == 1 ? T("무작위", "Random") : T("반응형", "Reactive");
            var hunger = (double)data.hungryTicks / (256 * data.population);
            captions[i].Text = name + T($"     최종 반복 {data.repeated}명     부족률 {hunger:P1}", $"     Final repeats {data.repeated}     Hunger {hunger:P1}");
            var action = resident.action < 0 ? "–" : english ? ((EarthB.Core.Act)resident.action).ToString() :
                new[] { "위", "아래", "왼쪽", "오른쪽", "줍기", "내려놓기", "먹기", "대기" }[resident.action];
            details[i].Text = $"#{person:000}   " +
                T($"포만도 {resident.satiety}/8     곡식 {resident.carried}/6     행동 {action}",
                    $"Satiety {resident.satiety}/8     Bag {resident.carried}/6     Action {action}");
        }
        foreach (var view in canvas.Children.OfType<Image>()) view.InvalidateVisual();
    }
}
