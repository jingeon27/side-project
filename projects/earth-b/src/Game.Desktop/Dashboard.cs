using Avalonia;
using Avalonia.Media;
using EarthB.Core;
using EarthB.Presentation;

namespace EarthB.Desktop;

internal sealed partial class Artwork
{
    public void Draw(bool card = false)
    {
        Box(0, 0, 1440, 840, Ink);
        Box(0, 66, 335, 680, "#132728");
        Box(1008, 66, 432, 680, "#132728");
        Box(0, 0, 1440, 66, "#193032");
        Bar(0, 66, 1440);
        Logo();
        Box(218, 20, 1, 26, "#43605C");
        Label(237, 22, game.Session.Prepared ? T("마지막 한 줌", "The Last Handful") : T("자유 세계", "Open world"), 17, Light, true);
        var tint = game.IsOriginal ? Accent : Water;
        Disc(463, 33, 4.5, tint);
        Label(478, 22, game.IsOriginal ? T("원본 역사", "Original") :
            T($"강우 분기 #{game.Selected.Id}", $"Rain #{game.Selected.Id}"), 17, tint, true, max: 166);
        Label(662, 22, T($"{game.Tick / 4 + 1}일째", $"Day {game.Tick / 4 + 1}"), 17, Paper, true, max: 78);
        Label(760, 22, T($"{game.Tick}틱", $"Tick {game.Tick}"), 17, Light, max: 121);

        if (card || game.Pair) CompareMaps();
        else SingleMap();
        if (game.IsOriginal) Introduction();
        else Results();
        ResidentPanel();
        if (card) { CardDetails(); return; }
        Timeline();
        if (game.NewWorld) NewWorldDialog();
        if (game.Pending.HasValue) SaveDialog();
        if (game.Notice.Length != 0)
        {
            Box(368, 87, 604, 46, "#FA122325", 10, "#55736A");
            Label(388, 100, game.Notice, 16, Paper, true, max: game.ShowExportFolder ? 431 : 563);
        }
    }

    // A comparison card must also read well outside the game, without buttons or a mouse cursor.
    private void CardDetails()
    {
        var outcome = game.Alternate!;
        Label(1412, 22, T($"비교 기록      시드 {game.Session.Seed}", $"Comparison      Seed {game.Session.Seed}"),
            17, Light, right: true);
        Landscape(1078, 608, true);
        var food = outcome.Food - game.Baseline!.Food;
        Label(24, 685, T("전체 식량 차이", "Total grain change"), 17, Light);
        Label(312, 680, food.ToString("+0;-0;0"), 23, Paper, true, true);
        var times = new[] { game.Selected.ForkTick, outcome.SproutTick, outcome.MatureTick, outcome.PickTick, outcome.EatTick };
        var events = game.English ? new[] { "Rain", "Sprout", "Ripe", "Pickup", "Meal" } :
            new[] { "강우", "발아", "성숙", "회수", "식사" };
        Bar(361, 677, 978, Line, 2);
        for (var i = 0; i < times.Length; i++)
        {
            var x = 378 + i * 136;
            var tint = times[i] < 0 ? Muted : Water;
            Disc(x, 677, 6, tint, Ink, 2);
            Label(x - 20, 693, events[i], 15, Light, true);
            Label(x + 38, 693, times[i] < 0 ? "–" : $"T{times[i]}", 15, tint, true);
        }
    }

