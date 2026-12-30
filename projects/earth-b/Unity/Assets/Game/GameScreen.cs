using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using EarthB.Core;
using EarthB.Presentation;
using EarthB.Session;
using EarthB.Viewer;
using UnityEngine;

namespace EarthB.Game
{
    public sealed class GameScreen : PlaybackScreen
    {
        public Action ReturnToPlanet;
        public bool English { get => english; set => english = value; }
        private PlayModes modes;
        private HistoryBoard board => modes.History;
        private Metrics metrics;
        private string seedField = "7";
        private string slot => modes.HistoryPath;
        private bool targetMode;
        private bool ownsSlot;
        private string pending;
        private Action confirmed;
        private int comparisonCacheEnd = -1;
        private int comparisonCacheFrom = -1;
        private int comparisonCachePerson;
        private History comparisonBranch;
        private Outcome baseline, changed;
        private GameSession Game => board.Session;
        private History Active => board.Active;
        private Frame Frame => board.Current;
        protected override int First => board.Comparing ? board.From : Active.OldestTick;
        protected override int Last => board.Comparing ? board.To : Active.Tick;
        protected override bool CanGrow => !board.Comparing;
        protected override bool ClockLocked => board.Previewing || pending != null;
        protected override string Title => (Game.Prepared ? L("마지막 한 줌  /  준비된 시나리오", "Last handful  /  Prepared scenario") :
            L("자유 생성", "Custom world")) + "    " + (Active.Id == 0 ? L("원본", "Original") : L("분기 ", "Branch ") + Active.Id);
        protected override IEnumerable<int> Markers
        {
            get
            {
                if (Game.Prepared) yield return Scenario.DecisionTick;
                if (Active.RainTick.HasValue) yield return Active.RainTick.Value;
                if (board.Comparing && changed != null)
                {
                    foreach (var t in new[] { changed.SproutTick, changed.MatureTick, changed.PickTick, changed.EatTick })
                        if (t >= 0) yield return t + 1;
                }
            }
        }

        internal void Open(PlayModes playModes, Metrics recorder)
        {
            metrics = recorder;
            modes = playModes;
            seedField = Game.Seed.ToString();
            Sync();
        }

        private void Install(GameSession game, bool saved)
        {
            modes.Install(game);
            seedField = game.Seed.ToString();
            ownsSlot = saved;
            follow = false;
            Sync();
        }

        private void Sync()
        {
            person = board.Person;
            cursor = board.Tick;
            playing = targetMode = false;
        }

        protected override void Advance()
        {
            var advancing = cursor == Active.Tick;
            board.Step();
            cursor = board.Tick;
            if (!advancing || !ownsSlot || cursor % History.Window != 0) return;
            try
            {
                ownsSlot = Game.AutoSave(slot);
                metrics.Complete(Intent.Autosave, ownsSlot ? Failure.None : Failure.Invalid);
                if (!ownsSlot) Notice(L("저장이 변경되어 자동 저장을 중단했습니다.", "Save changed. Autosave paused."));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException ||
                e is InvalidDataException || e is NotSupportedException)
            {
                metrics.Complete(Intent.Autosave, Failure.Storage);
                Notice(L("자동 저장에 실패했습니다. 수동 저장으로 다시 시도하세요.", "Autosave failed. Try saving manually."));
            }
        }
        protected override void Seek(int tick) { board.Seek(tick); cursor = board.Tick; }
        protected override void Focus(int id) { board.Focus(id); Sync(); }

        protected override void Escape()
        {
            if (pending != null) { Track("Cancel", () => { pending = null; confirmed = null; }); return; }
            if (board.Previewing) { Track("Cancel", board.Cancel); return; }
            if (board.Comparing) { Track("Return", () => board.Comparison(false)); return; }
            playing = targetMode = false;
        }

        private void Confirm(string prompt, Action action)
        {
            pending = prompt;
            confirmed = action;
            playing = false;
        }

