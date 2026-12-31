using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using EarthB.Desktop;
using EarthB.Presentation;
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
            var metrics = new Metrics(replay: true);
            var replay = new ResearchWindow(ResearchWindow.Included ? ResearchWindow.Bundled() : records, false, metrics);
            replay.Show();
            replay.Seek(45);
            Assert.Equal(45, replay.Tick);
            Button Find(string text) => replay.GetVisualDescendants().OfType<Button>()
                .Single(b => b.Content as string == text);
            void Click(string label)
            {
                using var current = replay.CaptureRenderedFrame();
                var point = Find(label).TranslatePoint(new Point(10, 10), replay)!.Value;
                replay.MouseMove(point);
                replay.MouseDown(point, MouseButton.Left);
                replay.MouseUp(point, MouseButton.Left);
            }
            Click("반응형");
            Assert.Equal("reactive", replay.ControlName);
            Click("무작위");
            Assert.Equal("random", replay.ControlName);
            Click("반응형");
            Assert.True(Find("✓  반응형").IsVisible);
            Assert.Equal(45, replay.Tick);
            Assert.Equal(3, metrics.Count(Intent.Switch, false));
            Assert.Equal(3, metrics.Results(Intent.Switch, Failure.None));
            Click("1×");
            Assert.True(Find("4×").IsVisible);
            Assert.Equal(1, metrics.Results(Intent.Speed, Failure.None));
            using var frame = replay.CaptureRenderedFrame();
            Assert.NotNull(frame);
            if (Environment.GetEnvironmentVariable("EARTH_SCREENSHOTS") is { } dir)
                frame.Save(Path.Combine(dir, "research.png"));
            var slider = replay.GetVisualDescendants().OfType<Slider>().Single();
            var thumb = slider.GetVisualDescendants().OfType<Avalonia.Controls.Primitives.Thumb>().Single();
            var start = thumb.TranslatePoint(new Point(thumb.Bounds.Width / 2, thumb.Bounds.Height / 2), replay)!.Value;
            replay.MouseMove(start);
            replay.MouseDown(start, MouseButton.Left);
            replay.MouseMove(start + new Vector(70, 0), RawInputModifiers.LeftMouseButton);
            replay.MouseMove(start + new Vector(180, 0), RawInputModifiers.LeftMouseButton);
            replay.MouseUp(start + new Vector(180, 0), MouseButton.Left);
            Assert.InRange(replay.Tick, 110, 150);
            Assert.Equal(1, metrics.Count(Intent.Seek, false));
            Assert.Equal(1, metrics.Results(Intent.Seek, Failure.None));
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