    private void Introduction()
    {
        Landscape(24, 87, game.Preview);
        var empty = !game.Target.HasValue;
        var step = game.Preview ? 3 : game.Tick == game.ChoiceTick && !empty ? 2 : 1;
        var tint = game.Preview ? Water : Accent;
        Label(24, 212, game.Session.Prepared ? T("준비된 시나리오", "Prepared scenario") : T("자유 관찰", "Free play"), 15, tint, true);
        for (var i = 0; i < 3; i++) Box(232 + i * 28, 220, 23, 5, i < step ? tint : Line, 2);
        var title = empty ? T("낱알을 찾아보세요", "Find a grain") : game.Preview ?
            T("여기에 비를 내릴까요?", "Let it rain here?") : step == 2 ?
            T("어느 밭에 비를 내릴까요?", "Where should it rain?") : T("누가 거두게 될까요?", "Who gets the harvest?");
        Label(24, 245, title, 26, Paper, true, max: 287);
        var line1 = empty ? T("지금은 마른 땅에 놓인 낱알이 없습니다.", "No dropped grain on dry soil here.") : game.Preview ?
            T("선택한 한 칸만 4틱 동안 젖습니다.", "One tile will stay wet for four ticks.") : step == 2 ?
            T("지도에서 낱알의 위치를 확인하세요.", "Check the grain on the map.") :
            T("오른쪽에서 낱알을 고르고", "Pick a grain on the right, then");
        var line2 = empty ? T("다음 사건을 찾거나 시간을 돌려보세요.", "Find the next event or rewind.") : game.Preview ?
            T("원본은 그대로 보관합니다.", "Your original history stays intact.") : step == 2 ?
            T("확정하기 전까지 바꿀 수 있어요.", "You can still change your choice.") :
            T($"{game.ChoiceTick}틱으로 돌아가 비를 내려보세요.", $"rewind to tick {game.ChoiceTick} and make it rain.");
        Label(24, 291, line1, 17, Light, max: 288);
        Label(24, 318, line2, 17, Light, max: 288);
        Bar(24, 359, 312);
        Label(24, 378, T("마을 현황", "Village"), 20, Paper, true);
        Label(312, 382, T($"시드 {game.Session.Seed}", $"Seed {game.Session.Seed}"), 14, Muted, right: true, max: 145);
        var frame = game.Frame;
        void Stat(int y, string title, int value, string unit, string color)
        {
            Label(24, y, title, 17, Light);
            Label(312, y - 2, value + T(unit, ""), 19, color, true, true);
        }
        Stat(424, T("주민", "Residents"), frame.People.Count, "명", Paper);
        Stat(460, T("배고픈 주민", "Hungry now"), frame.People.Count(p => p.Satiety == 0), "명", Peach);
        Stat(496, T("전체 식량", "Total grain"), frame.Food, "개", Accent);
        Stat(532, T("성숙한 식물", "Ripe plants"), frame.Cells.Count(c => c.Stage == Stage.Ripe), "개", Paper);
        Bar(24, 579, 312);
        Label(24, 600, T("지도 읽기", "Map key"), 18, Paper, true);
        Box(25, 645, 18, 18, Soil[0], 3);
        Label(52, 643, T("마른 땅", "Dry soil"), 16, Light);
        Box(175, 645, 18, 18, Damp[0], 3);
        Box(179, 653, 9, 2, "#B1DCAA");
        Label(202, 643, T("젖은 땅", "Wet soil"), 16, Light);
        Crop(34, 697, Stage.Grain);
        Label(52, 685, T("낱알", "Grain"), 16, Light);
        Crop(133, 697, Stage.Sprout);
        Label(149, 685, T("싹", "Sprout"), 16, Light);
        Crop(233, 697, Stage.Ripe);
        Label(250, 685, T("성숙", "Ripe"), 16, Light);
    }

