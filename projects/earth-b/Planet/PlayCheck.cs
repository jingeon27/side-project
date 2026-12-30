using EarthB.Presentation;
using EarthB.Session;
using Godot;

namespace EarthB.Planet;

public partial class Earth
{
    private string? capture;
    private int frames;
    private bool profile;
    private readonly List<double> intervals = new();
    private ulong lastFrame;
    private Meadow? firstVisit;
    private readonly HashSet<string> pictures = new();
    private DirectoryInfo? scratch;

    private string LaunchDirectory()
    {
        var args = OS.GetCmdlineUserArgs();
        survey = args.Contains("--tour");
        if (survey)
        {
            scratch = Directory.CreateTempSubdirectory("earth-b-tour-");
            return scratch.FullName;
        }
        capture = args.FirstOrDefault(a => a.StartsWith("--capture=", StringComparison.Ordinal))?.Substring(10);
        if (string.IsNullOrWhiteSpace(capture))
        {
            capture = null;
            return ProjectSettings.GlobalizePath("user://");
        }
        Directory.CreateDirectory(capture);
        profile = args.Contains("--profile");
        if (profile)
        {
            frames = -440;
            RenderingServer.RenderLoopEnabled = false;
        }
        scratch = Directory.CreateTempSubdirectory("earth-b-demo-");
        return scratch.FullName;
    }

    private void VerifyFrame()
    {
        try
        {
            if (frames < 0) { SampleFrame(); return; }
            switch (++frames)
            {
                case 10:
                    Check(orbit.Hit(GetViewport().GetVisibleRect().Size / 2).DistanceTo(orbit.Center) < .001f, "camera hit");
                    for (var i = 0; i < 8192; i++) Check(Orbit.CellAt(Orbit.CellNormal(i)) == i, "cell coordinates");
                    Snap("orbit");
                    Press(new Vector2(hud.Size.X - 95, 46));
                    break;
                case 15:
                    Snap("tools");
                    Check(game.Tools, "toolkit opened");
                    Press(new Vector2(hud.Size.X - 250, (hud.Size.Y - 810) * .5f + 528));
                    break;
                case 25:
                    firstVisit = meadow;
                    Check(meadow?.Cell == Home && game.World.Tick > 0, "living ground");
                    Snap("meadow");
                    Check(sounds.Playing, "field audio");
                    Tap(Key.M);
                    Tap(Key.I);
                    break;
                case 28:
                    Snap("landscape");
                    Check(sounds.Muted && !sounds.Playing, "mute fades out");
                    using (var settings = new ConfigFile())
                        Check(settings.Load(settingsFile) == Error.Ok && settings.GetValue("world", "muted").AsBool(), "persistent mute");
                    Tap(Key.M);
                    Check(metrics.Results(Intent.Sound, Failure.None) == 2, "audio controls");
                    Tap(Key.I);
                    Tap(Key.R);
                    Press(GetViewport().GetVisibleRect().Size / 2);
                    Check(game.World.BlessedUntil[Home] > game.World.Tick, "rain applied");
                    break;
                case 56:
                    Snap("rain");
                    Check(meadow?.Rain > .45f && sounds.Playing, "rain and audio");
                    Tap(Key.G);
                    Tap(Key.G);
                    Check(meadow != null && meadow == firstVisit, "same landscape reused");
                    Tap(Key.G);
                    firstVisit = null;
                    Tap(Key.L);
                    Tap(Key.Tab);
                    break;
                case 62:
                    Snap("tools-en");
                    Check(meadow == null && game.Tools && english, "returned to orbit");
                    Tap(Key.Tab);
                    Tap(Key.Space);
                    Check(game.Paused, "paused");
                    var occupied = game.World.Villages;
                    var site = Enumerable.Range(0, 8192).First(c => game.World.CanApply(Blessing.Village, c));
                    Tap(Key.V);
                    UsePower(site);
                    Check(game.World.Villages == occupied + 1, "founded a village");
                    var seed = Enumerable.Range(0, 8192).First(c => game.World.CanApply(Blessing.Forest, c));
                    Tap(Key.F);
                    UsePower(seed);
                    Check(game.World.Forest[seed] >= 35, "planted a forest");
                    var copy = new PlanetSlot(Path.Combine(scratch!.FullName, "planet.eb")).Open();
                    Check(copy.Villages == game.World.Villages && copy.Tick == game.World.Tick, "saved planet");
                    Tap(Key.L);
                    Tap(Key.Space);
                    orbit.Select(Orbit.CellNormal(Home));
                    Tap(Key.G);
                    Tap(Key.I);
                    game.Advance(5);
                    Check(meadow?.Cell == Home && game.World.Town[Home] > 0, "home before close-up");
                    elapsed = 118;
                    break;
                case 102:
                    Snap("dusk");
                    elapsed = 4;
                    TravelNearDog();
                    break;
                case 149:
                    TravelNearDog();
                    Press(meadow!.DogScreen!.Value);
                    Check(meadow.Following, "pick and track dog");
                    break;
                case 195:
                    Snap("dog");
                    Check(metrics.Results(Intent.Approach, Failure.None) == 2, "approach on double-click");
                    Tap(Key.P);
                    Check(!meadow!.Following && metrics.Results(Intent.Companion, Failure.None) == 2, "release companion");
                    Tap(Key.I);
                    Tap(Key.N);
                    break;
                case 204: CheckRegion(Biome.Rainforest); break;
                case 213: CheckRegion(Biome.Desert); break;
                case 222: CheckRegion(Biome.Alpine); break;
                case 231: CheckRegion(Biome.Savanna); break;
                case 240: CheckRegion(Biome.Boreal); break;
                case 249:
                    Check(meadow?.Cell == Home, "route returns home");
                    Check(metrics.Count(Intent.Explore, false) == 6 && metrics.Results(Intent.Explore, Failure.None) == 6, "six trips");
                    game.Advance(32);
                    Check(game.World.LastMigration != null, "new autonomous village");
                    Tap(Key.G);
                    Tap(Key.Space);
                    break;
                case 253:
                    Check(hud.RecentTrip != null, "recent migration visible");
                    Snap("discovery");
                    Press(new Vector2(72, 84));
                    Check(orbit.Selected == game.World.LastMigration!.Value.Destination, "focus most recent village");
                    Check(game.Paused && metrics.Results(Intent.Migration, Failure.None) == 1, "migration leaves clock paused");
                    break;
                case 411:
                    Check(orbit.Center.DistanceTo(orbit.Focus) < .001f, "end of flight");
                    Snap("migration");
                    Tap(Key.G);
                    Check(arrival != null, "pending terrain");
                    Tap(Key.Escape);
                    Check(meadow == null && arrival == null && metrics.Results(Intent.View, Failure.Cancelled) == 1,
                        "cancel before terrain build");
                    Tap(Key.G);
                    break;
                case 413:
                    Snap("arrival");
                    break;
                case 420:
                    Check(meadow?.Cell == game.World.LastMigration!.Value.Destination, "enter new village");
                    GD.Print("EARTH B PASS: globe, 8192 cells, tools, growth, ground, rain, forest, village, restore, six biomes, approach, companion, audio, migration.");
                    CloseGame();
                    break;
            }
        }
        catch (Exception ex) { GD.PushError(ex.Message); CloseGame(1); }
    }

