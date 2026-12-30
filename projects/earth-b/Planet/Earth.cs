using EarthB.Presentation;
using EarthB.Session;
using Godot;

namespace EarthB.Planet;

public partial class Earth : Node3D
{
    internal const int Home = 18 * 128 + 109;
    private readonly Metrics metrics = new();
    private readonly Orbit orbit = new();
    private PlanetRun game = null!;
    private PlanetHud hud = null!;
    private FieldAudio sounds = null!;
    private readonly ConfigFile preferences = new();
    private string settingsFile = "";
    private Meadow? meadow, previousTerrain;
    private (int Cell, Intent Intent, ulong ReadyFrame)? arrival;
    private bool moving, closing;
    private int hovered = -1;
    private double elapsed;
    private double clock;
    private double messageUntil, guideUntil = 12, cameraUntil;
    private string notice = "";
    private Vector2? pressed;
    private bool dragged, english;
    private string T(string ko, string en) => english ? en : ko;

    public override void _Ready()
    {
        GetTree().AutoAcceptQuit = false;
        var root = LaunchDirectory();
        settingsFile = Path.Combine(root, "view.cfg");
        if (File.Exists(settingsFile)) preferences.Load(settingsFile);
        english = preferences.GetValue("world", "english", false).AsBool();
        orbit.ShowClouds = preferences.GetValue("world", "clouds", true).AsBool();
        sounds = new FieldAudio(this) { Muted = preferences.GetValue("world", "muted", false).AsBool() };
        game = new PlanetRun(Path.Combine(root, "planet.eb"), metrics, orbit: preferences.GetValue("world", "orbit", true).AsBool());
        AddChild(orbit);
        orbit.Update(game.World, 0, 0, false, -1, null);
        var layer = new CanvasLayer();
        AddChild(layer);
        hud = new PlanetHud(game);
        layer.AddChild(hud);
        if (game.Storage == PlanetStorage.Recovered) Say(T("이전 정상 저장에서 복구했습니다.", "Recovered from a backup."));
        GD.Print($"Earth B 3D: {game.World.Population} people, {game.World.Trees} forests, {game.World.Villages} settlements");
    }

    private void Say(string text, double duration = 3.2)
    {
        notice = text;
        messageUntil = clock + duration;
    }

    private void Inspect(Vector3 point)
    {
        metrics.Click(Intent.Inspect);
        orbit.Select(point);
        cameraUntil = clock + 10;
        metrics.Complete(Intent.Inspect);
    }

    private void ReturnToOrbit()
    {
        previousTerrain = meadow!;
        previousTerrain.Visible = false;
        previousTerrain.ProcessMode = ProcessModeEnum.Disabled;
        meadow = null;
        orbit.Visible = true;
        orbit.Activate();
        orbit.Reset();
    }

    private void Travel(int? destination = null)
    {
        var leaving = meadow != null && !destination.HasValue;
        var intent = destination.HasValue ? Intent.Explore : leaving ? Intent.Planet : Intent.View;
        metrics.Click(intent);
        game.Cancel();
        if (moving) { metrics.Complete(Intent.Move); moving = false; }
        if (leaving)
        {
            ReturnToOrbit();
            FinishTravel(intent);
            return;
        }
        var chosen = destination ?? (orbit.Selected < 0 ? Home : orbit.Selected);
        if (!game.World.Terrain.Habitable(chosen))
        {
            Say(T("생활 가능한 육지를 고르세요. Esc로 선택을 지울 수 있습니다.", "Choose habitable land. Esc clears the selection."));
            metrics.Complete(intent, Failure.Invalid);
            return;
        }
        // Reopening a cached terrain needs no loading state. For a first visit, present the
        // destination before the graphics driver prepares its pipelines on the main thread.
        if ((meadow ?? previousTerrain)?.Cell == chosen || survey)
        {
            EnterTerrain(chosen, intent);
            return;
        }
        arrival = (chosen, intent, Engine.GetProcessFrames() + 3);
        hud.Arriving(Ecoregions.Name(Ecoregions.At(game.World, chosen), english));
    }

