using System.Text.Json;
using System.Text.Json.Serialization;
using EarthB.Core;
using EarthB.Learning;

namespace EarthB.Experiments;

internal sealed record Study(string Stage, int Population, int TrainingEpisodes, int EvaluationMaps,
    bool Transfer = false, bool Growth = true, int Delay = 12)
{
    public const int Ticks = 256;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectRequiredConstructorParameters = true
    };

    public static Study Read(string path) => JsonSerializer.Deserialize<Study>(File.ReadAllText(path), Json)
        ?? throw new InvalidDataException("Missing study configuration.");

    public void Validate(int seed)
    {
        if (Stage is not ("pilot" or "explore" or "discovery" or "transfer") ||
            Population is < 1 or > 100 || TrainingEpisodes is < 1 or > 200 || EvaluationMaps is < 1 or > 10 ||
            Delay is not (3 or 6 or 12)) throw new InvalidDataException("Invalid study parameters.");
        if (Stage is "discovery" or "transfer")
        {
            if (Population != 100 || TrainingEpisodes != 200 || EvaluationMaps != 10 || Delay != 12 ||
                Transfer != (Stage == "transfer") || seed is < 1001 or > 1030)
                throw new InvalidDataException("P2/P3 require fixed settings and seeds 1001..1030.");
            return;
        }
        if (seed is < 1 or > 10 || Stage == "explore" && (Population > 10 || Transfer))
            throw new InvalidDataException("Use development seeds 1..10. P1 only accepts 1..10 residents without transfer.");
    }

    public IEnumerable<Study> Expand()
    {
        if (Stage != "explore") return [this];
        return from n in Enumerable.Range(1, 10)
               from delay in new[] { 3, 6, 12 }
               select this with { Population = n, Delay = delay };
    }
}

internal sealed record Trial(string Condition, int Episode, int Generation, bool Training = false,
    double Epsilon = 0, double Imitation = 0, bool Save = false)
{
    public bool Evaluation => !Training && Condition != "demo";
    public bool Baseline => Condition is "random" or "reactive";
}

internal sealed class StudyRunner(Study config, int seed, Archive archive, bool saveReplay)
{
    private Learner[] NewPopulation() => Enumerable.Range(0, config.Population).Select(_ => new Learner()).ToArray();

    public void Run()
    {
        var parents = NewPopulation();
        for (var i = 0; i < config.TrainingEpisodes; i++)
            Play(new Trial("training", i, 0, true, Epsilon(i, config.TrainingEpisodes)), parents);
        for (var i = 0; i < config.EvaluationMaps; i++)
            foreach (var policy in new[] { "learned", "random", "reactive" })
                Play(new Trial(policy, 10000 + i, 0, Save: saveReplay && i == 0), parents);
        if (!config.Transfer) return;

        var records = parents.Select(_ => new List<(Observation, Act)>()).ToArray();
        for (var i = 0; i < 4; i++)
        {
            var demo = Play(new Trial("demo", 20000 + i, 0), parents);
            foreach (var tick in demo)
                foreach (var action in tick.Actions)
                    records[action.Person].Add((action.Observation, action.Action));
        }
        foreach (var group in new[] { "A", "B", "C" })
        {
            var children = NewPopulation();
            var aid = group == "C" ? null :
                records.Select((rows, person) => new Demonstration(rows, seed, person, group == "B")).ToArray();
            for (var i = 0; i < 5; i++)
                Play(new Trial(group + "-training", 30000 + i, 1, true, Epsilon(i, 20), .3 * (4 - i) / 4), children, aid);
            for (var i = 0; i < 2; i++)
                Play(new Trial(group, 40000 + i, 1, Save: saveReplay && i == 0), children);
            // Frozen probes have no side effects. Continue from the same five-episode policy without the aid.
            for (var i = 5; i < 20; i++)
                Play(new Trial(group + "-training", 30000 + i, 1, true, Epsilon(i, 20)), children);
            for (var i = 0; i < 2; i++)
                Play(new Trial(group + "-late", 50000 + i, 1, Save: saveReplay && i == 0), children);
        }
    }

    private static double Epsilon(int index, int count) => .30 - .25 * index / Math.Max(1, count - 1);

    private TickResult[] Play(Trial trial, Learner[] policies, Demonstration[]? aid = null)
    {
        var world = new World(seed, config.Population, trial.Episode, growth: config.Growth, delay: config.Delay);
        var log = new TickResult[Study.Ticks];
        var matches = 0;
        var copied = 0;
        Act Choose(int id, Observation view)
        {
            if (trial.Baseline)
                return Baseline.Choose(view, seed, trial.Episode, world.Tick, id, trial.Condition == "reactive");
            if (aid != null && aid[id].Matches(view)) matches++;
            var imitation = aid?[id].Sample(view, seed, trial.Episode, world.Tick, id, trial.Imitation);
            if (imitation.HasValue) copied++;
            return policies[id].Choose(view, seed, trial.Episode, world.Tick, id, trial.Epsilon, trial.Training, imitation);
        }
        var replay = trial.Save ? new Replay(archive.Folder, world, trial, policies) : null;
        for (var i = 0; i < log.Length; i++)
        {
            var result = world.Step(Choose);
            log[i] = result;
            if (trial.Training)
                foreach (var d in result.Actions) policies[d.Person].Reward(d.Reward, world.Tick == Study.Ticks);
            replay?.Capture(result);
        }
        world.CheckLedger();
        archive.Append(trial, log, replay, matches, copied, aid?.Sum(x => x.Changed) ?? 0, aid?.Sum(x => x.Count) ?? 0);
        return log;
    }
}