        private void Attempt(Intent intent, Action run, string ok = null)
        {
            metrics.Click(intent);
            try
            {
                run();
                metrics.Complete(intent);
                if (ok != null) Notice(ok);
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException || ex is UnauthorizedAccessException ||
                ex is InvalidOperationException || ex is ArgumentException || ex is NotSupportedException)
            {
                var error = ex is NotSupportedException ? Failure.Unsupported : ex is InvalidDataException ? Failure.Corrupt :
                    ex is IOException || ex is UnauthorizedAccessException ? Failure.Storage : Failure.Invalid;
                metrics.Complete(intent, error);
                Notice(error switch
                {
                    Failure.Unsupported => L("저장 버전이 다릅니다. 저장할 때 사용한 빌드로 여세요.", "Use the build that wrote this save."),
                    Failure.Corrupt => L("정상 저장본을 찾지 못했습니다. 현재 세계를 유지합니다.", "No intact save found. Current world kept."),
                    Failure.Storage => L("파일을 읽거나 쓰지 못했습니다. 저장 공간과 파일을 확인하세요.", "File operation failed. Check the save and disk space."),
                    _ => L("대상이 바뀌었거나 사용할 수 없습니다. 다시 선택하세요.", "Target unavailable. Please select it again.")
                });
            }
        }

        private void Switch(int id, int tick)
        {
            board.Select(id, tick);
            Sync();
        }

        private void ReturnOriginal()
        {
            Track("Return", () => Switch(0, Active.ForkTick));
        }

        protected override void Body()
        {
            var input = Event.current;
            var returnKey = input.type == EventType.KeyUp && input.keyCode == KeyCode.H &&
                GUI.GetNameOfFocusedControl() != "seed";
            if (returnKey || Press(840, 15, 130, 35, L("H   지구로", "H   Earth")))
            {
                if (returnKey) input.Use();
                ReturnToPlanet();
                return;
            }
            if (pending != null)
            {
                Text(300, 240, 680, 100, pending, 21, Ink, true, TextAnchor.MiddleCenter);
                if (Press(400, 377, 230, 45, L("취소", "Cancel"))) Escape();
                if (Press(650, 377, 230, 45, L("계속", "Continue"), true))
                {
                    var action = confirmed;
                    pending = null;
                    confirmed = null;
                    action();
                }
                return;
            }
            if (board.Comparing) { Comparison(); return; }
            var map = board.Project();
            var cell = DrawMap(0, new Rect(326, 87, 512, 512), map, Frame.Size, board.Target);
            if (cell >= 0 && !board.Previewing)
            {
                if (Active.Id == 0 && (targetMode || !map.people.Any(p => p.cell == cell)))
                    Track("View", () => { board.SetTarget(cell); Sync(); });
                else SelectPerson(map, cell);
            }
            LeftPanel();
            RightPanel();
        }

        private void LeftPanel()
        {
            Text(32, 80, 272, 37, L($"주민 {Game.Population}명   식량 {Frame.Food}", $"{Game.Population} people   {Frame.Food} food"), 19, Accent, true);
            var hungry = Frame.People.Count(p => p.Satiety == 0);
            Text(32, 119, 278, 30, L($"굶주린 주민 {hungry}명    시드 {Game.Seed}", $"{hungry} hungry    Seed {Game.Seed}"), 15, Ink);
            Legend(32, 160);
            if (Press(32, 250, 264, 35, follow ? L("지도 원점으로", "Reset camera") : L("관심 인물 따라가기", "Follow resident"), follow, !ClockLocked))
                Track("Follow", () => follow = !follow);
            if (Press(32, 294, 264, 35, L("원본으로 돌아가기", "Return to original"), false, Active.Id != 0 && !ClockLocked))
                ReturnOriginal();
            if (Press(32, 338, 264, 35, L("다음 분기", "Next branch") + "   " + Active.Id + " / " + (Game.Branches.Count - 1),
                false, Game.Branches.Count > 1 && !ClockLocked))
                Track("Switch", () =>
                {
                    var id = (Active.Id + 1) % Game.Branches.Count;
                    Switch(id, Game.Branches[id].Tick);
                });
            var exists = File.Exists(slot) || File.Exists(slot + ".bak") || File.Exists(slot + ".bak.2");
            if (Press(32, 385, 128, 37, L("저장", "Save"), false, !ClockLocked))
            {
                playing = false;
                void Save() => Attempt(Intent.Save, () => { Game.Save(slot); ownsSlot = true; }, L("저장했습니다. 256틱마다 자동 저장합니다.", "Saved. Autosave every 256 ticks."));
                if (exists && !ownsSlot) Confirm(L("한 개뿐인 저장 슬롯을 이 세계로 교체할까요?", "Replace the save slot with this world?"), Save);
                else Save();
            }
            if (Press(168, 385, 128, 37, L("복원", "Restore"), false, exists && !ClockLocked))
                Confirm(L("저장한 세계로 돌아갈까요? 저장하지 않은 진행은 사라집니다.", "Load the saved world? Unsaved progress will be lost."),
                    () => Attempt(Intent.Restore, () =>
                    {
                        var loaded = GameSession.Load(slot);
                        Install(loaded, !loaded.Recovered);
                        Notice(loaded.Recovered ? L("백업에서 복구했습니다.", "Recovered from backup.") : L("저장한 세계를 열었습니다.", "Loaded."));
                    }));
            Text(32, 427, 264, 32, L($"복원 가능 시점   {First}~{Last}틱", $"Restorable   T{First}–{Last}"), 15, Muted);
            Text(32, 468, 264, 29, L("새 세계의 지형 시드", "Terrain seed for a new world"), 15, Muted);
            GUI.SetNextControlName("seed");
            if (!ClockLocked) seedField = GUI.TextField(new Rect(32, 503, 116, 37), seedField, 11);
            var valid = int.TryParse(seedField, out var seed);
            if (Press(156, 503, 140, 37, L("직접 만들기", "Create world"), false, valid && !ClockLocked))
                NewGame(seed);
            if (Press(32, 550, 264, 37, L("마지막 한 줌 다시 시작", "Restart last handful"), false, !ClockLocked))
                NewGame(null);
        }

