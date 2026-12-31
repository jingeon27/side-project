// Run from projects/earth-b with .NET 10. Only completed, paired P2/P3 runs belong here.
#:property TargetFramework=net10.0
#:property PublishAot=false
#:project ../../src/Analysis/Analysis.csproj
using System.Globalization;
using System.Text.Json;
using EarthB.Analysis;
using EarthB.Core;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
if (args.Length != 2) throw new ArgumentException("Expected <archive folder> <CSV destination>.");
var expected = new Dictionary<string, int[]>();
foreach (var name in new[] { "learned", "random", "reactive" }) expected[name] = Enumerable.Range(10000, 10).ToArray();
foreach (var name in new[] { "A", "B", "C" }) expected[name] = [40000, 40001];
foreach (var name in new[] { "A-late", "B-late", "C-late" }) expected[name] = [50000, 50001];
var seeds = Enumerable.Range(1001, 30).ToArray();
var totals = new Dictionary<(int Seed, string Condition), Dictionary<string, long>>();
var revisions = new HashSet<string>();
var columns = EpisodeSummary.Header.Split(',');
var metrics = columns[4..^1];

foreach (var file in Directory.EnumerateFiles(args[0], "manifest.json", SearchOption.AllDirectories))
{
    using var json = JsonDocument.Parse(File.ReadAllText(file));
    var run = json.RootElement;
    var seed = run.GetProperty("worldSeed").GetInt32();
    var config = run.GetProperty("config");
    if (!seeds.Contains(seed) || run.GetProperty("status").GetString() != "complete" ||
        run.GetProperty("engine").GetString() != World.Version || run.GetProperty("random").GetString() != Draw.Version ||
        run.GetProperty("policy").GetString() != "sarsa-lambda-1" || run.GetProperty("ticks").GetInt32() != 256 ||
        config.GetProperty("stage").GetString() != "transfer" || !config.GetProperty("growth").GetBoolean() ||
        !config.GetProperty("transfer").GetBoolean() || config.GetProperty("delay").GetInt32() != 12 ||
        config.GetProperty("population").GetInt32() != 100 || config.GetProperty("trainingEpisodes").GetInt32() != 200 ||
        config.GetProperty("evaluationMaps").GetInt32() != 10)
        throw new InvalidDataException($"Unexpected or incomplete run at seed {seed}.");
    revisions.Add(run.GetProperty("revision").GetString() ?? throw new InvalidDataException("Missing revision."));
    var lines = File.ReadAllLines(Path.Combine(Path.GetDirectoryName(file)!, "summary.csv"));
    if (lines.Length != 307 || lines[0] != EpisodeSummary.Header) throw new InvalidDataException("Incomplete summary.");
    var rows = lines.Skip(1).Select(line => line.Split(',')).ToArray();
    if (rows.Any(x => x.Length != columns.Length || x[^1] != "ok" || x[0] != seed.ToString() || x[4] != "100" || x[5] != "256"))
        throw new InvalidDataException($"Invalid episode in seed {seed}.");
    foreach (var (name, maps) in expected)
    {
        var samples = rows.Where(x => x[1] == name).ToArray();
        if (!samples.Select(x => int.Parse(x[3])).Order().SequenceEqual(maps))
            throw new InvalidDataException($"Unpaired maps for {name} at seed {seed}.");
        var sums = metrics.ToDictionary(key => key, key => samples.Sum(x => long.Parse(x[Array.IndexOf(columns, key)])));
        totals.Add((seed, name), sums);
    }
}

if (revisions.Count != 1 || totals.Count != expected.Count * seeds.Length)
    throw new InvalidDataException("Exactly one revision and all 30 unique seeds are required.");

long Sum(int seed, string condition, string key) => seed == 0
    ? seeds.Sum(s => totals[(s, condition)][key])
    : totals[(seed, condition)][key];

var bySeed = new List<string> { "worldSeed,parentResidentMaps,childResidentMapsPerProbe," +
    string.Join(",", expected.Keys.SelectMany(name => new[] { name + "_repeated", name + "_hungryTicks" })) };
foreach (var seed in seeds.Append(0))
{
    var values = expected.Keys.SelectMany(name => new[] { Sum(seed, name, "repeated"), Sum(seed, name, "hungryTicks") });
    bySeed.Add($"{(seed == 0 ? "total" : seed.ToString())},{Sum(seed, "learned", "population")},{Sum(seed, "A", "population")}," +
        string.Join(",", values));
}

string[] fields = ["repeated", "hungryTicks", "drops", "sprouts", "maturations", "ownPickups", "otherPickups",
    "productMeals", "reinvestments", "wetDrops", "wetChances", "dryDrops", "dryChances", "conflicts"];
var funnel = new List<string> { "condition,residentMaps,residentTicks," + string.Join(",", fields) };
foreach (var name in expected.Keys)
{
    var residents = Sum(0, name, "population");
    funnel.Add($"{name},{residents},{residents * 256}," + string.Join(",", fields.Select(key => Sum(0, name, key))));
}

var pairs = new List<string> { "probe,treatment,control,worldSeeds,repeatDeltaPp,repeatLowPp,repeatHighPp," +
    "hungerDeltaPp,hungerLowPp,hungerHighPp,repeatGate" };
foreach (var (probe, a, b) in new[] { ("P2", "learned", "random"), ("P2", "learned", "reactive"),
    ("P3", "A", "B"), ("P3", "A", "C"), ("P3-late", "A-late", "B-late"), ("P3-late", "A-late", "C-late") })
{
    (double Mean, double Low, double High) Estimate(string metric, int duration)
    {
        var differences = seeds.Select(seed => (Sum(seed, a, metric) - Sum(seed, b, metric)) /
            (double)(Sum(seed, a, "population") * duration)).ToArray();
        return PairedBootstrap.Estimate(differences);
    }
    var repeat = Estimate("repeated", 1);
    var hunger = Estimate("hungryTicks", 256);
    var gate = probe == "P3-late" ? "follow-up" : repeat.Mean >= .05 && repeat.Low > 0 ? "pass" : "hold";
    pairs.Add($"{probe},{a},{b},30,{repeat.Mean * 100:F6},{repeat.Low * 100:F6},{repeat.High * 100:F6}," +
        $"{hunger.Mean * 100:F6},{hunger.Low * 100:F6},{hunger.High * 100:F6},{gate}");
}

Directory.CreateDirectory(args[1]);
File.WriteAllLines(Path.Combine(args[1], "seeds.csv"), bySeed);
File.WriteAllLines(Path.Combine(args[1], "funnel.csv"), funnel);
File.WriteAllLines(Path.Combine(args[1], "comparisons.csv"), pairs);
Console.WriteLine($"Wrote {seeds.Length} seeds from {revisions.Single()}.");
