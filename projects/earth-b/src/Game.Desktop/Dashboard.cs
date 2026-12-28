using Avalonia;
using Avalonia.Media;
using EarthB.Core;
using EarthB.Presentation;

namespace EarthB.Desktop;

internal sealed partial class Artwork
{
    public void Draw()
    {
        Box(0, 0, 1440, 840, Ink);
        Box(0, 0, 1440, 62, "#13272A");
        Bar(0, 62, 1440);
        Disc(48, 31, 16, "#30565A", Water, 1.5);
        Box(38, 21, 13, 6, "#A5CA89");
        Box(42, 26, 13, 8, "#A5CA89");
        Box(48, 32, 6, 10, "#A5CA89");
        Disc(62, 19, 3, Accent);
        Label(78, 12, "Earth B", 30, Paper, true, family: Serif);
        Label(222, 21, game.Session.Prepared ? T("마지막 한 줌", "The Last Handful") : T("자유 세계", "Open world"), 17, Light, true);
        Label(550, 21, game.IsOriginal ? T("원본 역사", "Original history") :
            T($"비가 내린 역사  #{game.Selected.Id}", $"Rain history  #{game.Selected.Id}"), 17, game.IsOriginal ? Paper : Water, true);
        Label(782, 21, T($"{game.Tick / 4 + 1}일째", $"Day {game.Tick / 4 + 1}"), 16, Light);
        Label(883, 20, T($"{game.Tick}틱", $"Tick {game.Tick}"), 17, Accent, true);

        if (game.Pair) CompareMaps();
        else Board(game.Selected);
        if (game.IsOriginal) Introduction();
        else Results();
        ResidentPanel();
        Timeline();
        if (game.NewWorld) NewWorldDialog();
        if (game.Pending.HasValue) SaveDialog();
        if (game.Notice.Length != 0)
        {
            Box(353, 70, 638, 43, "#F4101F22", 3);
            Label(369, 81, game.Notice, 16, Paper, true, max: 608);
        }
    }

    private void Introduction()
    {
        Label(32, 95, game.Session.Prepared ? T("준비된 시나리오", "PREPARED SCENARIO") : T("자유 관찰", "FREE PLAY"), 15, Accent, true);
        Label(32, 129, T("어느 밭에 비를", "Where should"), 34, Paper, true);
        Label(32, 170, T("내릴까요?", "it rain?"), 34, Paper, true);
        Label(32, 234, T("한 사람이 남긴 낱알을 따라가 보세요.", "Follow a grain someone left behind."), 17, Light, max: 288);
        Label(32, 262, T("비가 오면 누가 먹게 될까요?", "Who will eat it if it rains?"), 17, Light, max: 288);
        Bar(32, 314, 311);
        Label(32, 339, T("마을 현황", "Village"), 20, Paper, true);
        var frame = game.Frame;
        void Stat(int y, string title, string value, string tint = Paper)
        {
            Label(32, y, title, 17, Light);
            Label(310, y - 1, value, 18, tint, true, true);
        }
        Stat(388, T("주민", "People"), $"{frame.People.Count}");
        Stat(424, T("전체 식량", "Total grain"), $"{frame.Food}", Accent);
        Stat(460, T("지금 배고픈 주민", "Hungry now"), $"{frame.People.Count(p => p.Satiety == 0)}");
        Stat(496, T("성숙한 식물", "Ripe plants"), $"{frame.Cells.Count(c => c.Stage == Stage.Ripe)}");
        Bar(32, 547, 311);
        Label(32, 569, T("지도 읽기", "Map key"), 17, Light, true);
        Box(33, 612, 16, 16, Soil[0], 2);
        Label(60, 609, T("마른 땅", "Dry soil"), 16);
        Box(169, 612, 16, 16, Damp[0], 2);
        Box(173, 618, 7, 2, "#B1DCAA");
        Label(196, 609, T("젖은 땅", "Wet soil"), 16);
        Crop(40, 658, Stage.Grain);
        Label(59, 647, T("낱알", "Grain"), 16);
        Crop(132, 658, Stage.Sprout);
        Label(151, 647, T("싹", "Sprout"), 16);
        Crop(225, 658, Stage.Ripe);
        Label(242, 647, T("성숙", "Ripe"), 16);
        Label(32, 702, $"SEED {game.Session.Seed}", 14, Muted, family: Mono, max: 162);
    }