    private void EnterTerrain(int chosen, Intent intent)
    {
        orbit.Select(Orbit.CellNormal(chosen));
        orbit.CenterOn(orbit.Focus);
        orbit.Visible = false;
        var existing = meadow ?? previousTerrain;
        previousTerrain = null;
        if (existing?.Cell == chosen)
        {
            meadow = existing;
            meadow.Visible = true;
            meadow.ProcessMode = ProcessModeEnum.Inherit;
            meadow.Activate();
        }
        else
        {
            existing?.QueueFree();
            meadow = new Meadow();
            AddChild(meadow);
            meadow.Build(game.World, chosen);
        }
        FinishTravel(intent);
    }

    private void FinishTravel(Intent intent)
    {
        guideUntil = clock + 7;
        cameraUntil = clock + 8;
        metrics.Complete(intent);
    }

    private void CancelArrival()
    {
        if (arrival is not { } trip) return;
        arrival = null;
        hud.Arriving(null);
        metrics.Complete(trip.Intent, Failure.Cancelled);
    }

    private void VisitMigration()
    {
        metrics.Click(Intent.Migration);
        if (hud.RecentTrip is not { } trip || game.World.Town[trip.Destination] == 0)
        {
            Say(T("주민들이 새 마을을 세우면 이곳에서 볼 수 있습니다.", "Look here when families settle a new village."));
            metrics.Complete(Intent.Migration, Failure.Invalid);
            return;
        }
        game.Cancel();
        if (moving) { metrics.Complete(Intent.Move); moving = false; }
        if (meadow != null) ReturnToOrbit();
        orbit.TraceMigration(trip.Origin, trip.Destination);
        cameraUntil = clock + 15;
        var day = trip.Tick / Biosphere.TicksPerDay + 1;
        Say(T($"{day:N0}일째에 주민 {Biosphere.Migrants}명이 이주한 곳입니다.", $"{Biosphere.Migrants} people settled here on day {day:N0}."), 7.5);
        hud.DismissTrip(clock);
        metrics.Complete(Intent.Migration);
    }

    private void History()
    {
        metrics.Click(Intent.History);
        var folder = Path.GetDirectoryName(OS.GetExecutablePath())!;
        var desktop = OS.GetName() == "macOS" ? Path.Combine(folder, "../Helpers/EarthB-History") : Path.Combine(folder, "EarthB-History.exe");
        if (!File.Exists(desktop) && OS.HasFeature("editor"))
            desktop = ProjectSettings.GlobalizePath("res://../artifacts/history/Earth B.app/Contents/MacOS/EarthB");
        if (!File.Exists(desktop) || OS.CreateProcess(Path.GetFullPath(desktop), []) < 0)
        {
            Say(T("기록 앱을 찾을 수 없습니다. 전체 패키지에서 실행하세요.", "History is available in the complete desktop package."));
            metrics.Complete(Intent.History, Failure.Unsupported);
            return;
        }
        game.Cancel();
        metrics.Complete(Intent.History);
    }

    private void ChangePower(Blessing action)
    {
        if (game.Power == action) game.Cancel();
        else game.Select(action);
    }

    private void SavePreferences()
    {
        preferences.SetValue("world", "english", english);
        preferences.SetValue("world", "clouds", orbit.ShowClouds);
        preferences.SetValue("world", "muted", sounds.Muted);
        preferences.SetValue("world", "orbit", game.Orbit);
        if (preferences.Save(settingsFile) != Error.Ok)
            Say(T("이번 실행에서만 설정을 유지합니다.", "Settings apply for this session only."));
    }

