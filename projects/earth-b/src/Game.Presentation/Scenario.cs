using System;
using System.Collections.Generic;
using System.Linq;
using EarthB.Core;
using EarthB.Session;

namespace EarthB.Presentation;

public static class Scenario
{
    public const int PreparedSeed = 7;
    public const int DecisionTick = 45;
    public const int ComparisonTick = 100;

    public static GameSession Create(int? seed = null)
    {
        var game = new GameSession(seed ?? PreparedSeed) { Prepared = seed == null };
        game.Original.AdvanceTo(ComparisonTick);
        game.CursorTick = DecisionTick;
        var options = Candidates(game.Original, DecisionTick);
        if (game.Prepared && (options.Count < 2 || options[0].Grain != 590 || options[1].Grain != 549))
            throw new InvalidOperationException("The prepared history no longer matches the engine.");
        if (options.Count > 0) game.FocusPerson = options[0].Person;
        return game;
    }

    // The tutorial only picks starting grains from a real run. No decisions are scripted.
    public static IReadOnlyList<Fact> Candidates(History history, int tick)
    {
        var frame = history.At(tick);
        var found = new HashSet<int>();
        var list = new List<Fact>();
        for (var t = tick; t > history.OldestTick; t--)
        {
            foreach (var fact in history.At(t).Events)
            {
                if (fact.Kind != EventKind.Drop) continue;
                var now = frame.Cells[fact.Cell];
                if (now.Stage == Stage.Grain && now.Grain == fact.Grain && !now.Wet && found.Add(fact.Grain))
                    list.Add(fact);
            }
        }
        if (tick != DecisionTick) return list;
        return list.OrderBy(x => x.Grain == 590 ? 0 : x.Grain == 549 ? 1 : 2).ToArray();
    }

    private static readonly string[] KoreanFirst = { "가", "나", "다", "라", "마", "서", "수", "하", "소", "아" };
    private static readonly string[] KoreanLast = { "온", "율", "경", "진", "원", "현", "윤", "린", "람", "빈" };
    private static readonly string[] EnglishFirst = { "Ga", "Na", "Da", "Ra", "Ma", "Seo", "Su", "Ha", "So", "A" };
    private static readonly string[] EnglishLast = { "on", "yul", "gyeong", "jin", "won", "hyeon", "yun", "rin", "ram", "bin" };

    public static string Name(int id, bool english)
    {
        if (id < 0 || id >= 100) return english ? "Unknown" : "미상";
        return english ? EnglishFirst[id / 10] + EnglishLast[id % 10] : KoreanFirst[id / 10] + KoreanLast[id % 10];
    }
}