        private void NewGame(int? requestedSeed)
        {
            Confirm(L("새 세계를 열까요? 기존 저장은 유지되고, 저장하지 않은 진행은 사라집니다.",
                "Start a new world? The save is kept, but unsaved progress will be lost."),
                () => Attempt(Intent.Create, () => Install(Scenario.Create(requestedSeed), false)));
        }

        private string ResidentName(int id) => Scenario.Name(id, english) + "  #" + id;
        private string When(int time) => time < 0 ? "-" : $"T{time}";

        private void RightPanel()
        {
            PersonPicker(911, 87, Game.Population, ResidentName(person), !ClockLocked);
            var p = Frame.People[person];
            Text(883, 135, 356, 30, L($"포만도 {p.Satiety}/8    소지량 {p.Carried}/6", $"Satiety {p.Satiety}/8    Bag {p.Carried}/6"), 17, Gold);
            var action = Frame.Actions.Count == 0 ? "-" : ActionName((int)Frame.Actions[person].Action);
            Text(883, 167, 353, 31, L($"마지막 식사 {When(p.LastMeal)}    행동 {action}",
                $"Last meal {When(p.LastMeal)}    Action {action}"), 15, Muted);
            Text(883, 196, 353, 31, L($"위치 ({p.Cell % Frame.Size}, {p.Cell / Frame.Size})    굶주림 {p.HungerTicks}틱",
                $"At ({p.Cell % Frame.Size}, {p.Cell / Frame.Size})    Hungry {p.HungerTicks} ticks"), 15, Muted);
            Fill(new Rect(883, 243, 356, 1), Button);
            if (board.Previewing) { PreviewPanel(); return; }
            if (Active.Id != 0)
            {
                Text(883, 263, 358, 85, L($"T{Active.ForkTick}에 선택한 한 칸에 4틱 동안 비가 내립니다. 이 역사에서는 비를 한 번 사용했습니다.",
                    $"Rain starts at T{Active.ForkTick} for four ticks on one tile. This history has spent its rain."), 17, Water);
                if (Press(883, 364, 352, 45, L("원본과 비교", "Compare histories"), true, board.CanCompare))
                    Track("Compare", () => { board.Comparison(true); Sync(); });
                if (Press(883, 426, 352, 41, L("적용 직후로 이동", "Go to first rain tick"), false, Active.ForkTick + 1 >= First && Active.ForkTick < Last))
                    Jump(Active.ForkTick + 1);
                if (!board.CanCompare) Text(883, 480, 352, 75, L("두 역사의 복원 구간이 겹치지 않습니다.", "No shared restore interval."), 15, Muted);
                return;
            }
            Text(883, 254, 356, 40, L("어느 낱알에 비를 내릴까요?", "Which grain gets the rain?"), 20, Ink, true);
            var proposals = board.Choices();
            for (var i = 0; i < Math.Min(proposals.Count, 2); i++)
            {
                var offer = proposals[i];
                var label = Scenario.Name(offer.Person, english) + L($"의 낱알 #{offer.Grain}", $"   Grain #{offer.Grain}") + $"    T{offer.Tick}";
                if (Press(883, 303 + i * 45, 352, 38, label, board.Target == offer.Cell))
                    Track("Pin", () => { board.Choose(offer); Sync(); });
            }
            if (proposals.Count == 0)
                Text(883, 308, 352, 80, L("남아 있는 낱알이 없습니다. 시간을 진행하거나 지도에서 칸을 고르세요.",
                    "No recent drop remains. Continue time or choose a tile on the map."), 16, Muted);
            if (Press(883, 402, 170, 37, L("원본 끝 보기", "See ending"))) Jump(Last);
            var back = Game.Prepared && First <= Scenario.DecisionTick ? Scenario.DecisionTick : Math.Max(First, Last - 55);
            if (Press(1063, 402, 172, 37, L($"{back}틱으로 이동", $"Back to T{back}")))
            {
                Jump(back);
                board.Focus(person);
                Sync();
            }
            if (Press(883, 449, 352, 37, targetMode ? L("지도에서 한 칸 선택 중", "Select one tile on map") :
                L("직접 강우 위치 고르기", "Choose rain target"), targetMode))
                Track("View", () => { targetMode = !targetMode; playing = false; });
            Text(883, 489, 352, 49, cursor == Last
                ? L("원본과 비교하려면 앞선 시점으로 이동하세요.", "Rewind to compare with the original.")
                : board.Target < 0 ? L("관심 인물이나 대상 칸을 고르세요.", "Pick a resident or a target tile.")
                : L($"대상 칸 ({board.Target % Frame.Size}, {board.Target / Frame.Size})   T{cursor}", $"Target ({board.Target % Frame.Size}, {board.Target / Frame.Size})   T{cursor}"), 15, Muted);
            if (Press(883, 548, 352, 45, L("여기서 새 역사 만들기", "Branch from here"), true, board.Target >= 0 && cursor < Last))
                Attempt(Intent.Preview, () => { board.Preview(); playing = targetMode = false; });
        }

