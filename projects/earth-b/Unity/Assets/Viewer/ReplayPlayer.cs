using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace EarthB.Viewer
{
    public sealed class ReplayPlayer : PlaybackScreen
    {
        private ReplayData data, other;
        private ReplayIndex index;
        private bool comparing;
        private int grain = -1;
        private int page;
        private readonly int[] path = new int[16];
        protected override string Title => L("연구 기록  /  읽기 전용", "Research replay  /  Read only");
        protected override int First => 0;
        protected override int Last => data == null ? 0 : data.frames.Length - 1;
        protected override bool ClockLocked => data == null;
        protected override IEnumerable<int> Markers => index?.Markers ?? Array.Empty<int>();

        private static ReplayData Read(string path)
        {
            var result = JsonUtility.FromJson<ReplayData>(ReplayData.ReadFile(path));
            if (result == null) throw new InvalidDataException("Empty replay.");
            result.Validate();
            return result;
        }

        public bool Open(string path, string comparison)
        {
            try
            {
                var loaded = Read(path);
                var second = comparison == null ? null : Read(comparison);
                if (second != null && !loaded.Comparable(second)) throw new InvalidDataException("Incompatible replay.");
                index = new ReplayIndex(loaded);
                data = loaded;
                other = second;
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException ||
                ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                data = null;
                return false;
            }
        }

        protected override void Advance() => cursor++;
        protected override void Seek(int tick) => cursor = tick;
        protected override void Focus(int id) { person = id; grain = -1; }

        protected override void Body()
        {
            if (data == null)
            {
                Text(240, 280, 800, 110, L("재생 파일을 열 수 없습니다. 파일의 형식과 비교 조건을 확인하세요.",
                    "Cannot open this replay. Check the file format and comparison settings."), 22, Gold);
                return;
            }
            if (comparing) { Comparison(); return; }
            var frame = data.frames[cursor];
            var p = frame.people[person];
            Text(32, 87, 275, 45, data.condition, 21, Accent, true);
            Text(32, 132, 285, 35, L($"시드 {data.seed}   회차 {data.episode}", $"Seed {data.seed}   Map {data.episode}"), 15, Muted);
            if (Press(32, 177, 264, 39, personal ? L("관객 시야로 전환", "Audience view") : L("개인 시야로 전환", "Local view")))
                Track("View", () => { personal = !personal; grain = -1; });
            if (Press(32, 224, 264, 39, follow ? L("지도 원점으로", "Reset camera") : L("관심 인물 따라가기", "Follow resident")))
                Track("View", () => follow = !follow);
            Text(32, 288, 265, 29, L("첫 사건으로 이동", "First events"), 18, Ink, true);
            var events = english ? new[] { "Sprout", "Pickup", "Reused grain", "Other picker" }
                : new[] { "발아", "회수", "재투입", "타인 회수" };
            for (var i = 0; i < events.Length; i++)
            {
                var at = index.Markers[i];
                var label = at < 0 ? "-" : $"T{at - 1}";
                if (Press(32, 328 + i * 41, 264, 35, events[i] + "   " + label, at == cursor, at >= 0)) Jump(at);
            }
            if (other != null && Press(32, 505, 264, 40, L("두 실행 비교", "Compare runs"), true))
                Track("Compare", () => { comparing = true; personal = follow = false; });
            Text(32, 553, 264, 52, L("아래 시간축은 다음 틱이 시작되기 직전의 상태입니다.",
                "The timeline shows the state just before the next tick."), 14, Muted);
            for (var i = 0; i < path.Length; i++)
                path[i] = data.frames[Math.Max(0, cursor - i)].people[person].cell;
            var selected = frame.cells.FirstOrDefault(c => c.grain <= grain && grain < c.grain + c.count);
            var cell = DrawMap(0, new Rect(326, 87, 512, 512), frame, data.size, selected?.cell ?? -1, path);
            if (cell >= 0 && !personal)
            {
                var crop = frame.cells.FirstOrDefault(c => c.cell == cell);
                if (frame.people.Any(x => x.cell == cell)) SelectPerson(frame, cell);
                if (crop != null) Track("View", () => { grain = crop.grain; page = 0; });
            }
            PersonPicker(903, 90, data.population, L($"주민 #{person}", $"Resident #{person}"));
            Text(880, 137, 355, 30, L($"포만도 {p.satiety}/8    소지량 {p.carried}/6",
                $"Satiety {p.satiety}/8    Bag {p.carried}/6"), 17, Gold);
            if (grain > 0 && !personal) { GrainTrail(); return; }
            Text(880, 176, 356, 35, cursor == 0 ? L("초기 상태", "Initial state") :
                $"T{cursor - 1}    {ActionName(p.action)}    " + (p.success ? L("성공", "Success") : L("실패", "Failed")), 18, Ink, true);
            Text(880, 212, 354, 40, cursor == 0 ? "-" : L($"상태 {p.state}   마스크 {p.mask}   보상 {p.reward:F2}",
                $"State {p.state}   Mask {p.mask}   Reward {p.reward:F2}"), 15, Muted);
            for (var a = 0; a < 8; a++)
            {
                var allowed = (p.mask & (1 << a)) != 0;
                var score = !allowed ? "-" : p.scores.Length == 8 ? p.scores[a].ToString("0.000") : L("가능", "Legal");
                Text(880 + a % 2 * 177, 253 + a / 2 * 27, 172, 25, ActionName(a) + "  " + score,
                    15, a == p.action ? Accent : Muted, a == p.action);
            }
            Text(880, 374, 357, 33, L("최근 행동  /  최신순", "Last 16 actions, newest first"), 16, Ink, true);
            for (var i = 0; i < Math.Min(16, cursor); i++)
            {
                var past = data.frames[cursor - i].people[person];
                if (Press(880 + i % 4 * 89, 410 + i / 4 * 33, 85, 29, ActionName(past.action) + (past.success ? "" : "!"),
                    false, true, 13)) Jump(cursor - i);
            }
            Text(880, 551, 353, 52, personal
                ? L("반경 두 칸의 결과입니다. 행동 당시의 입력은 위 관찰 상태로만 주어졌습니다.",
                    "After-action view, radius two. Only the encoded state was available at decision time.")
                : L("지도에서 낱알을 눌러 계보를 살펴보세요.", "Select a grain on the map for its history."), 14, Muted);
        }

        private void GrainTrail()
        {
            var all = index.Trail(grain).ToArray();
            Text(880, 180, 351, 34, L($"관객 기록   낱알 #{grain}", $"Audience   Grain #{grain}"), 18, Water, true);
            var names = english ? new[] { "Drop", "Sprout", "Mature", "Pick", "Eat" } : new[] { "놓기", "발아", "성숙", "회수", "섭취" };
            if (all.Length == 0) Text(880, 240, 338, 45, L("연결된 기록이 없습니다.", "No event recorded."), 16, Muted);
            var row = 0;
            foreach (var e in all.Skip(page * 4).Take(4))
            {
                var y = 225 + row++ * 66;
                if (Press(880, y, 153, 31, $"T{e.tick}   {names[e.kind]}")) Jump(e.tick + 1);
                if (e.person >= 0 && Press(1040, y, 178, 31, L($"주민 #{e.person}", $"Resident #{e.person}"))) Pin(e.person);
                if (e.kind != 2) continue;
                var children = e.grain == grain;
                for (var i = 0; i < (children ? 3 : 1); i++)
                {
                    var target = children ? e.product + i : e.grain;
                    if (Press(880 + i * 113, y + 33, 108, 27, (children ? "" : L("원본 ", "From ")) + "#" + target, false, true, 13))
                        Track("View", () => { grain = target; page = 0; });
                }
            }
            if (Press(880, 499, 162, 34, L("이전 기록", "Previous"), false, page > 0)) Track("View", () => page--);
            if (Press(1051, 499, 165, 34, L("다음 기록", "Next"), false, (page + 1) * 4 < all.Length)) Track("View", () => page++);
            if (Press(880, 548, 336, 38, L("행동과 점수로 돌아가기", "Back to actions and scores"))) Track("Return", () => grain = -1);
        }

        private void Comparison()
        {
            for (var i = 0; i <= 1; i++)
            {
                var d = i == 0 ? data : other;
                var frame = d.frames[cursor];
                var x = i == 0 ? 60 : 688;
                Text(x, 76, 490, 30, d.condition, 19, i == 0 ? Gold : Water, true);
                var cell = DrawMap(i, new Rect(x, 112, 415, 415), frame, d.size);
                if (cell >= 0) SelectPerson(frame, cell);
                var repeated = ((double)d.repeated / d.population).ToString("P1");
                Text(x, 531, 530, 34, L($"전체 반복 재배율 {repeated}    굶주림 {d.hungryTicks}틱",
                    $"Whole run   Repeat {repeated}    Hungry person-ticks {d.hungryTicks}"), 16, Ink);
            }
            if (Press(60, 570, 240, 37, L("개인 기록으로 돌아가기", "Back to resident")))
                Track("Return", () => comparing = false);
            Text(688, 570, 485, 37, L("두 실행의 시간축은 함께 움직입니다.", "Both runs share this timeline."), 15, Muted);
        }
    }
}
