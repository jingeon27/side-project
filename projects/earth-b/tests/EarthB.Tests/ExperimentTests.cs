using System.Text.Json;
using EarthB.Experiments;

namespace EarthB.Tests;

public sealed class ExperimentTests
{
    [Fact]
    public void PilotArchivesRealReplayAndUnassistedChildrenWithoutIncludingDemonstrationsInEvaluation()
    {
        var folder = Directory.CreateTempSubdirectory("earth-b-pilot-").FullName;
        try
        {
            var config = Path.Combine(folder, "pilot.json");
            File.WriteAllText(config, """
                {"stage":"pilot","population":2,"trainingEpisodes":2,"evaluationMaps":1,"transfer":true}
                """);
            Assert.Equal(0, Earth.Run(["run", "--config", config, "--seed", "1", "--out", folder, "--save-replay"]));
            var run = Directory.GetDirectories(folder).Single();
            using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(run, "manifest.json")));
            Assert.Equal("complete", manifest.RootElement.GetProperty("status").GetString());
            var summary = File.ReadAllLines(Path.Combine(run, "summary.csv")).Skip(1).Select(x => x.Split(',')).ToArray();
            Assert.Equal(2 + 3 + 4 + 3 * (20 + 4), summary.Length);
            Assert.Equal(new[] { "learned", "random", "reactive" }, summary.Where(x => x[3] == "10000").Select(x => x[1]));
            Assert.Equal(3, summary.Count(x => x[3] == "40000"));
            Assert.Equal(3, summary.Count(x => x[3] == "50000"));
            Assert.Equal(3, summary.Count(x => x[3] == "30000"));
            Assert.All(summary.Where(x => int.Parse(x[3]) >= 30005), x => Assert.Equal("0", x[20]));
            using var replay = JsonDocument.Parse(File.ReadAllText(Path.Combine(run, "replay-learned-10000.json")));
            var frames = replay.RootElement.GetProperty("frames");
            Assert.Equal(257, frames.GetArrayLength());
            Assert.Equal(256, frames[256].GetProperty("tick").GetInt32());
            Assert.Equal(8, frames[1].GetProperty("people")[0].GetProperty("scores").GetArrayLength());
            Assert.Equal(9, Directory.GetFiles(Path.Combine(run, "snapshot"), "learned-10000-*.bin").Length);
            Assert.Equal(0, Earth.Run(["compare", "--runs", folder, "--by", "worldSeed"]));
            Assert.Equal(0, Earth.Run(["run", "--config", config, "--seed", "1", "--out", folder]));
            Assert.Equal(2, Directory.GetDirectories(folder).Length);
            var repeat = Directory.GetDirectories(folder).Single(x => x != run);
            Assert.Equal(File.ReadAllBytes(Path.Combine(run, "summary.csv")), File.ReadAllBytes(Path.Combine(repeat, "summary.csv")));
            Assert.Equal(File.ReadAllBytes(Path.Combine(run, "events.jsonl")), File.ReadAllBytes(Path.Combine(repeat, "events.jsonl")));
            Assert.NotEqual(0, Earth.Run(["compare", "--runs", folder, "--by", "worldSeed"]));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact]
    public void RejectsReservedEvaluationSeedsAndMisspelledOptionsBeforeWriting()
    {
        var folder = Directory.CreateTempSubdirectory("earth-b-seeds-").FullName;
        try
        {
            var config = Path.Combine(folder, "pilot.json");
            File.WriteAllText(config, """{"stage":"pilot","population":2,"trainingEpisodes":2,"evaluationMaps":1}""");
            Assert.NotEqual(0, Earth.Run(["run", "--config", config, "--seed", "1001", "--out", folder]));
            Assert.NotEqual(0, Earth.Run(["run", "--config", config, "--seed", "1", "--out", folder, "--seed", "2"]));
            Assert.NotEqual(0, Earth.Run(["batch", "--config", config, "--seeds", "1..11", "--out", folder]));
            Assert.Empty(Directory.GetDirectories(folder));
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
