using Avalonia;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using EarthB.Desktop;
using EarthB.Presentation;
using Avalonia.Controls;
using Avalonia.VisualTree;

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
        Assert.Equal(100, play.Selected.Tick);
        Assert.InRange(play.Tick, 92, 100);
    }

    [Fact]
    public void FollowCameraKeepsTheRenderedCellAndPickingInSyncAcrossMapEdges()
    {
        foreach (var focus in new[] { 0, 31, 992, 1023, 420 })
        {
            var camera = new MapCamera(focus, true);
            Assert.Equal((8, 8), camera.Position(focus));
            for (var row = 0; row < 16; row++)
            for (var col = 0; col < 16; col++)
            {
                var cell = camera.Cell(col, row);
                Assert.Equal((col, row), camera.Position(cell));
                Assert.Equal(cell, Artwork.TileAt(camera, new Point(Artwork.MapX + 40 * col + 20, Artwork.MapY + 40 * row + 20)));
            }
        }
    }

    [AvaloniaFact]
    public void DraggingPausesAndRecordsOneSeekAndFollowPicksTheCorrectResident()
    {
        var sent = new List<Metric>();
        var metrics = new Metrics("test", true, sent.Add);
        var window = new GameWindow(Path.GetTempPath(), metrics) { Width = 1440, Height = 840 };
        try
        {
            window.Show();
            using var first = window.CaptureRenderedFrame();
            var play = window.Game;
            var before = play.Selected.Fingerprint();
            void KeyTap(PhysicalKey key)
            {
                window.KeyPressQwerty(key, RawInputModifiers.None);
                window.KeyReleaseQwerty(key, RawInputModifiers.None);
            }
            KeyTap(PhysicalKey.B);
            Assert.Equal(77, play.Person.Id);
            KeyTap(PhysicalKey.F);
            Assert.True(play.Following);
            Assert.Equal(16, play.Camera.Span);
            var target = play.Frame.People.First(resident =>
            {
                var at = play.Camera.Position(resident.Cell);
                return at.X < 16 && at.Y < 16 && resident.Id != play.Person.Id &&
                    play.Frame.People.Count(p => p.Cell == resident.Cell) == 1;
            });
            var point = play.Camera.Position(target.Cell);
            var center = new Point(Artwork.MapX + 40 * point.X + 20, Artwork.MapY + 40 * point.Y + 20);
            window.MouseMove(center);
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            Assert.Equal(target.Id, play.Person.Id);
            Assert.Equal(1, metrics.Count(Intent.Follow, false));
            Assert.Equal(1, metrics.Results(Intent.Follow, Failure.None));
            KeyTap(PhysicalKey.Space);
            Assert.True(play.Playing);
            Point At(double fraction) => new(Artwork.SeekX + (Artwork.SeekEnd - Artwork.SeekX) * fraction, Artwork.SeekY);
            window.MouseDown(At(.88), MouseButton.Left);
            window.MouseMove(At(.67), RawInputModifiers.LeftMouseButton);
            Assert.False(play.Playing);
            Assert.Equal(67, play.Tick);
            window.MouseUp(At(.45), MouseButton.Left);
            Assert.Equal(45, play.Tick);
            Assert.Equal(1, metrics.Count(Intent.Seek, false));
            Assert.Equal(1, metrics.Results(Intent.Seek, Failure.None));
            Assert.Equal(before, play.Selected.Fingerprint());
            Assert.Equal(new[] { "earth_follow_clicked", "earth_follow_completed" },
                sent.Where(m => m.EventName.Contains("follow")).Select(m => m.EventName));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CanPickRewindCancelCompareSaveAndReturn()
    {
        var folder = Directory.CreateTempSubdirectory("EarthB-tests-");
        var metrics = new Metrics();
        var window = new GameWindow(folder.FullName, metrics) { Width = 1440, Height = 840 };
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
                var buttons = window.GetVisualDescendants().OfType<Button>().Where(x => x.IsEffectivelyVisible &&
                    x.Parent is Canvas).ToArray();
                foreach (var button in buttons)
                {
                    var corner = button.TranslatePoint(new Point(button.Bounds.Width, button.Bounds.Height), window)!.Value;
                    Assert.InRange(corner.X, 1, window.ClientSize.Width);
                    Assert.InRange(corner.Y, 1, window.ClientSize.Height);
                    Assert.DoesNotContain(buttons, other => other != button && other.Bounds.Intersects(button.Bounds));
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
            Click("follow");
            Assert.True(game.Following);
            window.MouseMove(new Point(692, 425));
            Snap("follow");
            Click("follow");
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
            Assert.Equal(100, game.Selected.Tick);
            Assert.Equal(58, game.Session.CursorTick);
            Assert.Equal(67, game.Alternate!.Eater);
            Snap("compare");
            Click("rainStart");
            Assert.Equal(46, game.Tick);
            Click("sprout");
            Assert.Equal(48, game.Tick);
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
            Click("alternative");
            Assert.Equal(1, metrics.Count(Intent.Alternative, false));
            Assert.Equal(1, metrics.Results(Intent.Alternative, Failure.None));
            Assert.True(game.Preview);
            Assert.Equal(590, game.Target!.Value.Grain);
            Assert.Equal(45, game.Tick);
            Assert.Equal(2, game.Session.Branches.Count);
            Click("cancel");
            Assert.True(game.Pair);
            Assert.Equal(76, game.Tick);
            Assert.Equal(67, game.Person.Id);
            Assert.Equal(549, game.Target!.Value.Grain);
            Assert.Equal(2, game.Session.Branches.Count);
            Click("export");
            var card = Assert.Single(Directory.GetFiles(folder.FullName, "*.png"));
            using (var image = new Avalonia.Media.Imaging.Bitmap(card))
                Assert.Equal(new PixelSize(1440, 746), image.PixelSize);
            Assert.True(window.Button("folder").IsVisible);
            if (Environment.GetEnvironmentVariable("EARTH_SCREENSHOTS") is { } output)
                File.Copy(card, Path.Combine(output, "card.png"), true);
            Click("save");
            Click("original");
            Assert.Equal(0, game.Session.SelectedId);
            Assert.Equal(77, game.Person.Id);
            Assert.Equal(549, game.Target!.Value.Grain);
            Click("switch");
            Click("alternative");
            Click("rain");
            Assert.Equal(3, game.Session.Branches.Count);
            Assert.Equal(98, game.Alternate!.Picker);
            Snap("second");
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
            var input = window.GetVisualDescendants().OfType<TextBox>().Single();
            input.Text = "-1";
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.False(window.Button("generate").IsEnabled);
            input.Text = "317";
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.True(window.Button("generate").IsEnabled);
            Click("generate");
            Assert.Equal(317, game.Session.Seed);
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
