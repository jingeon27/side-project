using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using EarthB.Desktop;

[assembly: AvaloniaTestApplication(typeof(EarthB.Tests.HeadlessApp))]
namespace EarthB.Tests;

public static class HeadlessApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}

public class PlayTests
{
    [Fact]
    public void ExtendingTheRecordedFutureAlsoSavesAtTheCrossedBoundary()
    {
        var folder = Directory.CreateTempSubdirectory("EarthB-extend-");
        try
        {
            var play = new Play(folder.FullName);
            while (play.Tick < 230) play.Next();
            play.Seek(230);
            play.Save();
            play.Extend();
            Assert.Equal(285, play.Tick);
            Assert.Equal(230, play.ChoiceTick);
            var saved = EarthB.Session.GameSession.Load(play.SavePath);
            Assert.Equal(256, saved.CursorTick);
            Assert.Equal(256, saved.Original.Tick);
            Assert.Equal(230, EarthB.Session.GameSession.Load(play.SavePath + ".bak").Original.Tick);
            saved.Original.AdvanceTo(285);
            Assert.Equal(play.Selected.Fingerprint(), saved.Original.Fingerprint());
        }
        finally
        {
            folder.Delete(true);
        }
    }

    [Fact]
    public void RainNeverExtendsOrRewindsTheOriginalAtALateTick()
    {
        var play = new Play(Path.GetTempPath());
        var before = play.Selected.Fingerprint();
        play.Seek(91);
        Assert.NotEmpty(play.Choices);
        play.Prepare();
        play.Rain();
        Assert.Equal(before, play.Session.Original.Fingerprint());
        Assert.Equal(100, play.Tick);
    }

    [AvaloniaFact]
    public void CanPickRewindCancelCompareSaveAndReturn()
    {
        var folder = Directory.CreateTempSubdirectory("EarthB-tests-");
        var window = new GameWindow(folder.FullName) { Width = 1440, Height = 840 };
        try
        {
            window.Show();
            var game = window.Game;
            void Snap(string name)
            {
                window.UpdateLayout();
                // A window resize invalidates the previous render target before the viewbox is recomposed.
                using var previous = window.CaptureRenderedFrame();
                Avalonia.Threading.Dispatcher.UIThread.RunJobs();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick(2);
                using var frame = window.CaptureRenderedFrame();
                Assert.NotNull(frame);
                Assert.Equal((int)window.ClientSize.Width, frame.PixelSize.Width);
                Assert.Equal((int)window.ClientSize.Height, frame.PixelSize.Height);
                foreach (var id in new[] { "language", game.IsOriginal ? "rewind" : "original" })
                {
                    var button = window.Button(id);
                    if (!button.IsVisible) continue;
                    var corner = button.TranslatePoint(new Point(button.Bounds.Width, button.Bounds.Height), window)!.Value;
                    Assert.InRange(corner.X, 1, window.ClientSize.Width);
                    Assert.InRange(corner.Y, 1, window.ClientSize.Height);
                }
                if (Environment.GetEnvironmentVariable("EARTH_SCREENSHOTS") is { } dir)
                    frame.Save(Path.Combine(dir, name + ".png"));
            }
            void Click(string id)
            {
                using var frame = window.CaptureRenderedFrame();
                var target = window.Button(id).TranslatePoint(new Point(10, 10), window)!.Value;
                window.MouseMove(target);
                window.MouseDown(target, MouseButton.Left);
                window.MouseUp(target, MouseButton.Left);
            }
            Snap("start");
            var fingerprint = game.Session.Original.Fingerprint();
            Click("choiceB");
            Assert.Equal(77, game.Session.FocusPerson);
            Click("rewind");
            Assert.Equal(45, game.Session.CursorTick);
            Click("preview");
            Assert.True(game.Preview);
            Snap("rain");
            Click("cancel");
            Assert.False(game.Preview);
            Assert.Single(game.Session.Branches);
            Click("preview");
            Click("rain");
            Assert.Equal(1, game.Session.SelectedId);
            Assert.Equal(100, game.Session.CursorTick);
            Assert.Equal(67, game.Alternate!.Eater);
            Snap("compare");
            Click("maturity");
            Assert.Equal(58, game.Session.CursorTick);
            var field = game.Session.Branches[1].RainCell!.Value;
            Assert.Equal(EarthB.Core.Stage.Ripe, game.Frame.Cells[field].Stage);
            Assert.NotEqual(EarthB.Core.Stage.Ripe, game.Session.Original.At(58).Cells[field].Stage);
            Snap("harvest");
            Click("showMap");
            Click("showPair");
            Click("meal");
            Assert.Equal(76, game.Session.CursorTick);
            Click("export");
            Assert.Single(Directory.GetFiles(folder.FullName, "*.png"));
            Click("save");
            Click("original");
            Assert.Equal(0, game.Session.SelectedId);
            Click("choiceA");
            Click("preview");
            Click("rain");
            Assert.Equal(3, game.Session.Branches.Count);
            Assert.Equal(98, game.Alternate!.Picker);
            Click("restore");
            Click("confirm");
            Assert.Equal(2, game.Session.Branches.Count);
            Assert.Equal(1, game.Session.SelectedId);
            Assert.Equal(fingerprint, game.Session.Original.Fingerprint());
            Click("language");
            window.Width = 1280;
            window.Height = 720;
            Snap("english");
            window.Width = 1920;
            window.Height = 1080;
            Snap("wide");
            Click("original");
            Click("new");
            Snap("world");
            Click("generate");
            Assert.False(game.Session.Prepared);
            Assert.True(File.Exists(game.SavePath));
            var saved = File.ReadAllBytes(game.SavePath);
            Click("save");
            Click("dismiss");
            Assert.Equal(saved, File.ReadAllBytes(game.SavePath));
        }
        finally
        {
            window.Close();
            folder.Delete(true);
        }
    }
}
