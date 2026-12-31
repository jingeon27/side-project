// Run with dotnet run --file tools/VerifyOrigins.cs. No existing planet is opened.
#:property TargetFramework=net10.0
#:property PublishAot=false
#:project ../src/Game.Presentation/Game.Presentation.csproj
using EarthB.Presentation;
using EarthB.Session;

if (args.Length != 0) throw new ArgumentException("No arguments expected.");
var scratch = Directory.CreateTempSubdirectory("earth-b-origins-");
try
{
    foreach (var seed in new[] { 7, 17, 87, -12, 1024 })
    {
        var reference = new Biosphere(seed);
        if (reference.Population != 0 || reference.Villages != 0 || reference.Farms.Any(x => x))
            throw new InvalidDataException($"Seed {seed} did not start in the wilderness.");

        var normalPath = Path.Combine(scratch.FullName, $"{seed}-normal.eb");
        var fastPath = Path.Combine(scratch.FullName, $"{seed}-fast.eb");
        var normal = new PlanetRun(normalPath, new Metrics(), seed);
        var fast = new PlanetRun(fastPath, new Metrics(), seed);
        var milestones = new Dictionary<Settlement, int>();
        int? migration = null;
        for (var restart = 1; restart <= 10; restart++)
        {
            for (var tick = 0; tick < 1440; tick++)
            {
                reference.Step();
                milestones.TryAdd(reference.Epoch, reference.Tick);
                migration ??= reference.LastMigration?.Tick;
            }

            // Simulate 360 seconds at 1x and 22.5 seconds at 16x with different frame sizes.
            fast.SetSpeed(16);
            for (var i = 0; i < 360; i++) normal.Advance(1);
            for (var i = 0; i < 20; i++) fast.Advance(1.125);
            var expected = Bytes(reference);
            normal = Reopen(normal, normalPath, expected, reference);
            fast = Reopen(fast, fastPath, expected, reference);
        }

        if (migration == null || !Enum.GetValues<Settlement>().All(milestones.ContainsKey) || reference.Villages < 2)
            throw new InvalidDataException($"Seed {seed} did not progress through settlement and migration.");
        Console.WriteLine($"Seed {seed}, {reference.Tick} ticks, 10 restarts at 1x and 16x matched. " +
            $"Camp {milestones[Settlement.Camp]}, hamlet {milestones[Settlement.Hamlet]}, " +
            $"farming {milestones[Settlement.Farming]}, village {milestones[Settlement.Village]}, " +
            $"migration {migration}. Final population {reference.Population}, settlements {reference.Villages}.");
    }
}
finally { scratch.Delete(recursive: true); }

static PlanetRun Reopen(PlanetRun run, string path, byte[] expected, Biosphere reference)
{
    var context = $"Seed {reference.Seed}, {run.Speed}x, tick {reference.Tick}";
    run.Flush();
    if (run.Storage != PlanetStorage.Ready || !Bytes(run.World).SequenceEqual(expected))
        throw new InvalidDataException($"{context} diverged before restart or could not save.");
    var metrics = new Metrics();
    var resumed = new PlanetRun(path, metrics);
    if (resumed.Storage != PlanetStorage.Ready || metrics.Results(Intent.Restore, Failure.None) != 1 ||
        !Bytes(resumed.World).SequenceEqual(expected) || resumed.World.Population != reference.Population ||
        resumed.World.Villages != reference.Villages || resumed.World.Trees != reference.Trees)
        throw new InvalidDataException($"{context} did not restore the continuous simulation.");
    return resumed;
}

static byte[] Bytes(Biosphere world)
{
    using var buffer = new MemoryStream();
    using var writer = new BinaryWriter(buffer);
    world.Write(writer);
    writer.Flush();
    return buffer.ToArray();
}
