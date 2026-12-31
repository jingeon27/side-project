using EarthB.Presentation;
using EarthB.Session;
using Godot;

namespace EarthB.Planet;

public partial class Earth
{
    private string? capture;
    private int frames;
    private bool profile, observeOrigins, observeWeather, checkEcology, checkCamera;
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
        checkHost = args.Contains("--check-local");
        checkRoom = checkHost || args.Contains("--multiplayer");
        profile = args.Contains("--profile");
        observeOrigins = args.Contains("--origins");
        observeWeather = args.Contains("--weather");
        checkEcology = args.Contains("--ecology");
        checkCamera = args.Contains("--camera");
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
            if (checkRoom) { VerifyMultiplayer(++frames); return; }
            if (frames < 0) { SampleFrame(); return; }
            if (checkEcology) { VerifyEcology(++frames); return; }
            if (checkCamera) { VerifyCamera(++frames); return; }
            if (observeWeather) { VerifyWeather(++frames); return; }
            if (observeOrigins) { VerifyOrigins(++frames); return; }
            switch (++frames)
            {
                case 10:
                    Check(orbit.Hit(GetViewport().GetVisibleRect().Size / 2).DistanceTo(orbit.Center) < .001f, "camera hit");
                    for (var i = 0; i < 8192; i++) Check(Orbit.CellAt(Orbit.CellNormal(i)) == i, "cell coordinates");
                    Check(game.World.Population == 0 && game.World.Villages == 0 && game.World.Camp < 0, "uninhabited Earth");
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
                    Check(meadow is { HasDeer: true, HasDog: false }, "wildlife before settlement");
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
                    Tap(Key.V);
                    UsePower(Home);
                    Check(game.World.PreferredSite == Home && game.World.Population == 0, "guidance creates no people");
                    Tap(Key.J);
                    Check(orbit.Selected == Home && metrics.Results(Intent.Origins, Failure.None) == 1, "find first site");
                    var seed = Enumerable.Range(0, 8192).First(c => game.World.CanApply(Blessing.Forest, c));
                    Tap(Key.F);
                    UsePower(seed);
                    Check(game.World.Forest[seed] >= 35, "planted a forest");
                    var copy = new PlanetSlot(Path.Combine(scratch!.FullName, "planet.eb")).Open();
                    Check(copy.PreferredSite == Home && copy.Population == 0 && copy.Tick == game.World.Tick, "saved planet");
                    Tap(Key.L);
                    Tap(Key.Space);
                    orbit.Select(Orbit.CellNormal(Home));
                    Tap(Key.G);
                    Tap(Key.I);
                    Tap(Key.P);
                    break;
                case 110:
                    Check(meadow is { Following: true, HasDeer: true }, "track deer");
                    Snap("deer");
                    Tap(Key.P);
                    meadow!.FrameCamp();
                    AdvanceTo(112);
                    break;
                case 124:
                    Check(game.World.Epoch == Settlement.Camp && game.World.Camp == Home && game.World.Villages == 0, "camp");
                    Snap("camp");
                    AdvanceTo(222);
                    break;
                case 143:
                    Check(game.World.CultureAt(Home) == Settlement.Hamlet && !meadow!.HasDog, "first hut");
                    Snap("hamlet");
                    AdvanceTo(344);
                    break;
                case 159:
                    Check(game.World.CultureAt(Home) == Settlement.Farming && meadow!.HasDog, "first fields");
                    Snap("farming");
                    AdvanceTo(536);
                    meadow!.FrameLandscape();
                    break;
                case 178:
                    Check(game.World.CultureAt(Home) == Settlement.Village, "mature village");
                    Snap("village");
                    elapsed = 118;
                    break;
                case 205:
                    Snap("dusk");
                    elapsed = 151;
                    break;
                case 218:
                    Snap("midnight");
                    elapsed = 4;
                    TravelNearDog();
                    break;
                case 265:
                    TravelNearDog();
                    Press(meadow!.AnimalScreen!.Value);
                    Check(meadow.Following, "pick and track dog");
                    break;
                case 311:
                    Snap("dog");
                    Check(metrics.Results(Intent.Approach, Failure.None) == 2, "approach on double-click");
                    Tap(Key.P);
                    Check(!meadow!.Following && metrics.Results(Intent.Companion, Failure.None) == 4, "release companion");
                    Tap(Key.I);
                    Tap(Key.N);
                    break;
                case 320: CheckRegion(Biome.Rainforest); break;
                case 329: CheckRegion(Biome.Desert); break;
                case 338: CheckRegion(Biome.Alpine); break;
                case 347: CheckRegion(Biome.Savanna); break;
                case 356: CheckRegion(Biome.Boreal); break;
                case 365:
                    Check(meadow?.Cell == Home, "route returns home");
                    Check(metrics.Count(Intent.Explore, false) == 6 && metrics.Results(Intent.Explore, Failure.None) == 6, "six trips");
                    while (game.World.LastMigration == null && game.World.Tick < 5000) game.Advance(1);
                    Check(game.World.LastMigration != null, "new autonomous village");
                    Tap(Key.G);
                    Tap(Key.Space);
                    break;
                case 369:
                    Check(hud.RecentTrip != null, "recent migration visible");
                    Snap("discovery");
                    Press(new Vector2(72, 84));
                    Check(orbit.Selected == game.World.LastMigration!.Value.Destination, "focus most recent village");
                    Check(game.Paused && metrics.Results(Intent.Migration, Failure.None) == 1, "migration leaves clock paused");
                    break;
                case 527:
                    Check(orbit.Center.DistanceTo(orbit.Focus) < .001f, "end of flight");
                    Snap("migration");
                    Tap(Key.G);
                    Check(arrival != null, "pending terrain");
                    Tap(Key.Escape);
                    Check(meadow == null && arrival == null && metrics.Results(Intent.View, Failure.Cancelled) == 1,
                        "cancel before terrain build");
                    Tap(Key.G);
                    break;
                case 529:
                    Snap("arrival");
                    break;
                case 536:
                    Check(meadow?.Cell == game.World.LastMigration!.Value.Destination, "enter new village");
                    Tap(Key.Tab);
                    break;
                case 538:
                    Press(new Vector2(hud.Size.X - 148, (hud.Size.Y - 810) * .5f + 346));
                    break;
                case 540:
                    Check(game.ConfirmingRestart && game.Paused, "restart needs confirmation");
                    Snap("restart");
                    Tap(Key.Escape);
                    Check(game.Paused && game.Tools && !game.ConfirmingRestart && game.World.Villages > 0, "cancel keeps world");
                    Tap(Key.B);
                    Tap(Key.Enter);
                    Check(!game.Paused && !game.Tools && game.World.Tick == 0 && game.World.Population == 0, "restart from wilderness");
                    var archive = Directory.GetFiles(Path.Combine(scratch!.FullName, "archives"), "*.eb").Single();
                    Check(new PlanetSlot(archive).Open().Villages > 0 && meadow == null, "archive prior Earth");
                    break;
                case 551:
                    Check(orbit.Selected == -1 && hud.RecentTrip == null && game.World.Seed == 8, "no stale focus");
                    Snap("rebirth");
                    GD.Print("EARTH B PASS: globe, 8192 cells, tools, wilderness, deer, foragers, huts, farming, ground, rain, forest, village, restore, six biomes, approach, companion, audio, migration, archive and restart.");
                    CloseGame();
                    break;
            }
        }
        catch (Exception ex) { GD.PushError(ex.Message); CloseGame(1); }
    }

    // This second route never uses a power. Only the camera is controlled by the player.
    private void VerifyOrigins(int frame)
    {
        var world = game.World;
        switch (frame)
        {
            case 8:
                Check(world.Population == 0 && world.Villages == 0, "pristine planet");
                _Input(new InputEventKey { Keycode = Key.Key3, Pressed = true });
                Check(game.Speed == 1, "ignore external input in isolated capture");
                Tap(Key.J);
                Check(metrics.Results(Intent.Origins, Failure.Invalid) == 1, "no phantom settlement");
                AdvanceTo(88);
                break;
            case 14:
                Check(world.Camp >= 0 && world.Population == Biosphere.Pioneers && world.Villages == 0, "first people");
                Check(notice.Contains(Biosphere.Pioneers.ToString()), "announcement follows the new era");
                Snap("first-band");
                Press(new Vector2(72, 84));
                Check(orbit.Selected == world.Camp && metrics.Results(Intent.Origins, Failure.None) == 1, "locate first band");
                break;
            case 118:
                Check(orbit.Center.DistanceTo(orbit.Focus) < .001f, "flight to east Africa");
                Snap("cradle");
                Tap(Key.G);
                break;
            case 137:
                Check(meadow?.Cell == world.Camp && world.Epoch == Settlement.Camp, "descend into camp");
                Snap("africa");
                AdvanceTo(160);
                break;
            case 155:
                Check(world.Epoch == Settlement.Hamlet && world.FirstVillage == meadow?.Cell, "settle in place");
                Snap("shelter");
                AdvanceTo(270);
                break;
            case 172:
                Check(world.Epoch == Settlement.Farming && world.Farms.Any(active => active), "farm in place");
                Snap("crops");
                AdvanceTo(480);
                break;
            case 192:
                Check(world.Epoch == Settlement.Village && meadow!.HasDog, "community");
                Snap("community");
                AdvanceTo(560);
                break;
            case 202:
                Check(world.LastMigration.HasValue && metrics.Count(Intent.Power, false) == 0, "autonomous migration");
                GD.Print($"EARTH B ORIGINS PASS: {world.Population} people, {world.Villages} settlements, no interventions.");
                CloseGame();
                break;
        }
    }

    private void TravelNearDog()
    {
        var camera = GetViewport().GetCamera3D();
        var site = new Vector3(-1.1f, meadow!.HeightAt(-1.1f, 6.9f), 6.9f);
        HandleInput(new InputEventMouseButton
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

    private void Tap(Key code) => HandleInput(new InputEventKey { Keycode = code, Pressed = true });

    private void Press(Vector2 point)
    {
        HandleInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = point, Pressed = true });
        HandleInput(new InputEventMouseButton { ButtonIndex = MouseButton.Left, Position = point, Pressed = false });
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