    private void Results()
    {
        var a = game.Baseline;
        var b = game.Alternate;
        Label(32, 96, T("두 역사 비교", "Compare histories"), 27, Paper, true, max: 283);
        if (a == null || b == null)
        {
            Label(32, 150, T("비교할 기록이 부족합니다.", "No shared interval left."), 16, Light);
            return;
        }
        Label(32, 142, T($"{game.Selected.ForkTick}틱부터 {game.CompareEnd}틱 직전까지",
            $"Ticks {game.Selected.ForkTick} to {game.CompareEnd - 1}"), 16, Light);
        Label(208, 197, T("원본", "Dry"), 16, Light, true, true);
        Label(309, 197, T("강우", "Rain"), 16, Water, true, true);
        Bar(32, 229, 310);
        void Row(int y, string text, string left, string right)
        {
            Label(32, y, text, 16, Light, max: 126);
            Label(210, y, left, 17, Paper, true, true, max: 67);
            Label(310, y, right, 17, Water, true, true, max: 87);
        }
        string Tick(int t) => t < 0 ? "–" : t.ToString();
        string Name(int id) => id < 0 ? "–" : game.Name(id);
        Row(251, T("발아 시점", "Sprout tick"), Tick(a.SproutTick), Tick(b.SproutTick));
        Row(291, T("성숙 시점", "Ripe tick"), Tick(a.MatureTick), Tick(b.MatureTick));
        Row(331, T("첫 회수자", "First pickup"), Name(a.Picker), Name(b.Picker));
        Row(371, T("첫 섭취자", "First meal"), Name(a.Eater), Name(b.Eater));
        Bar(32, 414, 310);
        Row(438, T("전체 식량", "Total grain"), a.Food.ToString(), b.Food.ToString());
        Row(478, T("개인 부족 틱", "Hunger ticks"), a.HungryTicks.ToString(), b.HungryTicks.ToString());
        Row(518, T("마을 부족률", "Village hunger"), $"{a.HungerRate:P1}", $"{b.HungerRate:P1}");
        Label(32, 564, T("부족률은 포만도가 0인 주민 틱의", "Village hunger is the share of all"), 15, Muted, max: 282);
        Label(32, 588, T("비율입니다.", "resident-ticks with zero satiety."), 15, Muted, max: 282);
        if (game.Target is { } drop)
            Label(32, 632, T($"낱알 #{drop.Grain}의 계보", $"Grain #{drop.Grain} and its offspring"), 16, Accent, true, max: 282);
    }