    private void Follow()
    {
        metrics.Click(Intent.Companion);
        if (meadow == null || !meadow.Follow())
        {
            Say(T("마을에 내려가면 개를 따라갈 수 있습니다.", "Visit an inhabited village to follow its dog."));
            metrics.Complete(Intent.Companion, Failure.Invalid);
            return;
        }
        game.Cancel();
        cameraUntil = clock + 12;
        if (meadow.Following) Say(T("개를 따라갑니다. 이동하거나 Esc로 놓아주세요.", "Following the dog. Move or press Esc to leave."), 2.4);
        metrics.Complete(Intent.Companion);
    }

    private void Command(Key key)
    {
        notice = "";
        if (key is Key.Tab or Key.R or Key.F or Key.V or Key.Escape or Key.J) hud.Visible = true;
        switch (key)
        {
            case Key.Escape:
                if (game.Tools || game.Power != null) game.Cancel();
                else if (meadow?.Following == true) Follow();
                else if (meadow != null) Travel();
                else if (orbit.Selected >= 0) Inspect(Vector3.Zero);
                else if (DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen) Command(Key.F11);
                break;
            case Key.Space: game.TogglePause(); break;
            case Key.Tab: game.ToggleTools(); break;
            case Key.Key1: game.SetSpeed(1); break;
            case Key.Key2: game.SetSpeed(4); break;
            case Key.Key3: game.SetSpeed(16); break;
            case Key.R: ChangePower(Blessing.Rain); break;
            case Key.F: ChangePower(Blessing.Forest); break;
            case Key.V: ChangePower(Blessing.Village); break;
            case Key.G: Travel(); break;
            case Key.N:
                Travel(Ecoregions.Next(game.World, meadow?.Cell ?? (orbit.Selected >= 0 ? orbit.Selected : Home)));
                break;
            case Key.H: History(); break;
            case Key.J: VisitMigration(); break;
            case Key.P: Follow(); break;
            case Key.M:
                metrics.Click(Intent.Sound);
                sounds.Muted = !sounds.Muted;
                Say(sounds.Muted ? T("환경음 끔", "Ambience muted") : T("환경음 켬", "Ambience on"), 1.8);
                metrics.Complete(Intent.Sound);
                break;
            case Key.O: game.ToggleOrbit(); cameraUntil = 0; break;
            case Key.C:
                metrics.Click(Intent.Clouds);
                orbit.ShowClouds = !orbit.ShowClouds;
                metrics.Complete(Intent.Clouds);
                break;
            case Key.L:
                metrics.Click(Intent.Language);
                english = !english;
                metrics.Complete(Intent.Language);
                break;
            case Key.I:
                metrics.Click(Intent.View);
                if (game.Tools || game.Power != null) game.Cancel();
                hud.Visible = !hud.Visible;
                metrics.Complete(Intent.View);
                break;
            case Key.F11:
                metrics.Click(Intent.Fullscreen);
                DisplayServer.WindowSetMode(DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen ?
                    DisplayServer.WindowMode.Windowed : DisplayServer.WindowMode.Fullscreen);
                metrics.Complete(Intent.Fullscreen);
                break;
        }
        if (key is Key.C or Key.O or Key.L or Key.M) SavePreferences();
    }

    private void UsePower(int cell)
    {
        var power = game.Power;
        if (!game.Apply(cell))
        {
            Say(cell < 0 || !game.World.Terrain.Habitable(cell)
                ? T("극지와 바다를 피해 육지를 선택하세요.", "Choose temperate land away from the sea and polar ice.")
                : T("이곳은 이미 사용 중입니다. 다른 땅을 고르세요.", "That ground is occupied. Select another site."), 2.5);
            return;
        }
        if (meadow == null) orbit.Select(Orbit.CellNormal(cell));
        orbit.Pulse(cell, power!.Value);
        orbit.Refresh(game.World);
        cameraUntil = clock + 6;
        Say(power switch
        {
            Blessing.Rain when Ecoregions.At(game.World, cell) == Biome.Alpine =>
                T("고산 지역에 이틀 동안 눈이 내립니다.", "Snow will fall here for two days."),
            Blessing.Rain => T("이곳에 이틀 동안 비가 내립니다.", "Rain will fall for two days."),
            Blessing.Forest => T("새 숲이 뿌리를 내렸습니다.", "A new forest has taken root."),
            _ => T("첫 주민이 마을에 정착했습니다.", "The first settlers have arrived.")
        });
    }