        private void PreviewPanel()
        {
            Text(883, 267, 352, 46, L("강우 미리보기", "Rain preview"), 22, Water, true);
            Text(883, 323, 352, 85, L($"한 칸 ({board.Target % Frame.Size}, {board.Target / Frame.Size})\nT{cursor}부터 4틱 동안 젖은 흙이 됩니다.",
                $"One tile ({board.Target % Frame.Size}, {board.Target / Frame.Size})\nWet for four ticks from T{cursor}."), 17);
            var wet = Frame.Cells[board.Target].Wet;
            Text(883, 412, 352, 102, (wet ? L("이미 젖은 흙입니다. ", "The soil is already wet. ") : "") +
                L($"비를 한 번 사용합니다. 원본은 T{cursor}에 남겨 두고 두 역사를 T{Last}까지 비교합니다.",
                    $"Uses one rain. Return to the original at T{cursor} and compare through T{Last}."), 16, Muted);
            if (Press(883, 536, 166, 45, L("취소", "Cancel"))) Escape();
            if (Press(1059, 536, 176, 45, L("비 내리기", "Make it rain"), true))
            {
                var again = Game.Branches.Count > 1;
                if (again) metrics.Click(Intent.Rebranch);
                Attempt(Intent.Branch, () =>
                {
                    board.Confirm();
                    Sync();
                    if (again) metrics.Complete(Intent.Rebranch);
                    board.Comparison(true);
                    Sync();
                    metrics.Complete(Intent.Compare);
                });
                if (again && board.Previewing) metrics.Complete(Intent.Rebranch, Failure.Invalid);
            }
        }