    private void Results()
    {
        var a = game.Baseline;
        var b = game.Alternate;
        Label(24, 92, T("두 역사 비교", "Compare histories"), 26, Paper, true, max: 288);
        if (a == null || b == null)
        {
            Label(24, 144, T("공통 기록이 보관 기간을 지났습니다.", "Comparison period has expired."), 16, Light, max: 288);
            Label(24, 172, T("원본으로 돌아가 다시 시도하세요.", "Return to the original to try again."), 16, Light, max: 288);
            return;
        }
        Label(24, 132, T($"전체 비교 기간   {game.Selected.ForkTick}~{game.CompareEnd - 1}틱",
            $"Full period    T{game.Selected.ForkTick}–{game.CompareEnd - 1}"), 16, Light, max: 282);

        var tint = b.HungryTicks == a.HungryTicks ? Light : b.HungryTicks < a.HungryTicks ? Water : Peach;
        Box(24, 178, 288, 113, "#20393A", 10);
        Label(40, 192, T($"{game.Name(game.Person.Id)}의 굶주림", $"{game.Name(game.Person.Id)}'s hunger"), 16, Light, true);
        Label(40, 218, b.HungerChange(a, game.English), 25, tint, true, max: 250);
        var duration = Math.Max(1, game.CompareEnd - game.Selected.ForkTick);
        void Meter(int y, int ticks, string colour)
        {
            Box(40, y, 254, 5, Ink, 2);
            if (ticks > 0) Box(40, y, 254.0 * ticks / duration, 5, colour, 2);
        }
        Meter(259, a.HungryTicks, Accent);
        Meter(270, b.HungryTicks, Water);

        Label(214, 313, T("원본", "Original"), 16, Accent, true, true);
        Label(312, 313, T("강우", "Rain"), 16, Water, true, true);
        Bar(24, 344, 312);
        void Row(int y, string text, string left, string right)
        {
            Label(24, y, text, 16, Light, max: 123);
            Label(214, y, left, 17, Paper, true, true, max: 70);
            Label(312, y, right, 17, left == right ? Paper : Water, true, true, max: 87);
        }
        string Tick(int t) => t < 0 ? T("없음", "None") : T($"{t}틱", $"T{t}");
        string Name(int id) => id < 0 ? T("없음", "None") : game.Name(id);
        Row(358, T("첫 발아", "First sprout"), Tick(a.SproutTick), Tick(b.SproutTick));
        Row(393, T("첫 성숙", "First ripe crop"), Tick(a.MatureTick), Tick(b.MatureTick));
        Row(428, T("첫 회수자", "First picker"), Name(a.Picker), Name(b.Picker));
        Row(463, T("첫 섭취자", "First eater"), Name(a.Eater), Name(b.Eater));
        Bar(24, 500, 312);
        Row(516, T("전체 식량", "Total grain"), a.Food.ToString(), b.Food.ToString());
        Row(551, T("개인 굶주림", "Hunger ticks"), T($"{a.HungryTicks}틱", a.HungryTicks.ToString()), T($"{b.HungryTicks}틱", b.HungryTicks.ToString()));
        Row(586, T("마을 부족률", "Village hunger"), $"{a.HungerRate:P1}", $"{b.HungerRate:P1}");
        Label(24, 628, T("부족률은 포만도가 0인 주민 틱의 비율입니다.", "Share of resident-ticks at zero satiety."), 14, Muted, max: 288);
    }

