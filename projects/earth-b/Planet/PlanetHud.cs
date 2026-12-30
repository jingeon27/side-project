using EarthB.Presentation;
using EarthB.Session;
using Godot;

namespace EarthB.Planet;

// A small edge overlay leaves the center for the planet. Every visible command shares its shortcut handler.
internal partial class PlanetHud : Control
{
    private static readonly Color Paper = new("f8faf3"), Quiet = new("bed2de"), Mint = new("88efd0"),
        Gold = new("ffdb91"), Dark = new("0a1c2b"), Glass = new("081929e3"), Border = new("aacadd44");
    private readonly SystemFont sans = new() { FontNames = ["Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "Arial"] };
    private readonly SystemFont bold = new() { FontNames = ["Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "Arial"], FontWeight = 700 };
    private readonly List<(Rect2 Rect, Key Code)> actions = new();
    private readonly Dictionary<(Color, Color, int), StyleBoxFlat> panels = new();
    private readonly PlanetRun run;
    private bool english, ground, clouds;
    private int selected;
    private string notice = "";
    private bool instructions;
    private Vector2 pointer;
    private string T(string ko, string en) => english ? en : ko;
    public PlanetHud(PlanetRun game)
    {
        run = game;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    public Key At(Vector2 p)
    {
        foreach (var action in actions)
            if (action.Rect.HasPoint(p)) return action.Code;
        if (run.Tools && new Rect2(Size.X - 408, 22, 386, 703).HasPoint(p)) return Key.Unknown;
        return Key.None;
    }

    public void ShowState(bool en, bool meadow, bool weather, int cell, string message, bool hint)
    {
        english = en;
        selected = cell;
        ground = meadow;
        clouds = weather;
        notice = message;
        instructions = hint;
        pointer = GetLocalMousePosition();
        QueueRedraw();
    }

    private void Panel(Rect2 area, Color color, int corners = 12, Color? edge = null)
    {
        var line = edge ?? Colors.Transparent;
        var key = (color, line, corners);
        if (!panels.TryGetValue(key, out var style))
        {
            style = new StyleBoxFlat { BgColor = color, BorderColor = line, AntiAliasing = true };
            style.SetCornerRadiusAll(corners);
            if (edge != null) style.SetBorderWidthAll(1);
            panels.Add(key, style);
        }
        DrawStyleBox(style, area);
    }

    private void Text(float x, float y, string value, int size = 16, Color? ink = null, bool heavy = false, float center = 0)
    {
        var font = heavy ? bold : sans;
        var pen = new Vector2(Mathf.Round(x), Mathf.Round(y));
        var alignment = center > 0 ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        if (ground && !run.Tools) DrawStringOutline(font, pen, value, alignment, center > 0 ? center : -1, size, 3, new Color("07151f50"));
        DrawString(font, pen, value, alignment, center > 0 ? center : -1, size, ink ?? Paper);
    }

    private void Hit(Key code, float x, float y, float w, float h, string caption, string shortcut = "", bool active = false, int size = 16)
    {
        var area = new Rect2(x, y, w, h);
        actions.Add((area, code));
        var hover = area.HasPoint(pointer);
        var fill = active ? Mint : hover ? new Color("345568") : run.Tools ? new Color("213847") : Glass;
        Panel(area, fill, 11, hover ? Mint : Border);
        var label = active ? Dark : Paper;
        var keyWidth = shortcut.Length == 0 ? 0 : shortcut.Length * 9 + 18;
        Text(x + (keyWidth == 0 ? 0 : 4), y + h * .5f + 6, caption, size, label, true, w - keyWidth);
        if (keyWidth <= 0) return;
        Panel(new Rect2(x + w - keyWidth - 4, y + (h - 23) * .5f, keyWidth - 6, 23), active ? new Color("174a43") : new Color("102430"), 6, Border);
        Text(x + w - keyWidth - 4, y + h * .5f + 5, shortcut, 13, active ? Mint : Quiet, true, keyWidth - 6);
    }

    private void Clock()
    {
        var day = run.World.Tick / Biosphere.TicksPerDay + 1;
        DrawCircle(new Vector2(44, 51), 4, run.Paused ? Gold : Mint);
        var state = run.Paused ? T("일시 정지", "Paused") : T($"자동 성장   {run.Speed}×", $"Growing   {run.Speed}×");
        Text(57, 57, T($"{day:N0}일째     {state}", $"Day {day:N0}     {state}"), 16, Paper, true);
    }

    private void ToolPanel()
    {
        var x = Size.X - 408;
        Panel(new Rect2(x, 22, 386, 703), new Color("091a29f6"), 22, Border);
        x += 23;
        Text(x, 70, T("창조 도구", "Creator tools"), 25, Paper, true);
        Hit(Key.Tab, x + 233, 40, 107, 38, T("닫기", "Close"), "Tab", size: 14);
        Text(x, 111, T("시간", "Time"), 16, Quiet, true);
        Hit(Key.Space, x, 124, 124, 42, run.Paused ? T("재생", "Play") : T("정지", "Pause"), "Space", size: 15);
        var speeds = new[] { 1, 4, 16 };
        for (var i = 0; i < 3; i++)
            Hit(Key.Key1 + i, x + 133 + i * 71, 124, 65, 42, speeds[i] + "×", active: run.Speed == speeds[i]);
        Text(x, 191, T("스페이스바로 멈춤  ·  숫자 1, 2, 3으로 배속 변경", "Space to pause. Use 1, 2 or 3 for speed."), 14, Quiet);
        Section(x, 213, T("개입", "Intervene"));
        Hit(Key.R, x, 264, 108, 46, T("비", "Rain"), "R");
        Hit(Key.F, x + 116, 264, 108, 46, T("숲", "Forest"), "F");
        Hit(Key.V, x + 232, 264, 108, 46, T("마을", "Village"), "V");
        Text(x, 337, ground ? T("도구를 고르고 현재 풍경을 누르면 적용됩니다.", "Select a power, then click the landscape.") :
            T("도구를 고른 뒤 지구에서 땅을 한 번 누르세요.", "Choose a power, then click land on Earth."), 15, Quiet);
        Section(x, 360, T("시점과 화면", "Camera & display"));
        Hit(Key.O, x, 410, 165, 43, run.Orbit ? T("자동 회전 켬", "Orbit on") : T("자동 회전 끔", "Orbit off"), "O", run.Orbit, 15);
        Hit(Key.C, x + 175, 410, 165, 43, clouds ? T("구름 켬", "Clouds on") : T("구름 끔", "Clouds off"), "C", clouds, 15);
        Hit(Key.G, x, 463, 165, 43, ground ? T("지구 보기", "Orbit view") : T("지상 보기", "Land"), "G");
        Hit(Key.F11, x + 175, 463, 165, 43, T("전체 화면", "Full screen"), "F11", size: 15);
        Text(x, 535, T("드래그로 회전  ·  휠로 확대  ·  I로 화면 정보 숨김", "Drag to rotate, scroll to zoom, I hides the HUD."), 14, Quiet);
        Section(x, 559, T("기록과 언어", "History & language"));
        Hit(Key.H, x, 608, 219, 45, T("역사 비교와 연구", "History & research"), "H", size: 15);
        Hit(Key.L, x + 229, 608, 111, 45, T("English", "한국어"), "L", size: 14);
        if (run.Storage is PlanetStorage.Ready or PlanetStorage.Recovered)
            Text(x, 688, T("지구는 자동 저장됩니다.", "Your Earth saves automatically."), 15, Mint, true);
    }

    private void Section(float x, float y, string title)
    {
        DrawLine(new Vector2(x, y), new Vector2(x + 340, y), Border);
        Text(x, y + 34, title, 16, Quiet, true);
    }

    private void Bottom(float h)
    {
        var w = run.World;
        var displayCell = selected >= 0 && run.Power == null;
        if (displayCell)
        {
            var location = Orbit.Coordinates(Orbit.CellNormal(selected));
            var lat = $"{Math.Abs(location.Y):0.0}°{(location.Y >= 0 ? "N" : "S")}";
            var lon = $"{Math.Abs(location.X):0.0}°{(location.X >= 0 ? "E" : "W")}";
            var place = selected == Earth.Home ? T("한반도", "Korea") : w.Terrain.HeightAt(selected) <= 0 ? T("바다", "Ocean") :
                w.Town[selected] > 0 ? T("정착지", "Settlement") : w.Forest[selected] >= 35 ? T("숲", "Forest") : T("육지", "Land");
            Text(40, h - 84, place, 24, Paper, true);
            Text(40, h - 56, $"{lat}   {lon}     {PlanetTerrain.Elevation(location.X, location.Y):N0} m", 16, Paper, true);
            if (w.Terrain.Habitable(selected))
                Text(40, h - 30, T($"주민 {w.Residents[selected]:N0}명     수분 {w.Moisture[selected]}%     수목 {w.Forest[selected]}%",
                    $"People {w.Residents[selected]:N0}     Moisture {w.Moisture[selected]}%     Trees {w.Forest[selected]}%"), 16, Mint, true);
            return;
        }
        Text(40, h - 80, T("지구 인구", "Population"), 16, Quiet, true);
        Text(40, h - 35, w.Population.ToString("N0"), 34, Paper, true);
        Text(178, h - 80, T("정착지", "Towns"), 16, Quiet, true);
        Text(178, h - 35, w.Villages.ToString("N0"), 32, Paper, true);
        Text(282, h - 80, T("숲 구역", "Woodland"), 16, Quiet, true);
        Text(282, h - 35, w.Trees.ToString("N0"), 32, Paper, true);
    }

    public override void _Draw()
    {
        actions.Clear();
        var w = Size.X;
        var h = Size.Y;
        if (ground)
        {
            for (var i = 0; i < 76; i++)
            {
                var opacity = .57f * Mathf.Pow(1 - i / 76f, 2);
                DrawRect(new Rect2(0, i * 2, w, 2), new Color(.01f, .04f, .068f, opacity));
                DrawRect(new Rect2(0, h - 2 - i * 2, w, 2), new Color(.01f, .042f, .068f, opacity * 1.3f));
            }
        }
        Clock();
        Bottom(h);
        if (run.Tools) ToolPanel();
        else
        {
            Hit(Key.Tab, w - 178, 32, 144, 46, T("창조 도구", "Tools"), "Tab");
            if (run.Power == null)
                Hit(Key.G, w - 218, h - 85, 184, 49, ground ? T("지구로 돌아가기", "Back to Earth") :
                    selected < 0 ? T("한반도 내려가기", "Visit Korea") : T("지상 내려가기", "Descend"), "G", size: 16);
            else Hit(Key.Escape, w - 165, h - 85, 131, 49, T("취소", "Cancel"), "Esc");
        }
        var hint = notice;
        if (run.Power is { } power)
        {
            var name = power == Blessing.Forest ? T("숲 가꾸기", "Grow a forest") : power == Blessing.Rain ? T("비 내리기", "Bring rain") : T("마을 세우기", "Found a village");
            if (hint == "") hint = name + "    ·    " + (ground ? T("풍경을 클릭하세요", "Click the landscape") : T("육지를 선택하세요", "Select land"));
        }
        if (run.Storage is PlanetStorage.Unavailable or PlanetStorage.Conflict or PlanetStorage.Retry)
            hint = run.Storage == PlanetStorage.Retry ? T("저장 재시도 대기 중", "Save pending") : T("저장이 중단되었습니다. 기존 파일을 보존합니다.", "Saving stopped. The existing file is safe.");
        if (hint.Length > 0)
        {
            var size = Math.Max(200, bold.GetStringSize(hint, fontSize: 17).X + 50);
            Panel(new Rect2((w - size) * .5f, h - 83, size, 45), Glass, 22, Border);
            Text((w - size) * .5f, h - 54, hint, 17, Gold, true, size);
        }
        else if (instructions && !run.Tools)
        {
            var guide = ground ? T("WASD 이동     드래그 회전     휠 확대", "WASD move     Drag to orbit     Scroll to zoom") :
                T("드래그 회전     휠 확대     더블클릭 지상 보기", "Drag to rotate     Scroll to zoom     Double-click to descend");
            Text(0, h - 28, guide, 15, Paper, true, w);
        }
    }
}
