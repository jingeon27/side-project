using System.IO;
using EarthB.Presentation;
using EarthB.Session;

namespace EarthB.Game
{
    // Both screens stay alive across H. Only the visible clock advances.
    internal sealed class PlayModes
    {
        public readonly PlanetRun Planet;
        public readonly string HistoryPath;
        private readonly Metrics metrics;
        public HistoryBoard History { get; private set; }
        public bool InHistory { get; private set; }

        public PlayModes(string folder, Metrics metrics)
        {
            this.metrics = metrics;
            Planet = new PlanetRun(Path.Combine(folder, "planet.eb"), metrics);
            HistoryPath = Path.Combine(folder, "earth-b.slot");
        }

        public void AdvancePlanet(double elapsed)
        {
            if (!InHistory) Planet.Advance(elapsed);
        }

        public void OpenHistory()
        {
            Planet.Cancel();
            Planet.Flush();
            if (History == null)
            {
                Install(Scenario.Create());
                metrics.Complete(Intent.Create);
            }
            InHistory = true;
        }

        public void Install(GameSession game)
        {
            if (game.FocusPerson < 0) game.FocusPerson = 0;
            History = new HistoryBoard(game);
        }

        public void OpenPlanet() => InHistory = false;
    }
}
