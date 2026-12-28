using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using EarthB.Desktop;
using EarthB.Experiments;

namespace EarthB.Tests;

public class ResearchTests
{
    [AvaloniaFact]
    public void ReadOnlyComparisonCanStepAndSwitchBetweenMatchedControls()
    {
        var directory = Directory.CreateTempSubdirectory("earth-b-replay-");
        try
        {
            var path = Path.Combine(directory.FullName, "pilot.json");
            File.WriteAllText(path, """{"stage":"pilot","population":100,"trainingEpisodes":2,"evaluationMaps":1}""");
            Assert.Equal(0, Earth.Run(["run", "--config", path, "--seed", "1", "--save-replay", "--out", directory.FullName]));
            var output = directory.GetDirectories().Single();
            var records = ResearchWindow.Read(name => File.OpenRead(Path.Combine(output.FullName, name)));
            var replay = new ResearchWindow(records, false);
            replay.Show();
            replay.Seek(45);
            Assert.Equal(45, replay.Tick);
            replay.CycleControl();
            Assert.Equal("reactive", replay.ControlName);
            using var frame = replay.CaptureRenderedFrame();
            Assert.NotNull(frame);
            if (Environment.GetEnvironmentVariable("EARTH_SCREENSHOTS") is { } dir)
                frame.Save(Path.Combine(dir, "research.png"));
            replay.Seek(257);
            Assert.Equal(256, replay.Tick);
            replay.Close();
            var corrupt = Path.Combine(output.FullName, "replay-random-10000.json");
            File.WriteAllText(corrupt, "{}");
            Assert.Throws<InvalidDataException>(() => ResearchWindow.Read(name => File.OpenRead(Path.Combine(output.FullName, name))));
        }
        finally { directory.Delete(true); }
    }
}