    private void ResidentPanel()
    {
        var p = game.Person;
        Label(1032, 96, T("관심 인물", "Following"), 18, Paper, true);
        Portrait(1032, 140, p.Id);
        Label(1140, 145, game.Name(p.Id), 30, Paper, true, max: 179);
        Label(1412, 157, $"#{p.Id:000}", 15, Muted, right: true, family: Mono);
        Label(1140, 192, T($"위치   ({p.Cell % 32}, {p.Cell / 32})", $"Tile   ({p.Cell % 32}, {p.Cell / 32})"), 16, Light);
        void Meter(int y, string label, int value, int count, string colour)
        {
            Label(1032, y, label, 16, Light);
            for (var i = 0; i < count; i++)
            {
                var step = 208.0 / count;
                Box(1140 + i * step, y + 5, step - 4, 11, i < value ? colour : "#334B49", 3);
            }
            Label(1412, y - 1, $"{value} / {count}", 17, value == 0 ? Peach : Paper, true, true);
        }
        Meter(246, T("포만도", "Satiety"), p.Satiety, 8, Accent);
        Meter(280, T("소지 곡식", "Carrying"), p.Carried, 6, "#AAD792");
        Label(1032, 314, T("마지막 식사", "Last meal"), 16, Light);
        Label(1412, 314, p.LastMeal == -1 ? T("기록 없음", "None yet") : T($"{p.LastMeal}틱", $"Tick {p.LastMeal}"), 17, Paper, true, true);
        Label(1032, 348, T("직전 행동", "Last action"), 16, Light);
        if (game.Frame.Actions.Count > 0)
        {
            var d = game.Frame.Actions[p.Id];
            var names = new[] { "위로 이동", "아래로 이동", "왼쪽으로 이동", "오른쪽으로 이동", "줍기", "내려놓기", "먹기", "기다리기" };
            Label(1412, 348, (game.English ? d.Action.ToString() : names[(int)d.Action]) +
                (d.Success ? "" : T(" 실패", " failed")), 17, Paper, true, true);
        }
        Bar(1032, 387, 1412);
        if (game.IsOriginal)
        {
            Label(1032, 404, game.Preview ? T("강우 미리보기", "Rain preview") : T("어떤 낱알을 따라갈까요?", "Choose a grain"), 21, Paper, true);
            Label(1032, 434, game.Preview ? T("다른 낱알을 누르면 비 내릴 곳이 바뀝니다.", "Choose another grain to move the rain.") :
                T($"{game.ChoiceTick}틱에 마른 땅에 남은 낱알입니다.", $"Grains still on dry soil at tick {game.ChoiceTick}."), 15, Light, max: 380);
            for (var i = 0; i < Math.Min(2, game.Choices.Count); i++) Choice(i, game.Choices[i]);
            if (game.Target is { } drop)
            {
                Crop(1040, 622, Stage.Grain);
                Label(1056, 610, T($"선택한 낱알 #{drop.Grain}     위치 ({drop.Cell % 32}, {drop.Cell / 32})",
                    $"Grain #{drop.Grain}     Tile ({drop.Cell % 32}, {drop.Cell / 32})"), 16, game.Preview ? Water : Light, max: 350);
            }
            else Label(1032, 529, T("다른 시점을 선택해 주세요.", "Choose another point on the timeline."), 17, Light);
        }
        else Story();
    }

    private void Story()
    {
        if (game.Alternate is not { } alt) return;
        Label(1032, 410, game.Target is { } grain ?
            T($"{game.Name(grain.Person)}의 낱알  #{grain.Grain}", $"Grain #{grain.Grain} from {game.Name(grain.Person)}") :
            T("비가 내린 뒤", "After the rain"), 21, Paper, true, max: 380);
        void FactRow(int y, int id, int tick, string name, string missing)
        {
            if (id < 0) { Label(1032, y + 5, missing, 16, Light); return; }
            Person(1048, y + 14, id, 1.8);
            Label(1076, y + 3, name, 17, Light);
            Label(1210, y + 2, game.Name(id), 18, Paper, true, max: 108);
            Label(1412, y + 3, T($"{tick}틱", $"Tick {tick}"), 16, Water, true, true);
        }
        FactRow(457, alt.Picker, alt.PickTick, T("처음 주운 사람", "First pickup"), T("회수 기록 없음", "No pickup recorded"));
        FactRow(500, alt.Eater, alt.EatTick, T("처음 먹은 사람", "First meal"), T("섭취 기록 없음", "No meal recorded"));
        if (game.Target is { } drop && alt.Picker >= 0)
        {
            var same = drop.Person == alt.Picker;
            Label(1032, 552, same ? T("낱알을 놓은 사람이 직접 거뒀습니다.", "The person who left the grain picked it up.") :
                T("이웃이 먼저 거뒀습니다.", "A neighbor picked it up first."), 16, same ? Accent : Water, true, max: 378);
        }
    }

    public const int SeekX = 395, SeekEnd = 1284, SeekY = 792;
    public static int TimeAt(Play g, double x) => g.Selected.OldestTick +
        (int)Math.Round(Math.Clamp((x - SeekX) / (SeekEnd - SeekX), 0, 1) * (g.Selected.Tick - g.Selected.OldestTick));

