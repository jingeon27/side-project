using EarthB.Presentation;
using EarthB.Session;

namespace EarthB.Tests;

public sealed class PlanetRunTests : IDisposable
{
    private readonly DirectoryInfo scratch = Directory.CreateTempSubdirectory("earth-b-planet-");
    private string Slot => Path.Combine(scratch.FullName, "planet.eb");
    private readonly Metrics metrics = new();

    [Fact]
    public void UnattendedGrowthSurvivesAnHourOfSimulatedTimeAndTenRestarts()
    {
        var run = new PlanetRun(Slot, metrics);
        var reference = new Biosphere();
        var initialPeople = reference.Population;
        var initialTowns = reference.Villages;
        for (var cycle = 0; cycle < 10; cycle++)
        {
            for (var second = 0; second < 360; second++)
            {
                run.Advance(1);
                for (var tick = 0; tick < 4; tick++) reference.Step();
            }
            run.Flush();
            run = new PlanetRun(Slot, metrics);
            Assert.Equal(PlanetStorage.Ready, run.Storage);
            Assert.Equal(reference.Tick, run.World.Tick);
            Assert.Equal(State(reference), State(run.World));
        }
        Assert.Equal(14_400, run.World.Tick);
        Assert.True(run.World.Population > initialPeople);
        Assert.True(run.World.Villages > initialTowns);
        Assert.Equal(10, metrics.Results(Intent.Restore, Failure.None));
        Assert.Equal(0, metrics.Count(Intent.Power, false));

        static byte[] State(Biosphere world)
        {
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer);
            world.Write(writer);
            writer.Flush();
            return buffer.ToArray();
        }
    }

    [Fact]
    public void RestoringViewSettingsDoesNotCountAsInputOrStopGrowth()
    {
        var run = new PlanetRun(Slot, metrics, orbit: false);
        run.Advance(.5);
        Assert.False(run.Orbiting);
        Assert.Equal(2, run.World.Tick);
        Assert.Equal(0, metrics.Count(Intent.Orbit, false));
        run.ToggleOrbit();
        Assert.True(run.Orbiting);
        Assert.Equal(1, metrics.Results(Intent.Orbit, Failure.None));
    }

    [Theory]
    [InlineData(Intent.Migration, "migration")]
    [InlineData(Intent.Companion, "companion")]
    [InlineData(Intent.Move, "move")]
    [InlineData(Intent.Explore, "explore")]
    [InlineData(Intent.Approach, "approach")]
    [InlineData(Intent.Sound, "sound")]
    public void NavigationEventsDistinguishIntentFromResult(Intent action, string name)
    {
        var sent = new List<Metric>();
        var events = new Metrics("test", true, sent.Add);
        events.Click(action);
        events.Complete(action, Failure.Invalid);
        Assert.Equal(new[] { $"earth_{name}_clicked", $"earth_{name}_completed" }, sent.Select(e => e.EventName));
        Assert.Null(sent[0].Success);
        Assert.False(sent[1].Success);
        Assert.Equal(Failure.Invalid, sent[1].Error);
        Assert.All(sent, item => Assert.Equal("game", item.Mode));
    }

    [Fact]
    public void ToolsAndTargetingSuspendOrbitButOnlyPauseStopsTime()
    {
        var run = new PlanetRun(Slot, metrics);
        Assert.True(run.Orbiting);
        Assert.False(run.Tools);
        Assert.Equal(1, run.Speed);
        run.Advance(.25);
        Assert.Equal(1, run.World.Tick);
        run.ToggleTools();
        run.SetSpeed(4);
        run.Advance(.25);
        Assert.False(run.Orbiting);
        Assert.Equal(5, run.World.Tick);
        run.Select(Blessing.Forest);
        Assert.False(run.Tools);
        Assert.False(run.Orbiting);
        run.SetSpeed(16);
        run.Advance(.125);
        Assert.Equal(13, run.World.Tick);
        run.TogglePause();
        run.Advance(5);
        Assert.Equal(13, run.World.Tick);
        run.Cancel();
        Assert.Null(run.Power);
        Assert.False(run.Orbiting);
        run.TogglePause();
        Assert.True(run.Orbiting);
        run.ToggleOrbit();
        run.ToggleTools();
        run.ToggleTools();
        Assert.False(run.Orbiting);
    }

    [Theory]
    [InlineData(Blessing.Rain, Intent.Rain)]
    [InlineData(Blessing.Forest, Intent.Forest)]
    [InlineData(Blessing.Village, Intent.Village)]
    public void PowerAppliesOnceAndPersistsWithoutResuming(Blessing power, Intent intent)
    {
        var run = new PlanetRun(Slot, metrics);
        run.Advance(.25);
        run.TogglePause();
        run.Select(power);
        Assert.False(run.Apply(-1));
        Assert.Equal(power, run.Power);
        var target = Enumerable.Range(0, Biosphere.Width * Biosphere.Height).First(cell => run.World.CanApply(power, cell));
        Assert.True(run.Apply(target));
        Assert.False(run.Apply(target));
        Assert.Null(run.Power);
        Assert.True(run.Paused);
        Assert.Equal(1, new PlanetSlot(Slot).Open().Tick);
        Assert.Equal(2, metrics.Count(intent, false));
        Assert.Equal(1, metrics.Results(intent, Failure.Invalid));
        Assert.Equal(1, metrics.Results(intent, Failure.None));
        Assert.Equal(1, metrics.Results(Intent.Autosave, Failure.None));
    }

    [Fact]
    public void CrossingAutosaveTickThenLosingOwnershipDoesNotOverwriteNewerSave()
    {
        var run = new PlanetRun(Slot, metrics);
        run.SetSpeed(16);
        run.Advance(.25);
        run.Advance(1.8);
        Assert.Equal(131, run.World.Tick);
        Assert.Equal(128, new PlanetSlot(Slot).Open().Tick);
        var other = new PlanetRun(Slot, new Metrics());
        run.Flush();
        other.Advance(.25);
        other.Flush();
        Assert.Equal(PlanetStorage.Conflict, other.Storage);
        other.Advance(1);
        other.Flush();
        Assert.Equal(131, new PlanetSlot(Slot).Open().Tick);
    }

    [Fact]
    public void ACorruptSlotIsNeverReplacedByAFallbackWorld()
    {
        File.WriteAllText(Slot, "truncated");
        var run = new PlanetRun(Slot, metrics);
        Assert.Equal(PlanetStorage.Unavailable, run.Storage);
        run.Advance(1);
        run.Flush();
        Assert.Equal("truncated", File.ReadAllText(Slot));
        Assert.Equal(1, metrics.Results(Intent.Restore, Failure.Corrupt));
    }

    [Fact]
    public void NewerFileFormatRemainsIntactWhenOpeningATemporaryWorld()
    {
        var slot = new PlanetSlot(Slot);
        Assert.True(slot.Save(slot.Open()));
        var bytes = File.ReadAllBytes(Slot);
        System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(4, 4), int.MaxValue);
        System.Security.Cryptography.SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32)).CopyTo(bytes, bytes.Length - 32);
        File.WriteAllBytes(Slot, bytes);
        var run = new PlanetRun(Slot, metrics);
        Assert.Equal(PlanetStorage.Unavailable, run.Storage);
        run.Advance(.5);
        run.Flush();
        Assert.Equal(bytes, File.ReadAllBytes(Slot));
        Assert.Equal(1, metrics.Results(Intent.Restore, Failure.Unsupported));
    }

    [Fact]
    public void FailedWritesStayDirtyAndCanBeRetried()
    {
        var folder = Path.Combine(scratch.FullName, "user");
        var file = Path.Combine(folder, "planet.eb");
        var run = new PlanetRun(file, metrics);
        run.Advance(.5);
        File.WriteAllText(folder, "directory temporarily blocked");
        run.Flush();
        Assert.Equal(PlanetStorage.Retry, run.Storage);
        File.Delete(folder);
        run.Flush();
        Assert.Equal(PlanetStorage.Ready, run.Storage);
        Assert.Equal(2, new PlanetSlot(file).Open().Tick);
        Assert.Equal(1, metrics.Results(Intent.Autosave, Failure.Storage));
        Assert.Equal(1, metrics.Results(Intent.Autosave, Failure.None));
    }

    public void Dispose() => scratch.Delete(true);
}
