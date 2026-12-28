using System;
using System.IO;
using System.Linq;
using EarthB.Presentation;
using EarthB.Viewer;
using UnityEngine;

namespace EarthB.Game
{
    public sealed class EarthBPlayer : MonoBehaviour
    {
        private void Awake()
        {
            if (Environment.GetCommandLineArgs().Contains("-earthVerify"))
            {
                try
                {
                    Parity.Verify(Path.Combine(Application.streamingAssetsPath, "earth-parity.txt"));
                    Debug.Log("Earth B parity OK: 100 ticks.");
                    Application.Quit(0);
                }
                catch (Exception error)
                {
                    Debug.LogError("Earth B parity failed: " + error.Message);
                    Application.Quit(1);
                }
                return;
            }
            var camera = gameObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color32(18, 36, 39, 255);
            camera.cullingMask = 0;
            gameObject.AddComponent<AudioListener>();
            var replayPath = PlaybackScreen.Argument("-earthReplay");
            var metrics = new Metrics(replay: replayPath != null);
            void Notify(string name, bool completed)
            {
                if (!Enum.TryParse(name, out Intent intent)) return;
                if (completed) metrics.Complete(intent);
                else metrics.Click(intent);
            }
            if (replayPath != null)
            {
                var player = gameObject.AddComponent<ReplayPlayer>();
                player.Activity = Notify;
                metrics.Click(Intent.Replay);
                var loaded = player.Open(replayPath, PlaybackScreen.Argument("-earthCompare"));
                metrics.Complete(Intent.Replay, loaded ? Failure.None : Failure.Corrupt);
                return;
            }
            var game = gameObject.AddComponent<GameScreen>();
            game.Activity = Notify;
            game.Open(metrics);
        }
    }
}