    private void ResidentPanel()
    {
        var p = game.Person;
        Label(1032, 96, T("관심 인물", "Following"), 16, Accent, true);
        Label(1404, 96, $"#{p.Id:000}", 15, Muted, right: true, family: Mono);
        Box(1032, 135, 80, 80, "#284448", 13, "#47615C");
        Person(1072, 175, p.Id, 4);
        Label(1134, 135, game.Name(p.Id), 29, Paper, true, max: 229);
        Label(1134, 181, T($"위치  ({p.Cell % 32}, {p.Cell / 32})", $"Tile  ({p.Cell % 32}, {p.Cell / 32})"), 16, Light);
        Label(1032, 245, T("포만도", "Satiety"), 16, Light);
        for (var i = 0; i < 8; i++) Box(1135 + i * 25, 248, 21, 12, i < p.Satiety ? Accent : "#344D4D", 3);
        Label(1403, 243, p.Satiety + " / 8", 17, Paper, true, true);
        Label(1032, 281, T("소지 곡식", "Carrying"), 16, Light);
        Label(1403, 280, p.Carried + " / 6", 17, Paper, true, true);
        Label(1032, 316, T("마지막 식사", "Last meal"), 16, Light);
        Label(1403, 315, p.LastMeal == -1 ? "–" : T($"{p.LastMeal}틱", $"Tick {p.LastMeal}"), 17, Paper, true, true);
        Label(1032, 351, T("직전 행동", "Last action"), 16, Light);
        if (game.Frame.Actions.Count > 0)
        {
            var d = game.Frame.Actions[p.Id];
            var names = new[] { "위로 이동", "아래로 이동", "왼쪽으로 이동", "오른쪽으로 이동", "줍기", "내려놓기", "먹기", "기다리기" };
            Label(1403, 350, (game.English ? d.Action.ToString() : names[(int)d.Action]) +
                (d.Success ? "" : T(" 실패", " failed")), 17, Paper, true, true);
        }
        Bar(1032, 396, 1404);
        if (game.IsOriginal)
        {
            Label(1032, 420, game.Preview ? T("강우 미리보기", "Rain preview") : T("어떤 낱알을 따라갈까요?", "Choose a grain"), 22, Paper, true);
            Label(1032, 460, game.Preview ? T("한 칸이 4틱 동안 젖습니다. 원본은 유지됩니다.", "One tile, four ticks. Your original stays safe.") :
                T($"{game.ChoiceTick}틱에 마른 땅에 남은 낱알입니다.", $"Grains still on dry soil at tick {game.ChoiceTick}."), 16, Light, max: 372);
            if (game.Target is { } drop)
                Label(1032, 607, T($"선택한 낱알 #{drop.Grain}    ({drop.Cell % 32}, {drop.Cell / 32})",
                    $"Grain #{drop.Grain}    ({drop.Cell % 32}, {drop.Cell / 32})"), 15, game.Preview ? Water : Muted, max: 368);
            else Label(1032, 535, T("다른 시점을 선택해 주세요.", "Choose another point on the timeline."), 17, Light);
        }
        else
        {
            Label(1032, 422, T("비가 내린 뒤", "After the rain"), 23, Water, true);
            if (game.Alternate is { } alt)
            {
                var pickup = alt.Picker >= 0 ? T($"{alt.PickTick}틱에 {game.Name(alt.Picker)} 님이 처음 주웠습니다.",
                    $"{game.Name(alt.Picker)} picked it up at tick {alt.PickTick}.") :
                    T("기록 구간에 회수한 사람이 없습니다.", "Nobody picked it up in this interval.");
                Label(1032, 470, pickup, 17, Paper, max: 370);
                Label(1032, 503, alt.Eater >= 0 ? T($"{alt.EatTick}틱에 {game.Name(alt.Eater)} 님이 처음 먹었습니다.",
                    $"{game.Name(alt.Eater)} ate first at tick {alt.EatTick}.") : T("섭취는 확인되지 않았습니다.", "No meal was recorded."), 17, Light, max: 370);
            }
        }
    }

    public const int SeekX = 405, SeekEnd = 1288, SeekY = 792;
    private void Timeline()
    {
        Box(0, 746, 1440, 94, "#15292B");
        Bar(0, 746, 1440);
        var h = game.Selected;
        var min = h.OldestTick;
        var length = Math.Max(1, h.Tick - min);
        double X(int t) => SeekX + (double)(t - min) / length * (SeekEnd - SeekX);
        Bar(SeekX, SeekY, SeekEnd, "#435C5C", 5);
        Bar(SeekX, SeekY, X(game.Tick), Water, 5);
        var mark = game.IsOriginal ? game.ChoiceTick : h.ForkTick;
        if (mark >= min && mark <= h.Tick)
        {
            Box(X(mark) - 1, 781, 2, 22, Accent);
            Label(Math.Clamp(X(mark) - 30, SeekX, SeekEnd - 105), 756, T($"{mark}틱  개입", $"Tick {mark}  Rain"), 14, Accent, true);
        }
        Disc(X(game.Tick), SeekY, 8, Paper, Ink, 2);
        Label(SeekX, 805, min.ToString(), 14, Muted, family: Mono);
        Label(SeekEnd, 805, h.Tick.ToString(), 14, Muted, right: true, family: Mono);
        Label(1403, 779, T($"{game.Tick}틱", $"T {game.Tick}"), 19, Paper, true, true);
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
