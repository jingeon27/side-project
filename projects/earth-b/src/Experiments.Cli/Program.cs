using System.Globalization;
using System.Text.Json;

namespace EarthB.Experiments;

public static class Earth
{
    public static int Main(string[] args) => Run(args);

    public static int Run(string[] args)
    {
        try
        {
            if (args.Length == 0 || args[0] is "-h" or "--help")
            {
                Console.WriteLine("""
                    earth run --config configs/pilot.json --seed 1 [--out results] [--save-replay]
                    earth batch --config configs/transfer.json --seeds 1001..1030 [--out results] [--save-replay]
                    earth compare --runs results --by worldSeed
                    """);
                return args.Length == 0 ? 2 : 0;
            }
            var allowed = args[0] switch
            {
                "compare" => new[] { "--runs", "--by" },
                "run" => ["--config", "--seed", "--out", "--save-replay"],
                "batch" => ["--config", "--seeds", "--out", "--save-replay"],
                _ => throw new ArgumentException("Unknown command. Run earth --help.")
            };
            var options = new Dictionary<string, string>();
            for (var i = 1; i < args.Length; i++)
            {
                var key = args[i];
                if (!allowed.Contains(key) || options.ContainsKey(key)) throw new ArgumentException($"Unexpected option {key}");
                if (key == "--save-replay") options.Add(key, "yes");
                else if (++i == args.Length || args[i].StartsWith("--", StringComparison.Ordinal))
                    throw new ArgumentException($"Missing value for {key}");
                else options.Add(key, args[i]);
            }
            string Required(string key) => options.TryGetValue(key, out var value) ? value : throw new ArgumentException($"Missing {key}");
            if (args[0] == "compare")
            {
                if (Required("--by") != "worldSeed") throw new ArgumentException("Only worldSeed pairing is supported.");
                Comparison.Print(Required("--runs"));
                return 0;
            }
            var config = Study.Read(Required("--config"));
            var seeds = args[0] == "run" ? [ParseSeed(Required("--seed"))] : Range(Required("--seeds"));
            foreach (var seed in seeds) config.Validate(seed);
            var failed = false;
            foreach (var seed in seeds)
                foreach (var study in config.Expand())
                {
                    using var archive = new Archive(options.GetValueOrDefault("--out", "results"), study, seed);
                    try
                    {
                        new StudyRunner(study, seed, archive, options.ContainsKey("--save-replay")).Run();
                        archive.Complete();
                    }
                    catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException)
                    {
                        archive.Status("failed", error.GetType().Name);
                        Console.Error.WriteLine($"seed={seed}, archive={archive.Folder}, {error.Message}");
                        failed = true;
                    }
                }
            return failed ? 1 : 0;
        }
        catch (Exception error) when (error is ArgumentException or InvalidDataException or IOException or
            UnauthorizedAccessException or InvalidOperationException or JsonException or FormatException or OverflowException)
        {
            Console.Error.WriteLine(error.Message);
            return 2;
        }
    }

    private static int ParseSeed(string text) => int.Parse(text, NumberStyles.None, CultureInfo.InvariantCulture);

    private static int[] Range(string text)
    {
        var bounds = text.Split("..");
        if (bounds.Length != 2) throw new FormatException("Expected a range, e.g. 1..10.");
        var start = ParseSeed(bounds[0]);
        var end = ParseSeed(bounds[1]);
        if (start > end || end - start > 29) throw new ArgumentException("Expected 1 to 30 seeds.");
        return Enumerable.Range(start, end - start + 1).ToArray();
    }
}