    private void TravelNearDog()
    {
        var camera = GetViewport().GetCamera3D();
        var site = new Vector3(-1.1f, meadow!.HeightAt(-1.1f, 6.9f), 6.9f);
        _Input(new InputEventMouseButton
        {
            ButtonIndex = MouseButton.Left,
            Position = camera.UnprojectPosition(site),
            DoubleClick = true,
            Pressed = true
        });
    }

    private void CheckRegion(Biome expected)
    {
        Check(meadow != null && Ecoregions.At(game.World, meadow.Cell) == expected, expected.ToString());
        Snap(expected.ToString().ToLowerInvariant());
        Tap(Key.N);
    }

    // Optional warm frame-time sample, independent of capture readbacks and shader startup.
    private void SampleFrame()
    {
        RenderingServer.ForceDraw(false, 1.0 / 60);
        var now = Time.GetTicksUsec();
        if (frames is >= -400 and < -220 or >= -180 and < 0) intervals.Add((now - lastFrame) / 1000d);
        lastFrame = now;
        if (++frames is not (-220 or 0)) return;
        intervals.Sort();
        GD.Print($"FRAME {(meadow == null ? "orbit" : "ground")} n={intervals.Count} median={intervals[intervals.Count / 2]:F2}ms p95={intervals[(int)(intervals.Count * .95)]:F2}ms meanFPS={1000d / intervals.Average():F1}");
        intervals.Clear();
        Tap(Key.G);
        if (frames == 0)
        {
            RenderingServer.RenderLoopEnabled = true;
            orbit.Select(Vector3.Zero);
            Tap(Key.O);
            Tap(Key.O);
        }
    }

    private static void Check(bool ok, string check)
    {
        if (!ok) throw new InvalidDataException($"Planet verification failed at {check}.");
    }

    private void Tap(Key code) => _Input(new InputEventKey { Keycode = code, Pressed = true });

    private void Press(Vector2 point)
    {
        _Input(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = point, Pressed = true });
        _Input(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = point, Pressed = false });
    }

    private void Snap(string name)
    {
        // macOS may stop presenting an occluded window. Render the current world to the viewport explicitly.
        RenderingServer.ForceDraw(false, 1.0 / 60);
        using var shot = GetViewport().GetTexture().GetImage();
        var result = shot.SavePng(Path.Combine(capture!, name + ".png"));
        Check(result == Error.Ok, name);
        Check(pictures.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(shot.GetData()))), "stale frame at " + name);
        GD.Print("Captured ", name, " ", shot.GetSize());
    }
}
