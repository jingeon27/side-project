using EarthB.Online;
using EarthB.Presentation;
using EarthB.Session;
using Godot;

namespace EarthB.Planet;

public partial class Earth
{
    private bool checkRoom, checkHost;
    private PlanetClient? second;
    private PlanetRun? personal;
    private Update? other;
    private int checkpoint, firstFrame, privateTick, speedRequest, forestSite;
    private bool refused;

    // This route is restricted to a fresh, disposable macOS home inside the capture directory.
    private void VerifyHosting(int frame)
    {
        Check(frame < 1750, $"host step {checkpoint}");
        switch (checkpoint)
        {
            case 0 when frame == 10:
                var folder = Path.GetFullPath(Path.Combine(capture!, "temporary-home", "Library", "Application Support", "EarthB", "Server"));
                Check(OperatingSystem.IsMacOS() && folder == LocalRoom.Folder && !Directory.Exists(folder), "isolated host home");
                Tap(Key.K);
                HostRoom();
                break;
            case 1 when game.Shared:
                Check(metrics.Results(Intent.Host, Failure.None) == 1 && RunningRoom() == invitation, "bundled host joined");
                Tap(Key.K);
                firstFrame = frame;
                break;
            case 2 when frame > firstFrame + 8:
                Snap("host");
                LeaveRoom();
                Tap(Key.K);
                HostRoom();
                break;
            case 3 when game.Shared:
                Check(metrics.Results(Intent.Join, Failure.None) == 1, "reused running server");
                Tap(Key.K);
                StopRoom();
                break;
            case 4 when stopping == null && !game.Shared:
                Check(metrics.Results(Intent.StopServer, Failure.None) == 1 &&
                    File.Exists(Path.Combine(LocalRoom.Folder, "planet.eb")) &&
                    !File.Exists(LocalRoom.InvitationFile), "graceful shutdown");
                GD.Print("EARTH B HOST PASS: bundled helper, LAN join, return, join existing, stop, save.");
                CloseGame();
                break;
            default: return;
        }
        checkpoint++;
    }

