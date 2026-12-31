using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using EarthB.Core;
using EarthB.Session;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length > 1 || args.Length == 1 && args[0] != "--long")
{
    Console.Error.WriteLine("Usage: dotnet run -c Release --project tools/Benchmark -- [--long]");
    return 2;
}

const int Seed = 7;
const int Population = 100;
const int Warmup = 100;
const int Samples = 1_000;
const int Runs = 5;
const int Branches = 10;
const double MiB = 1024d * 1024;
var peakRss = 0L;
var grains = new HashSet<int>();
Console.WriteLine($"{RuntimeInformation.FrameworkDescription} {RuntimeInformation.OSDescription} " +
    $"{RuntimeInformation.ProcessArchitecture} seed={Seed} population={Population} simulation_threads=1 " +
    $"world={World.Version} build={typeof(GameSession).Assembly.GetName().Version}");

foreach (var clustered in new[] { false, true })
{
    var layout = clustered ? "clustered" : "standard";
    var durations = new double[Samples * Runs];
    string? expected = null;
    for (var run = 0; run < Runs; run++)
    {
        var game = new GameSession(Seed, Population, clustered);
        var history = game.Original;
        history.AdvanceTo(Warmup);
        for (var i = 0; i < Samples; i++)
        {
            var start = Stopwatch.GetTimestamp();
            var frame = history.Step();
            durations[run * Samples + i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            CheckFrame(frame);
        }
        var fingerprint = history.Fingerprint();
        expected ??= fingerprint;
        if (expected != fingerprint) throw new InvalidDataException("A repeated run diverged.");
    }
    Array.Sort(durations);
    Console.WriteLine($"{layout} warmup={Warmup} samples={Samples}x{Runs} decisions_per_person={Samples * Runs} " +
        $"p50_ms={durations[(durations.Length - 1) / 2]:F4} p95_ms={durations[durations.Length * 95 / 100 - 1]:F4} " +
        $"max_ms={durations[^1]:F4} max_sampled_rss_mib={SampleMemory():F1} fingerprint={expected}");
}

if (args.Length == 0) return 0;
// A simulation-time soak. This does not measure rendering or a real-time play session.
var temp = Directory.CreateTempSubdirectory("earth-b-benchmark-");
try
{
    const int TicksPerCycle = 60 * 60 * 4 / Branches;
    var path = Path.Combine(temp.FullName, "slot.eb");
    var game = new GameSession(Seed, Population, clustered: true);
    for (var i = 1; i <= Branches; i++)
    {
        var original = game.Original;
        for (var t = 0; t < TicksPerCycle; t++) CheckFrame(original.Step());
        var from = original.Tick - 55;
        var target = original.At(from).Cells;
        var rain = Enumerable.Range(0, target.Count).First(index => !target[index].Wet);
        var before = original.Fingerprint();
        var start = Stopwatch.GetTimestamp();
        var alternative = game.Fork(0, from, rain, $"rain-{i}");
        var forkMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        while (alternative.Tick < original.Tick) CheckFrame(alternative.Step());
        if (before != original.Fingerprint()) throw new InvalidDataException("The original changed.");
        game.SelectedId = alternative.Id;
        game.CursorTick = alternative.Tick;
        var expected = game.Branches.Select(history => history.Fingerprint()).ToArray();
        start = Stopwatch.GetTimestamp();
        game.Save(path);
        var saveMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        SampleMemory();
        start = Stopwatch.GetTimestamp();
        game = GameSession.Load(path);
        var loadMs = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        if (game.Recovered || !expected.SequenceEqual(game.Branches.Select(history => history.Fingerprint()))
            || game.Fork(0, from, rain, $"rain-{i}").Id != i || game.Branches.Count != i + 1)
            throw new InvalidDataException("Slot did not round-trip.");
        Console.WriteLine($"clustered tick={game.Original.Tick} alternatives={i} fork_ms={forkMs:F2} " +
            $"save_ms={saveMs:F2} load_ms={loadMs:F2} slot_bytes={new FileInfo(path).Length} " +
            $"max_sampled_rss_mib={SampleMemory():F1} managed_live_mib={GC.GetTotalMemory(true) / MiB:F1}");
    }
}
finally
{
    temp.Delete(recursive: true);
}
return 0;

double SampleMemory()
{
    peakRss = Math.Max(peakRss, Environment.WorkingSet);
    return peakRss / MiB;
}

void CheckFrame(Frame frame)
{
    if (frame.Tick % History.Interval == 0) SampleMemory();
    grains.Clear();
    if (frame.Actions.Count != Population || frame.People.Count != Population)
        throw new InvalidDataException("Missing decision or resident.");
    for (var i = 0; i < Population; i++)
    {
        if (frame.Actions[i].Person != i) throw new InvalidDataException("Missing or duplicate decision.");
        var bag = frame.People[i].Bag;
        for (var j = 0; j < bag.Count; j++)
            if (!grains.Add(bag[j])) throw new InvalidDataException("Duplicate grain in inventory.");
    }
    for (var i = 0; i < frame.Cells.Count; i++)
    {
        var cell = frame.Cells[i];
        for (var j = 0; j < cell.Count; j++)
            if (!grains.Add(cell.Grain + j)) throw new InvalidDataException("Duplicate grain on map.");
    }
    if (frame.Food != grains.Count) throw new InvalidDataException("Food ledger mismatch.");
}
