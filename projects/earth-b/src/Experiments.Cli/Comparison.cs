using System.Text.Json;
using EarthB.Analysis;
using EarthB.Core;
using EarthB.Learning;

namespace EarthB.Experiments;

internal static class Comparison
{
    private sealed record Row(string Condition, int Episode, double Repeated, double Hunger);
    private sealed record WorldData(Study Config, string Revision, int Seed, Row[] Rows);

    public static void Print(string path)
    {
        var runs = new List<WorldData>();
        var failed = 0;
        foreach (var manifest in Directory.EnumerateFiles(path, "manifest.json", SearchOption.AllDirectories))
        {
            using var file = JsonDocument.Parse(File.ReadAllText(manifest));
            var root = file.RootElement;
            if (root.GetProperty("version").GetInt32() != 1 || root.GetProperty("engine").GetString() != World.Version ||
                root.GetProperty("policy").GetString() != Learner.Version || root.GetProperty("random").GetString() != Draw.Version)
                throw new InvalidDataException("Unsupported archive version.");
            if (root.GetProperty("status").GetString() != "complete")
            {
                Console.Error.WriteLine($"Skipped {manifest} ({root.GetProperty("status")}, {root.GetProperty("error")})");
                failed++;
                continue;
            }
            var config = root.GetProperty("config").Deserialize<Study>(Study.Json)!;
            var seed = root.GetProperty("worldSeed").GetInt32();
            config.Validate(seed);
            var summary = File.ReadAllLines(Path.Combine(Path.GetDirectoryName(manifest)!, "summary.csv"));
            var expected = config.TrainingEpisodes + config.EvaluationMaps * 3 + (config.Transfer ? 76 : 0);
            if (summary.Length != expected + 1 || summary[0] != EpisodeSummary.Header)
                throw new InvalidDataException("Incomplete summary.");
            var rows = summary.Skip(1).Select(line =>
            {
                var fields = line.Split(',');
                if (fields.Length != 26 || fields[^1] != "ok" || int.Parse(fields[0]) != seed ||
                    int.Parse(fields[4]) != config.Population || int.Parse(fields[5]) != Study.Ticks)
                    throw new InvalidDataException("Inconsistent summary.");
                var rate = int.Parse(fields[6]) / (double)config.Population;
                var hunger = int.Parse(fields[7]) / (double)(config.Population * Study.Ticks);
                if (rate is < 0 or > 1 || hunger is < 0 or > 1) throw new InvalidDataException("Invalid counts.");
                return new Row(fields[1], int.Parse(fields[3]), rate, hunger);
            }).ToArray();
            runs.Add(new WorldData(config, root.GetProperty("revision").GetString() ?? "unknown", seed, rows));
        }
        if (runs.Count == 0) throw new InvalidDataException("No complete experiment archives.");
        Console.WriteLine($"complete={runs.Count} skipped={failed} resamples={PairedBootstrap.Samples}");
        foreach (var group in runs.GroupBy(x => (x.Config, x.Revision)))
        {
            var config = group.Key.Config;
            var worlds = group.OrderBy(x => x.Seed).ToArray();
            if (worlds.Select(x => x.Seed).Distinct().Count() != worlds.Length)
                throw new InvalidDataException("Duplicate seed in a study. Compare one run per world seed.");
            Console.WriteLine($"{JsonSerializer.Serialize(config, Study.Json)} revision={group.Key.Revision} seeds={worlds.Length}");
            Compare(worlds, "learned", "random", 10000, config.EvaluationMaps);
            Compare(worlds, "learned", "reactive", 10000, config.EvaluationMaps);
            if (!config.Transfer) continue;
            foreach (var control in new[] { "B", "C" })
            {
                Compare(worlds, "A", control, 40000, 2);
                Compare(worlds, "A-late", control + "-late", 50000, 2);
            }
        }
    }

    private static void Compare(WorldData[] worlds, string treatment, string control, int start, int count)
    {
        var mapIds = Enumerable.Range(start, count).ToArray();
        var differences = worlds.Select(world =>
        {
            Row[] ReadMaps(string condition)
            {
                var maps = world.Rows.Where(x => x.Condition == condition).OrderBy(x => x.Episode).ToArray();
                if (!maps.Select(x => x.Episode).SequenceEqual(mapIds)) throw new InvalidDataException("Unpaired maps.");
                return maps;
            }
            var a = ReadMaps(treatment);
            var b = ReadMaps(control);
            return (Repeat: a.Average(x => x.Repeated) - b.Average(x => x.Repeated),
                Hunger: a.Average(x => x.Hunger) - b.Average(x => x.Hunger));
        }).ToArray();
        void Report(string name, double[] values)
        {
            var estimate = PairedBootstrap.Estimate(values);
            Console.WriteLine(FormattableString.Invariant(
                $"{treatment}-{control} {name} mean={estimate.Mean:F6} CI95=[{estimate.Low:F6},{estimate.High:F6}]"));
        }
        if (worlds[0].Config.Growth) Report("repeat", differences.Select(x => x.Repeat).ToArray());
        Report("hunger", differences.Select(x => x.Hunger).ToArray());
    }
}