        private void Comparison()
        {
            if (comparisonCacheEnd != board.To || comparisonCacheFrom != board.From ||
                comparisonCachePerson != person || comparisonBranch != Active)
            {
                baseline = board.Measure(true);
                changed = board.Measure(false);
                comparisonCacheEnd = board.To;
                comparisonCacheFrom = board.From;
                comparisonCachePerson = person;
                comparisonBranch = Active;
            }
            Text(32, 74, 397, 42, L($"원본   {cursor}틱", $"Original   Tick {cursor}"), 19, Gold, true);
            Text(449, 74, 397, 42, L($"강우 #{Active.Id}   {cursor}틱", $"Rain #{Active.Id}   Tick {cursor}"), 19, Water, true);
            for (var i = 0; i < 2; i++)
            {
                var map = board.Project(i == 0);
                var cell = DrawMap(i, new Rect(32 + i * 417, 119, 392, 392), map, Frame.Size, board.Target);
                if (cell >= 0) SelectPerson(map, cell);
            }
            if (Press(32, 532, 185, 44, L("원본으로 복귀", "Return to original"))) { ReturnOriginal(); return; }
            if (Press(227, 532, 197, 44, L("다른 낱알로 시도", "Try another grain"), true))
            {
                Track("Alternative", () =>
                {
                    var source = board.Grain;
                    Switch(0, Active.ForkTick);
                    var next = board.Choices().FirstOrDefault(x => x.Grain != source);
                    if (next.Grain > 0) { board.Choose(next); Sync(); }
                    else targetMode = true;
                });
                return;
            }
            if (Press(449, 532, 190, 44, L("분기 계속 보기", "Continue branch")))
                Track("Switch", () => board.Comparison(false));
            if (Press(649, 532, 192, 44, L("비교 카드 내보내기", "Export comparison")))
                Attempt(Intent.Export, Export, L("저장 폴더에 비교 카드를 남겼습니다.", "Comparison saved beside the game slot."));
            PersonPicker(907, 83, Game.Population, ResidentName(person));
            var label = board.Grain > 0 ? L($"낱알 #{board.Grain}의 기록", $"Grain #{board.Grain} history")
                : L("개입 당시 빈 칸", "Empty tile at intervention");
            Text(875, 126, 370, 30, label + $"    T{board.From}–T{board.To}", 16, Ink, true);
            Text(875, 154, 370, 29, L("개인 굶주림   ", "Hunger   ") + changed.HungerChange(baseline, english), 16, Water, true);
            var lines = Rows().ToArray();
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                var y = 186 + i * 31;
                Text(875, y, 145, 33, line.label, 15, Muted);
                Text(1023, y, 98, 33, line.left, 15, Gold, true);
                Text(1138, y, 108, 33, line.right, 15, Water, true);
            }
            void Scene(int column, int row, string title, int tick)
            {
                if (Press(875 + column * 124, 479 + row * 46, 116, 39, title,
                    cursor == tick + 1, tick >= board.From && tick < board.To))
                    Jump(tick + 1);
            }
            Scene(0, 0, L("강우 직후", "Rain"), Active.ForkTick);
            Scene(1, 0, L("발아", "Sprout"), changed.SproutTick);
            Scene(2, 0, L("성숙", "Ripe"), changed.MatureTick);
            Scene(0, 1, L("회수 장면", "Pickup"), changed.PickTick);
            Scene(1, 1, L("식사 장면", "Meal"), changed.EatTick);
            if (Press(1123, 525, 116, 39, L("회수자 추적", "Pin picker"), false, changed.Picker >= 0))
                Pin(changed.Picker);
            Text(875, 569, 370, 35, L("수치는 전체 비교 기간을 기준으로 합니다.", "Figures cover the full comparison period."), 14, Muted);
        }

        private IEnumerable<(string label, string left, string right)> Rows()
        {
            string Name(int id) => id < 0 ? "-" : Scenario.Name(id, english);
            string Rate(double value) => double.IsNaN(value) ? "-" : value.ToString("P1");
            yield return ("", L("원본", "Original"), L("강우", "Rain"));
            yield return (L("발아", "Sprout"), When(baseline.SproutTick), When(changed.SproutTick));
            yield return (L("성숙", "Mature"), When(baseline.MatureTick), When(changed.MatureTick));
            yield return (L("첫 회수자", "First picker"), Name(baseline.Picker), Name(changed.Picker));
            yield return (L("첫 섭취자", "First eater"), Name(baseline.Eater), Name(changed.Eater));
            yield return (L("섭취한 수량", "Grains eaten"), baseline.Eaten.ToString(), changed.Eaten.ToString());
            yield return (L("전체 식량", "Total food"), baseline.Food.ToString(), changed.Food.ToString());
            yield return (L("개인 굶주림 틱", "Hungry ticks"), baseline.HungryTicks.ToString(), changed.HungryTicks.ToString());
            yield return (L("마을 부족 비율", "Village hunger"), Rate(baseline.HungerRate), Rate(changed.HungerRate));
        }

        private void Export()
        {
            var text = new StringBuilder($"Earth B  T{board.From} - T{cursor}  {ResidentName(person)}  #{board.Grain}\n");
            foreach (var row in Rows()) text.AppendLine($"{row.label}\t{row.left}\t{row.right}");
            var path = Path.Combine(Application.persistentDataPath, $"comparison-{Guid.NewGuid():N}.txt");
            Directory.CreateDirectory(Application.persistentDataPath);
            File.WriteAllText(path, text.ToString(), Encoding.UTF8);
        }
    }
}