    // Run against a disposable loopback server only. The second player has an independent WebSocket.
    private void VerifyMultiplayer(int frame)
    {
        if (checkHost) { VerifyHosting(frame); return; }
        Check(frame < 1700, $"shared Earth step {checkpoint}");
        if (second != null)
        {
            while (second.TryRead(out var update))
            {
                other = update;
                refused |= other.Packet.Actions.Any(a => a.PlayerId == other.Packet.Self &&
                    a.RequestId == speedRequest && a.Error == Refusal.NotHost);
            }
        }
        switch (checkpoint)
        {
            case 0 when frame >= 8:
                personal = game;
                Tap(Key.Space);
                privateTick = game.World.Tick;
                Tap(Key.K);
                Check(roomPanel.Visible && game.Paused, "opened multiplayer");
                Tap(Key.Space);
                Check(game.Paused, "no clock input while editing an invitation");
                break;
            case 1 when frame >= 15:
                Snap("multiplayer");
                JoinRoom("invalid", Intent.Join);
                Check(client == null && metrics.Results(Intent.Join, Failure.Invalid) == 1, "invalid invitation");
                Tap(Key.Escape);
                Tap(Key.K);
                var link = OS.GetEnvironment("EARTHB_TEST_INVITE");
                Check(Invitation.TryParse(link, out var endpoint, out var key) && endpoint.IsLoopback, "isolated server");
                JoinRoom(link, Intent.Join);
                second = new PlanetClient(endpoint, key);
                break;
            case 2 when game.Shared:
                Check(room!.Self == room.Host && room.Players.Length == 1 && !roomPanel.Visible, "first host");
                Check(metrics.Results(Intent.Join, Failure.None) == 1, "join confirmed");
                Tap(Key.Space);
                second!.Start();
                break;
            case 3 when room?.Players.Length == 2 && game.Paused && other?.Packet.Paused == true:
                Check(second!.Send(RoomAction.Presence, Home) > 0, "peer marker");
                speedRequest = second.Send(RoomAction.Speed, 16);
                break;
            case 4 when refused && Visitors().Any(p => p.Cell == Home):
                Check(game.Speed == 1, "guest time denied");
                Tap(Key.T);
                Check(orbit.Selected == Home, "travel to peer");
                firstFrame = frame;
                break;
            case 5 when frame - firstFrame > 100:
                Snap("together");
                Tap(Key.B);
                Check(!game.ConfirmingRestart, "no shared restart");
                Tap(Key.R);
                UsePower(Home);
                Check(metrics.Count(Intent.Rain, true) == 0, "no predicted success");
                Tap(Key.E);
                Check(dive?.Cell == Home, "wait for rain underwater");
                break;
            case 6 when other!.World.BlessedUntil[Home] > other.World.Tick && game.World.BlessedUntil[Home] > game.World.Tick:
                Check(metrics.Results(Intent.Rain, Failure.None) == 1, "acknowledged rain");
                Check(other.World.BlessedUntil[Home] == game.World.BlessedUntil[Home], "rain shared");
                var patch = game.World.EcologyAt(Home);
                var expected = .0035f * patch.Litter + .0028f * patch.Bacteria + .0024f * patch.Algae +
                    .0015f * patch.Plankton + .18f;
                Check(Math.Abs(dive!.Turbidity - Math.Min(1, expected)) < .001f, "rain visible underwater while paused");
                Tap(Key.Escape);
                var before = Wire.Snapshot(game.World);
                Tap(Key.X);
                Check(game.Paused && orbit.Selected >= 0 && metrics.Results(Intent.Weather, Failure.None) == 1 &&
                    before.SequenceEqual(Wire.Snapshot(game.World)), "private weather tour in a shared world");
                for (var cell = 0; cell < Biosphere.Width * Biosphere.Height; ++cell)
                {
                    Check(other.World.WeatherAt(cell).Equals(game.World.WeatherAt(cell)), "identical weather on both peers");
                    Check(other.World.EcologyAt(cell).Equals(game.World.EcologyAt(cell)), "identical food webs");
                }
                Tap(Key.T);
                Tap(Key.E);
                Tap(Key.F2);
                Check(dive?.Cell == Biosphere.Downstream(Home), "guest location and river are distinct");
                Tap(Key.E);
                Check(microscope?.Cell == dive?.Cell && game.Paused, "private sample on paused server");
                Tap(Key.E);
                Tap(Key.U);
                Check(observing && before.SequenceEqual(Wire.Snapshot(game.World)), "local camera leaves shared state unchanged");
                Tap(Key.Escape);
                Tap(Key.T);
                forestSite = Enumerable.Range(0, 8192).First(i =>
                    other.World.Forest[i] == 0 && other.World.CanApply(Blessing.Forest, i));
                Check(second!.Send(RoomAction.Forest, forestSite) > 0, "peer planted forest");
                break;
            case 7 when game.World.Forest[forestSite] > 0 && other!.World.Forest[forestSite] > 0:
                Check(Wire.Snapshot(game.World).SequenceEqual(Wire.Snapshot(other.World)), "identical paused planets");
                // A synthetic input goes through the same codec, socket and playout queue without
                // ever opening a real device or saving the received audio.
                var probe = Enumerable.Range(0, Wire.VoiceSamples)
                    .Select(i => VoiceSample.Compress(.08f * MathF.Sin(i * .1f))).ToArray();
                for (var i = 0; i < 4; i++) Check(second!.SendVoice(probe), "voice accepted");
                break;
            case 8 when voice.Hearing(other!.Packet.Self, clock):
                Check(speaking.Visible && !voice.Talking, "receive only");
                firstFrame = frame;
                break;
            case 9 when frame - firstFrame >= 4:
                Check(Math.Abs(speaking.GetRect().GetCenter().X - hud.Size.X * .5f) < 1, "centered voice indicator");
                Snap("voice");
                Tap(Key.Y);
                Check(!voice.Hearing(other!.Packet.Self, clock) && voice.Volume == 0, "mute voice immediately");
                Tap(Key.Y);
                Check(voice.Volume == 75 && metrics.Results(Intent.VoiceMute, Failure.None) == 2, "restore voice playback");
                if (AudioServer.GetDriverName() == "Dummy")
                {
                    Tap(Key.Q);
                    Check(!voice.Talking && metrics.Results(Intent.Talk, Failure.Unsupported) == 1, "no input device");
                }
                Tap(Key.K);
                firstFrame = frame;
                break;
            case 10 when frame - firstFrame > 5:
                Snap("room");
                LeaveRoom();
                Check(game == personal && game.Paused && game.World.Tick == privateTick && !game.Shared, "personal return");
                Check(game.World.BlessedUntil[Home] == 0 && orbit.Selected < 0 && !roomPanel.Visible, "no shared edits on private Earth");
                break;
            case 11 when other?.Packet.Players.Length == 1 && other.Packet.Host == other.Packet.Self:
                second!.Dispose();
                GD.Print("EARTH B MULTIPLAYER PASS: two live sockets, invite, host, pause, role, presence, visit, rain, forest, peer voice, mute, private return, succession.");
                CloseGame();
                break;
            default: return;
        }
        checkpoint++;
    }
}
