using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace EarthB.Desktop;

public sealed class App : Application
{
    [STAThread]
    public static int Main(string[] args) =>
        AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var directory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EarthB");
            var main = new GameWindow(directory);
            desktop.MainWindow = main;
            if (desktop.Args?.Contains("--verify") == true)
            {
                main.Opened += (_, _) => Dispatcher.UIThread.Post(() =>
                {
                    var game = main.Game;
                    var original = game.Session.Original.Fingerprint();
                    game.Prepare();
                    game.Rain();
                    if (game.Tick != 58 || game.Alternate?.MatureTick != 57 || original != game.Session.Original.Fingerprint())
                        throw new InvalidDataException("Prepared branch did not replay.");
                    game.TryOther();
                    game.Cancel();
                    if (!game.Pair || game.Tick != 58 || game.Selected.Id != 1)
                        throw new InvalidDataException("Cancel did not return to the comparison.");
                    var research = new ResearchWindow(ResearchWindow.Bundled(), false);
                    research.Show(main);
                    research.Seek(256);
                    research.CycleControl();
                    Dispatcher.UIThread.Post(() =>
                    {
                        Console.WriteLine("Earth B OK: native game, rain branch, original, three research records.");
                        research.Close();
                        desktop.Shutdown(0);
                    }, DispatcherPriority.ApplicationIdle);
                }, DispatcherPriority.ApplicationIdle);
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
