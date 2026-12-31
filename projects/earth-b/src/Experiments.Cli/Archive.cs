using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using EarthB.Analysis;
using EarthB.Core;
using EarthB.Learning;

namespace EarthB.Experiments;

internal sealed class Archive : IDisposable
{
    private readonly Study config;
    private readonly int seed;
    private readonly string id;
    private readonly StreamWriter summary;
    private readonly StreamWriter events;
    private readonly StreamWriter curve;
    private readonly StreamWriter? demos;
    private readonly Stopwatch timer = Stopwatch.StartNew();
    private long decisions;
    public string Folder { get; }

    public Archive(string output, Study config, int seed)
    {
        this.config = config;
        this.seed = seed;
        id = $"{config.Stage}-{seed}-{Guid.NewGuid():N}";
        Folder = Directory.CreateDirectory(Path.Combine(output, id)).FullName;
        Status("running");
        summary = File.CreateText(Path.Combine(Folder, "summary.csv"));
        summary.WriteLine(EpisodeSummary.Header);
        events = File.CreateText(Path.Combine(Folder, "events.jsonl"));
        curve = File.CreateText(Path.Combine(Folder, "curve.csv"));
        curve.WriteLine("worldSeed,condition,generation,episode,tick,cumulative,population");
        if (config.Transfer)
        {
            demos = File.CreateText(Path.Combine(Folder, "demonstrations.csv"));
            demos.WriteLine("episode,tick,person,state,mask,action");
        }
    }

    public void Append(Trial trial, TickResult[] log, Replay? replay, int matches, int copied, int changed, int examples)
    {
        decisions += (long)log.Length * config.Population;
        var metrics = new EpisodeSummary(log);
        summary.WriteLine(metrics.Row(seed, trial.Condition, trial.Generation, trial.Episode, matches, copied, changed, examples));
        if (trial.Condition == "demo")
        {
            foreach (var tick in log)
                foreach (var action in tick.Actions)
                    demos!.WriteLine($"{trial.Episode},{tick.Tick},{action.Person},{action.Observation.State},{action.Observation.Mask},{(int)action.Action}");
        }
        if (!trial.Evaluation) return;
        foreach (var tick in log)
            events.WriteLine(JsonSerializer.Serialize(new { trial.Condition, trial.Generation, trial.Episode, tick.Tick, tick.Events }, Study.Json));
        foreach (var point in metrics.Curve())
            curve.WriteLine($"{seed},{trial.Condition},{trial.Generation},{trial.Episode},{point.Tick},{point.Cumulative},{config.Population}");
        replay?.Save(metrics.Lineage.Repeated, metrics.HungryTicks);
    }

    public void Complete()
    {
        summary.Flush();
        curve.Flush();
        events.Flush();
        demos?.Flush();
        Status("complete");
        var bytes = Directory.EnumerateFiles(Folder, "*", SearchOption.AllDirectories).Sum(x => new FileInfo(x).Length);
        Console.WriteLine(FormattableString.Invariant($"{Folder}  decisions={decisions}  elapsed={timer.Elapsed.TotalSeconds:F3}s  bytes={bytes}"));
    }

    public void Status(string status, string? error = null)
    {
        var manifest = new
        {
            version = 1, id, status, error, worldSeed = seed, config,
            ticks = Study.Ticks, engine = World.Version, policy = Learner.Version, random = Draw.Version,
            revision = typeof(Archive).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion,
            maps = new
            {
                training = Enumerable.Range(0, config.TrainingEpisodes),
                evaluation = Enumerable.Range(10000, config.EvaluationMaps),
                demonstrations = Enumerable.Range(20000, config.Transfer ? 4 : 0),
                children = Enumerable.Range(30000, config.Transfer ? 20 : 0),
                immediate = Enumerable.Range(40000, config.Transfer ? 2 : 0),
                late = Enumerable.Range(50000, config.Transfer ? 2 : 0)
            },
            Learner.Alpha, Learner.Gamma, Learner.Lambda, decisions, elapsedMs = timer.ElapsedMilliseconds
        };
        var path = Path.Combine(Folder, "manifest.json");
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(manifest, Study.Json));
        File.Move(path + ".tmp", path, true);
    }

    public void Dispose()
    {
        summary.Dispose();
        curve.Dispose();
        events.Dispose();
        demos?.Dispose();
    }
}