    private void Timeline()
    {
        Box(0, 746, 1440, 94, "#182E30");
        Bar(0, 746, 1440);
        if (game.Preview)
        {
            Label(24, 772, T("A / B   낱알 선택", "A / B   Choose a grain"), 16, Light, true);
            Label(24, 800, T("Esc     미리보기 취소", "Esc     Cancel preview"), 15, Muted);
        }
        var h = game.Selected;
        var min = h.OldestTick;
        var length = Math.Max(1, h.Tick - min);
        double X(int t) => SeekX + (double)(t - min) / length * (SeekEnd - SeekX);
        Bar(SeekX, SeekY, SeekEnd, "#3F5B5B", 6);
        Bar(SeekX, SeekY, X(game.Tick), Water, 6);
        for (var i = 1; i < 20; i++)
            Box(SeekX + (SeekEnd - SeekX) * i / 20.0, 788, 1, 8, "#55162728");
        var mark = game.IsOriginal ? game.ChoiceTick : h.ForkTick;
        if (mark >= min && mark < h.Tick)
        {
            Box(X(mark) - 1, 781, 3, 22, Accent);
            Label(Math.Clamp(X(mark) - 30, SeekX, SeekEnd - 135), 756, game.IsOriginal ? T($"{mark}틱  후보지", $"Choice T{mark}") : T($"{mark}틱  강우", $"Rain at T{mark}"), 14, Accent, true);
        }
        if (game.Alternate is { } outcome)
            foreach (var t in new[] { outcome.SproutTick, outcome.MatureTick, outcome.PickTick, outcome.EatTick })
                if (t >= min && t < h.Tick) Disc(X(t + 1), SeekY, 5, Water, Ink, 1.5);
        Disc(X(game.Tick), SeekY, 9, Paper, Ink, 2);
        Label(SeekX, 805, min.ToString(), 14, Muted, family: Mono);
        Label(SeekEnd, 805, h.Tick.ToString(), 14, Muted, right: true, family: Mono);
        Label(1412, 769, T($"{game.Tick}틱", $"T {game.Tick}"), 19, Paper, true, true, max: 109);
        Label(1412, 799, game.Preview ? T("미리보기", "Preview") : game.Playing ? T("재생 중", "Playing") :
            T("일시정지", "Paused"), 14, Muted, right: true);
    }

    private void SaveDialog()
    {
        Box(0, 0, 1440, 840, "#B4091416");
        Box(445, 255, 550, 335, Panel, 16, "#637C73");
        var save = game.Pending == Intent.Save;
        Label(482, 293, save ? T("저장한 세계를 교체할까요?", "Replace the saved world?") :
            T("저장한 세계를 불러올까요?", "Restore the saved world?"), 28, Paper, true, max: 466);
        Label(482, 365, save ? T("이전 저장은 백업에 남습니다.", "The previous save will be backed up.") :
            T("저장하지 않은 진행은 사라집니다.", "Unsaved changes will be lost."), 18, Light);
        Label(482, 408, T($"저장 크기  {game.SaveBytes / 1024.0:F1} KB", $"Saved file  {game.SaveBytes / 1024.0:F1} KB"),
            16, Light);
    }

    private void NewWorldDialog()
    {
        Box(0, 0, 1440, 840, "#B4091416");
        Box(445, 216, 550, 410, Panel, 16, "#637C73");
        Label(482, 254, T("새 세계 만들기", "Create a world"), 30, Paper, true);
        Label(482, 313, T("지형 시드", "Terrain seed"), 17, Light);
        Label(482, 418, T("주민 100명, 32 × 32칸, 젖은 땅 35%", "100 residents, 32 × 32 tiles, 35% wet soil"), 17, Paper);
        Label(482, 451, T("저장하지 않은 진행은 사라집니다. 기존 저장은 남습니다.",
            "Unsaved progress will be lost. Your save remains."), 16, Light, max: 470);
    }
}