    private void Zoom(float amount)
    {
        metrics.Click(Intent.Zoom);
        if (meadow == null)
        {
            if (orbit.Close && amount > 0)
            {
                var point = orbit.Center;
                if (game.World.Terrain.Habitable(Orbit.CellAt(point))) { orbit.Select(point); Travel(); }
                else Say(T("내려가려면 생활 가능한 육지를 화면 중앙에 두세요.", "Center habitable land to descend."));
            }
            else orbit.Zoom(amount);
        }
        else meadow.Zoom(amount);
        cameraUntil = clock + 8;
        metrics.Complete(Intent.Zoom);
    }

    public override void _Input(InputEvent ev)
    {
        if (closing) return;
        if (survey)
        {
            if (ev is InputEventKey { Pressed: true, Keycode: Key.Escape }) CloseGame();
            return;
        }
        if (arrival.HasValue)
        {
            if (ev is InputEventKey { Pressed: true, Keycode: Key.Escape } or
                InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
            {
                metrics.Click(Intent.Cancel);
                CancelArrival();
                metrics.Complete(Intent.Cancel);
            }
            return;
        }
        if (ev is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (!key.AltPressed && !key.CtrlPressed && !key.MetaPressed) Command(key.PhysicalKeycode == Key.None ? key.Keycode : key.PhysicalKeycode);
            return;
        }
        if (ev is InputEventMagnifyGesture pinch)
        {
            Zoom(Mathf.Log(Mathf.Max(.1f, pinch.Factor)) * 4);
            return;
        }
        if (ev is InputEventMouseMotion motion && pressed is { } from)
        {
            if (!dragged && from.DistanceTo(motion.Position) < 4) return;
            if (!dragged) metrics.Click(Intent.Rotate);
            dragged = true;
            if (meadow != null) meadow.Drag(motion.Relative); else orbit.Drag(motion.Relative);
            cameraUntil = clock + 8;
            return;
        }
        if (ev is not InputEventMouseButton mouse) return;
        if (mouse.Pressed)
        {
            var command = hud.Visible ? hud.At(mouse.Position) : Key.None;
            if (command != Key.None)
            {
                if (command != Key.Unknown && mouse.ButtonIndex == MouseButton.Left) Command(command);
                return;
            }
            if (mouse.ButtonIndex == MouseButton.Right) { Command(Key.Escape); return; }
            if (mouse.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                Zoom((mouse.ButtonIndex == MouseButton.WheelUp ? 1 : -1) * Mathf.Clamp(mouse.Factor, .13f, 1));
                return;
            }
            if (mouse.ButtonIndex != MouseButton.Left) return;
            if (game.Tools) { game.Cancel(); return; }
            if (mouse.DoubleClick && meadow != null && game.Power == null)
            {
                metrics.Click(Intent.Approach);
                var found = meadow.Approach(mouse.Position);
                if (!found) Say(T("가까운 땅을 더블클릭하세요.", "Double-click nearby ground."), 1.7);
                else cameraUntil = clock + 10;
                metrics.Complete(Intent.Approach, found ? Failure.None : Failure.Invalid);
                return;
            }
            if (mouse.DoubleClick && meadow == null && game.Power == null)
            {
                var spot = orbit.Hit(mouse.Position);
                if (spot != Vector3.Zero) { Inspect(spot); Travel(); }
                return;
            }
            pressed = mouse.Position;
            dragged = false;
        }
        else if (mouse.ButtonIndex == MouseButton.Left && pressed != null)
        {
            pressed = null;
            if (dragged) { dragged = false; metrics.Complete(Intent.Rotate); return; }
            var point = meadow != null ? Orbit.CellNormal(meadow.Cell) : orbit.Hit(mouse.Position);
            if (game.Power.HasValue) UsePower(point == Vector3.Zero ? -1 : Orbit.CellAt(point));
            else if (meadow == null) Inspect(point);
            else if (meadow.HitDog(mouse.Position)) Follow();
        }
    }

    public override void _Process(double delta)
    {
        if (closing) return;
        var dt = capture == null ? delta : 1.0 / 60;
        clock += dt;
        if (arrival is { } trip && Engine.GetProcessFrames() >= trip.ReadyFrame)
        {
            arrival = null;
            hud.Arriving(null);
            EnterTerrain(trip.Cell, trip.Intent);
        }
        if (survey) Tour(clock, dt);
        if (!game.Paused) elapsed += Math.Min(.25, dt);
        game.Advance(dt);
        dt = Math.Min(.15, dt);
        var rotate = game.Orbiting && pressed == null && clock > cameraUntil;
        if (meadow == null)
        {
            var p = game.Power.HasValue ? orbit.Hit(GetViewport().GetMousePosition()) : Vector3.Zero;
            hovered = p == Vector3.Zero ? -1 : Orbit.CellAt(p);
            orbit.Update(game.World, dt, elapsed, rotate, hovered, game.Power, hud.Visible);
        }
        else
        {
            var move = Input.GetVector("ui_left", "ui_right", "ui_up", "ui_down");
            if (Input.IsPhysicalKeyPressed(Key.W)) move.Y--;
            if (Input.IsPhysicalKeyPressed(Key.S)) move.Y++;
            if (Input.IsPhysicalKeyPressed(Key.D)) move.X++;
            if (Input.IsPhysicalKeyPressed(Key.A)) move.X--;
            hovered = meadow.Cell;
            var walking = !survey && !arrival.HasValue && !game.Tools && move.LengthSquared() > .01f;
            if (walking && !moving) metrics.Click(Intent.Move);
            if (!walking && moving) metrics.Complete(Intent.Move);
            moving = walking;
            if (walking)
            {
                meadow.Move(move.Normalized(), (float)dt * (Input.IsKeyPressed(Key.Shift) ? 2.4f : 1));
                cameraUntil = clock + 9;
            }
            meadow.Update(game.World, dt, elapsed, game.Paused, rotate, orbit.ShowClouds);
        }
        sounds.Mix(meadow?.Habitat, meadow?.Rain ?? 0, (float)dt);
        hud.ObserveMigration(clock, meadow == null && !pressed.HasValue);
        hud.ShowState(english, meadow != null, orbit.ShowClouds, sounds.Muted, meadow?.Following == true,
            meadow?.Cell ?? orbit.Selected, hovered,
            clock < messageUntil ? notice : "", clock < guideUntil);
        if (capture != null) VerifyFrame();
        if (survey && Engine.GetWriteMoviePath().Length != 0)
            RenderingServer.ForceDraw(false, dt);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && IsInsideTree()) CloseGame();
        if (what == NotificationWMWindowFocusOut)
        {
            pressed = null;
            if (dragged) metrics.Complete(Intent.Rotate);
            dragged = false;
        }
    }

    private void CloseGame(int status = 0)
    {
        if (closing) return;
        closing = true;
        CancelArrival();
        game?.Flush();
        sounds?.Stop();
        // Let the mixer release the last Ogg buffers before the engine tears down its audio thread.
        var tree = GetTree();
        tree.CreateTimer(.15, true, false, true).Timeout += () => tree.Quit(status);
    }

    public override void _ExitTree()
    {
        if (moving) metrics.Complete(Intent.Move);
        sounds?.Stop();
        game?.Flush();
        scratch?.Delete(true);
    }
}
