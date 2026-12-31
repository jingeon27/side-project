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
    private Microscope? microscope;
    private Underwater? dive;
    private ImageTexture? localNoise;
    private (int Cell, Intent Intent, ulong ReadyFrame)? arrival;
    private bool moving, closing;
    private ulong quitAfter, quitFrame;
    private int exitCode;
    private int hovered = -1;
    private double elapsed;
    private Settlement observedEpoch;
    private int observedCamp;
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
        observedEpoch = game.World.Epoch;
        observedCamp = game.World.Camp;
        AddChild(orbit);
        orbit.Update(game.World, 0, 0, false, -1, null);
        var layer = new CanvasLayer();
        AddChild(layer);
        hud = new PlanetHud(game);
        layer.AddChild(hud);
        SetupRoom(layer);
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

    private void Travel(int? destination = null, Intent? started = null)
    {
        EndPointerGesture();
        var leaving = meadow != null && !destination.HasValue;
        var intent = started ?? (destination.HasValue ? Intent.Explore : leaving ? Intent.Planet : Intent.View);
        if (!started.HasValue) metrics.Click(intent);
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

    private void EnterTerrain(int chosen, Intent? intent)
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
            meadow.Build(game.World, chosen, localNoise ??= Meadow.NoiseTexture());
        }
        if (intent.HasValue) FinishTravel(intent.Value);
        else { guideUntil = 0; cameraUntil = clock + 8; }
    }

    private void FinishTravel(Intent intent)
    {
        guideUntil = clock + 7;
        cameraUntil = clock + 8;
        if (intent == Intent.Weather) WeatherArrived();
        metrics.Complete(intent);
    }

    private void CancelArrival()
    {
        if (arrival is not { } trip) return;
        arrival = null;
        hud.Arriving(null);
        metrics.Complete(trip.Intent, Failure.Cancelled);
    }

    private void ObserveDawn()
    {
        var world = game.World;
        var epoch = world.Epoch;
        if (epoch == observedEpoch && world.Camp == observedCamp) return;
        var moved = observedCamp >= 0 && world.Camp >= 0;
        var advanced = epoch > observedEpoch;
        observedEpoch = epoch;
        observedCamp = world.Camp;
        if (survey || world.Villages > 1) return;
        // At high speed a message about a campsite can outlive the campsite itself.
        notice = "";
        if (game.Tools || game.Power.HasValue || !advanced && !moved) return;
        var message = epoch switch
        {
            Settlement.Camp when moved => T("첫 무리가 더 나은 터전을 찾아 옮겨 갔습니다.", "The band moved in search of a better home."),
            Settlement.Camp => T($"첫 무리 {Biosphere.Pioneers}명이 모닥불을 피웠습니다.", $"The first {Biosphere.Pioneers} people have made camp."),
            Settlement.Hamlet => T("먹을거리가 모였습니다. 첫 움막을 짓습니다.", "Food stores are ready. The first huts are going up."),
            Settlement.Farming => T("첫 정착지 주변에 밭이 생겼습니다.", "The first fields have been planted."),
            Settlement.Village => T("첫 정착지가 마을로 자랐습니다.", "The first settlement has grown into a village."),
            _ => ""
        };
        Say(message, 3.6);
    }

    private void VisitMigration()
    {
        var recent = hud.RecentTrip;
        var intent = recent.HasValue ? Intent.Migration : Intent.Origins;
        metrics.Click(intent);
        var destination = recent?.Destination ?? game.World.FocusSite;
        if (destination < 0 || recent.HasValue && game.World.Town[destination] == 0)
        {
            Say(T("아직 사람이 없습니다. 첫 무리가 나타나면 알려 드립니다.", "The first people have yet to arrive."));
            metrics.Complete(intent, Failure.Invalid);
            return;
        }
        game.Cancel();
        if (moving) { metrics.Complete(Intent.Move); moving = false; }
        if (meadow != null) ReturnToOrbit();
        cameraUntil = clock + 15;
        if (recent is { } trip)
        {
            orbit.TraceMigration(trip.Origin, trip.Destination);
            var day = trip.Tick / Biosphere.TicksPerDay + 1;
            Say(T($"{day:N0}일째에 주민 {Biosphere.Migrants}명이 이주한 곳입니다.", $"{Biosphere.Migrants} people settled here on day {day:N0}."), 7.5);
            hud.DismissTrip(clock);
        }
        else
        {
            orbit.FrameSite(destination);
            Say(game.World.Epoch switch
            {
                Settlement.Wilderness => T("첫 무리를 이끌 장소입니다.", "The first band will look here for a home."),
                Settlement.Camp => T("첫 무리가 식량을 모으고 있습니다.", "The first band is gathering food."),
                _ => T("첫 정착지를 지켜봅니다.", "Watching the first settlement.")
            }, 5);
        }
        metrics.Complete(intent);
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
        EndPointerGesture();
        if (game.Power == action) game.Cancel();
        else game.Select(action);
    }

    private void SavePreferences()
    {
        preferences.SetValue("world", "english", english);
        preferences.SetValue("world", "clouds", orbit.ShowClouds);
        preferences.SetValue("world", "muted", sounds.Muted);
        preferences.SetValue("world", "voice", voice.Volume);
        preferences.SetValue("world", "orbit", game.Orbit);
        if (preferences.Save(settingsFile) != Error.Ok)
            Say(T("이번 실행에서만 설정을 유지합니다.", "Settings apply for this session only."));
    }

    private void Follow()
    {
        metrics.Click(Intent.Companion);
        if (meadow == null || !meadow.Follow())
        {
            Say(T("초원의 노루, 사바나의 코끼리, 마을의 개를 찾아보세요.", "Look for deer, elephants or a village dog."));
            metrics.Complete(Intent.Companion, Failure.Invalid);
            return;
        }
        game.Cancel();
        cameraUntil = clock + 12;
        if (meadow.Following) Say(meadow.HasElephants ? T("코끼리 가족을 따라갑니다. Esc로 해제합니다.", "Following elephants. Esc to leave.") :
            meadow.HasDeer ? T("노루를 따라갑니다. 이동하거나 Esc로 놓아주세요.", "Following the deer. Move or press Esc to leave.") :
            T("개를 따라갑니다. 이동하거나 Esc로 놓아주세요.", "Following the dog. Move or press Esc to leave."), 2.4);
        metrics.Complete(Intent.Companion);
    }

    private void TrackResident(int? index = null, bool release = false)
    {
        metrics.Click(Intent.Resident);
        if (release) meadow?.Release();
        else if (meadow == null || !meadow.TrackResident(index))
        {
            Say(T("사람이 사는 곳에서 주민을 선택하세요.", "Select a resident at an inhabited site."));
            metrics.Complete(Intent.Resident, Failure.Invalid);
            return;
        }
        game.Cancel();
        cameraUntil = clock + 12;
        guideUntil = 0;
        metrics.Complete(Intent.Resident);
    }

    private void HabitatView()
    {
        metrics.Click(Intent.Habitat);
        if (meadow == null)
        {
            Say(T("먼저 G로 지상에 내려가세요.", "Descend with G first."));
            metrics.Complete(Intent.Habitat, Failure.Invalid);
            return;
        }
        game.Cancel();
        cameraUntil = clock + 8;
        guideUntil = 0;
        Say(meadow.NextHabitat() switch
        {
            1 => T("물가    F2 다음 서식지", "Shore    F2 Next habitat"),
            2 => T("쓰러진 나무    F2 다음 서식지", "Fallen log    F2 Next habitat"),
            3 => T("나뭇가지    F2 다음 서식지", "Canopy    F2 Next habitat"),
            4 => T("꽃밭    F2 다음 서식지", "Wildflowers    F2 Next habitat"),
            5 => T("회색늑대    F2 주변 풍경", "Grey wolf    F2 Landscape"),
            _ => T("주변 풍경", "Landscape")
        }, 2);
        metrics.Complete(Intent.Habitat);
    }

    // A release belongs to the view where the press started. In particular, never
    // convert a pending underwater tap into a blessing on the land below it.
    private void EndPointerGesture()
    {
        pressed = null;
        if (dragged) metrics.Complete(Intent.Rotate);
        dragged = false;
    }

    private void CloseSample()
    {
        if (dive == null) return;
        EndPointerGesture();
        if (microscope != null)
        {
            microscope.Visible = false;
            microscope.QueueFree();
            microscope = null;
        }
        dive.Visible = false;
        dive.QueueFree();
        dive = null;
        if (meadow == null) { orbit.Visible = true; orbit.Activate(); }
        else { meadow.Visible = true; meadow.Activate(); }
        cameraUntil = clock + 6;
    }

    private void OpenWater(int cell)
    {
        EndPointerGesture();
        if (dive != null)
        {
            dive.Visible = false;
            dive.QueueFree();
        }
        dive = new Underwater();
        AddChild(dive);
        dive.Build(game.World, cell, localNoise ??= Meadow.NoiseTexture());
    }

    private void ExploreWater(bool downstream)
    {
        if (dive == null) return;
        var action = downstream ? Intent.Downstream : Intent.Waters;
        metrics.Click(action);
        // The tour cycles through the Amazon, Okinawa and the East Sea. Following
        // runoff instead stays in this basin and uses the simulation's own outlet.
        var cell = downstream ? Biosphere.Downstream(dive.Cell) : dive.Reef ? 2415 : dive.Marine ? 4013 : 2925;
        if (cell < 0)
        {
            Say(dive.Marine ? T("바다에 도착했습니다.", "The water has reached the ocean.") :
                T("물이 모이는 분지입니다.", "Water collects in this basin."));
            metrics.Complete(action, Failure.Invalid);
            return;
        }
        OpenWater(cell);
        metrics.Complete(action);
    }

    private void ToggleSample(bool back = false)
    {
        EndPointerGesture();
        var intent = back && microscope != null ? Intent.Microscope :
            back || microscope != null ? Intent.Surface : dive != null ? Intent.Microscope : Intent.Dive;
        metrics.Click(intent);
        if (intent == Intent.Surface) CloseSample();
        else if (microscope != null)
        {
            microscope.Visible = false;
            microscope.QueueFree();
            microscope = null;
            dive!.Visible = true;
            dive.Activate();
        }
        else if (dive != null)
        {
            dive.Visible = false;
            microscope = new Microscope();
            AddChild(microscope);
            microscope.Build(game.World, dive.Cell, localNoise!);
        }
        else
        {
            var cell = meadow?.Cell ?? (orbit.Selected >= 0 ? orbit.Selected : Orbit.CellAt(orbit.Center));
            if (game.World.Terrain.HeightAt(cell) > 0 && !game.World.Terrain.Habitable(cell))
            {
                Say(T("바다나 생물이 사는 육지를 선택하세요.", "Choose ocean or habitable land."));
                metrics.Complete(intent, Failure.Invalid);
                return;
            }
            game.Cancel();
            if (meadow != null) meadow.Visible = false;
            orbit.Visible = false;
            OpenWater(cell);
        }
        metrics.Complete(intent);
    }

    private void DecideRestart(Key key)
    {
        if (key == Key.Escape) { game.FinishRestart(false); return; }
        if (key is not (Key.Enter or Key.KpEnter)) return;
        if (!game.FinishRestart(true))
        {
            Say(T("이전 지구를 보관할 수 없어 현재 지구를 유지합니다.", "Couldn't archive this Earth. Your current world is unchanged."), 5);
            return;
        }
        BindEarth(game, 0);
        Say(T("이전 지구를 보관하고 인류 이전부터 시작합니다.", "Previous Earth archived. A new wilderness awaits."), 4);
    }

    private void Command(Key key)
    {
        if (game.ConfirmingRestart) { DecideRestart(key); return; }
        notice = "";
        if (key is Key.K or Key.T or Key.Escape or Key.Tab or Key.R or Key.F or Key.V
            or Key.B or Key.G or Key.X or Key.N or Key.H or Key.J or Key.P or Key.Z or Key.F2 or Key.E or Key.O
            or Key.W or Key.A or Key.S or Key.D or Key.Left or Key.Right or Key.Up or Key.Down)
        {
            var cancel = observing && key == Key.Escape;
            StopObservation();
            if (cancel) return;
        }
        if (dive != null)
        {
            if (key is Key.E or Key.Escape) { ToggleSample(key == Key.Escape); return; }
            if (key is Key.N or Key.F2)
            {
                if (microscope == null) ExploreWater(key == Key.F2);
                return;
            }
            if (key is Key.K or Key.Tab or Key.T or Key.G or Key.X or Key.N or Key.R or Key.F or Key.V or Key.B or Key.J or Key.H or Key.U or Key.P or Key.Z or Key.F2)
                CloseSample();
        }
        if (key == Key.K) { OpenRoom(); return; }
        if (game.Shared && RoomCommand(key)) return;
        if (key is Key.Tab or Key.R or Key.F or Key.V or Key.Escape or Key.J) hud.Visible = true;
        switch (key)
        {
            case Key.Escape:
                if (game.Tools || game.Power != null) game.Cancel();
                else if (meadow?.FollowingResident == true) TrackResident(release: true);
                else if (meadow?.Following == true) Follow();
                else if (meadow != null) Travel();
                else if (orbit.Selected >= 0) Inspect(Vector3.Zero);
                else if (DisplayServer.WindowGetMode() == DisplayServer.WindowMode.Fullscreen) Command(Key.F11);
                break;
            case Key.B:
                EndPointerGesture();
                hud.Visible = true;
                game.RequestRestart();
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
            case Key.X: VisitWeather(); break;
            case Key.N:
                Travel(Ecoregions.Next(game.World, meadow?.Cell ?? (orbit.Selected >= 0 ? orbit.Selected : Home)));
                break;
            case Key.H: History(); break;
            case Key.J: VisitMigration(); break;
            case Key.P: Follow(); break;
            case Key.U: EndPointerGesture(); game.Cancel(); ToggleObservation(); break;
            case Key.Z: TrackResident(); break;
            case Key.E: ToggleSample(); break;
            case Key.F2: HabitatView(); break;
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
        if (game.Shared && power.HasValue) { SharedPower(power.Value, cell); return; }
        if (!game.Apply(cell))
        {
            Say(cell < 0 || !game.World.Terrain.Habitable(cell)
                ? T("극지와 바다를 피해 육지를 선택하세요.", "Choose temperate land away from the sea and polar ice.")
                : power == Blessing.Village && game.World.Town[cell] == 0
                    ? T("다른 터전이 필요하거나 이주할 주민이 부족합니다.", "Choose a new site when enough people can leave.")
                    : T("이곳은 이미 사용 중입니다. 다른 땅을 고르세요.", "That ground is occupied. Select another site."), 2.5);
            return;
        }
        ShowPower(cell, power!.Value);
    }

    private void ShowPower(int cell, Blessing power)
    {
        if (meadow == null) orbit.Select(Orbit.CellNormal(cell));
        orbit.Pulse(cell, power);
        orbit.Refresh(game.World);
        cameraUntil = clock + 6;
        Say(power switch
        {
            Blessing.Rain when game.World.WeatherAt(cell).Temperature <= 0 =>
                T("눈이 내립니다. 이틀 안에 기온이 오르면 비로 바뀝니다.", "Snow begins. It can turn to rain over the next two days."),
            Blessing.Rain => T("비가 내립니다. 이틀 안에 기온이 낮아지면 눈으로 바뀝니다.",
                "Rain begins. It can turn to snow over the next two days."),
            Blessing.Forest => T("새 숲이 뿌리를 내렸습니다.", "A new forest has taken root."),
            _ when game.World.Villages == 0 => T("첫 무리를 이쪽으로 이끕니다. 정착하려면 물과 식량이 필요합니다.", "The band will look here for water and food."),
            _ => T("주민 15명이 이곳으로 이주했습니다.", "15 people moved here from another village.")
        });
    }

    private void Zoom(float amount)
    {
        StopObservation();
        metrics.Click(Intent.Zoom);
        if (microscope != null) microscope.Zoom(amount);
        else if (dive != null) dive.Zoom(amount);
        else if (meadow == null)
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
        // A real key press must not change the clock or camera of an automated capture.
        if (capture != null) return;
        var opened = roomPanel.Visible;
        HandleInput(ev);
        if (opened != roomPanel.Visible) GetViewport().SetInputAsHandled();
    }

    private void HandleInput(InputEvent ev)
    {
        if (closing) return;
        if (ev is InputEventKey { Pressed: false } release && (release.PhysicalKeycode == Key.Q || release.Keycode == Key.Q)) EndTalk();
        if (roomPanel.Visible)
        {
            if (ev is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) CancelRoom();
            return;
        }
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
        if (game.ConfirmingRestart)
        {
            if (ev is InputEventMouseButton { Pressed: true } button)
            {
                if (button.ButtonIndex == MouseButton.Right) DecideRestart(Key.Escape);
                else if (button.ButtonIndex == MouseButton.Left) DecideRestart(hud.At(button.Position));
            }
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
            StopObservation();
            if (microscope != null) microscope.Drag(motion.Relative);
            else if (dive != null) dive.Drag(motion.Relative);
            else if (meadow != null) meadow.Drag(motion.Relative); else orbit.Drag(motion.Relative);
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
            StopObservation();
            if (game.Tools) { game.Cancel(); return; }
            if (dive != null) { pressed = mouse.Position; dragged = false; return; }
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
            if (microscope != null)
            {
                metrics.Click(Intent.Specimen);
                microscope.Pick(mouse.Position);
                metrics.Complete(Intent.Specimen);
                return;
            }
            if (dive != null) return;
            var point = meadow != null ? Orbit.CellNormal(meadow.Cell) : orbit.Hit(mouse.Position);
            if (game.Power.HasValue) UsePower(point == Vector3.Zero ? -1 : Orbit.CellAt(point));
            else if (meadow == null) Inspect(point);
            else if (meadow.HitAnimal(mouse.Position)) Follow();
            else
            {
                var index = meadow.PickResident(mouse.Position);
                if (index >= 0) TrackResident(index);
            }
        }
    }

    public override void _Process(double delta)
    {
        if (closing)
        {
            // Godot queues decoder release on the mixer thread. A long terrain build can
            // consume a frame timer in one update, so wait for both real time and idle frames.
            if (Engine.GetProcessFrames() >= quitFrame && Time.GetTicksMsec() >= quitAfter)
                GetTree().Quit(exitCode);
            return;
        }
        var dt = capture == null ? delta : checkCamera ? .1 : 1.0 / 60;
        clock += dt;
        PollRoom();
        PollVoice();
        if (arrival is { } trip && Engine.GetProcessFrames() >= trip.ReadyFrame)
        {
            arrival = null;
            hud.Arriving(null);
            EnterTerrain(trip.Cell, trip.Intent);
        }
        if (survey) Tour(clock, dt);
        if (closing) return;
        if (game.Shared)
        {
            var target = game.World.Tick * .25;
            if (game.Paused || reconnecting || Math.Abs(elapsed - target) > 3) elapsed = target;
            else elapsed = Math.Min(target + .25 * game.Speed, elapsed + dt * game.Speed);
        }
        else if (!game.Paused) elapsed += Math.Min(.25, dt);
        game.Advance(dt);
        ObserveDawn();
        dt = Math.Min(.15, dt);
        if (observing) Direct((float)dt);
        var rotate = !observing && !roomPanel.Visible && !reconnecting && game.Orbiting && pressed == null && clock > cameraUntil;
        if (microscope != null)
        {
            microscope.Update(game.World, (float)dt, game.Paused || reconnecting);
            hovered = microscope.Cell;
        }
        else if (dive != null)
        {
            dive.Update(game.World, (float)dt, game.Paused || reconnecting);
            hovered = dive.Cell;
        }
        else if (meadow == null)
        {
            var p = game.Power.HasValue ? orbit.Hit(GetViewport().GetMousePosition()) : Vector3.Zero;
            hovered = p == Vector3.Zero ? -1 : Orbit.CellAt(p);
            orbit.Update(game.World, dt, elapsed, rotate, hovered, game.Power, hud.Visible, game.Speed);
        }
        else
        {
            var move = Input.GetVector("ui_left", "ui_right", "ui_up", "ui_down");
            if (Input.IsPhysicalKeyPressed(Key.W)) move.Y--;
            if (Input.IsPhysicalKeyPressed(Key.S)) move.Y++;
            if (Input.IsPhysicalKeyPressed(Key.D)) move.X++;
            if (Input.IsPhysicalKeyPressed(Key.A)) move.X--;
            hovered = meadow.Cell;
            var walking = !roomPanel.Visible && capture == null && !survey && !game.ConfirmingRestart && !arrival.HasValue && !game.Tools && move.LengthSquared() > .01f;
            if (walking && !moving) metrics.Click(Intent.Move);
            if (!walking && moving) metrics.Complete(Intent.Move);
            moving = walking;
            if (walking)
            {
                StopObservation();
                meadow.Move(move.Normalized(), (float)dt * (Input.IsKeyPressed(Key.Shift) ? 2.4f : 1));
                cameraUntil = clock + 9;
            }
            meadow.Update(game.World, dt, elapsed, game.Paused || reconnecting, rotate, orbit.ShowClouds);
        }
        sounds.Mix(dive == null ? meadow : null, game.World, (float)elapsed, (float)dt, ConversationActive(), dive != null);
        hud.ObserveMigration(clock, meadow == null && dive == null && !observing && !pressed.HasValue);
        hud.ObserveLife(dive, microscope, observing, meadow?.Activity(english) ?? "");
        hud.ShowState(english, meadow != null, orbit.ShowClouds, sounds.Muted, meadow?.Following == true,
            meadow?.Cell ?? (game.Tools && orbit.Selected < 0 ? Orbit.CellAt(orbit.Center) : orbit.Selected), hovered,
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
            EndTalk();
            EndPointerGesture();
        }
    }

    private void CloseGame(int status = 0)
    {
        if (closing) return;
        closing = true;
        EndTalk();
        voice?.Clear();
        client?.Dispose();
        solo?.Flush();
        StopObservation();
        CloseSample();
        CancelArrival();
        if (game?.ConfirmingRestart == true) game.FinishRestart(false);
        game?.Flush();
        sounds?.Stop();
        exitCode = status;
        quitFrame = Engine.GetProcessFrames() + 6;
        quitAfter = Time.GetTicksMsec() + 250;
    }

    public override void _ExitTree()
    {
        client?.Dispose();
        second?.Dispose();
        voice?.Shutdown();
        solo?.Flush();
        if (moving) metrics.Complete(Intent.Move);
        sounds?.Stop();
        game?.Flush();
        scratch?.Delete(true);
    }
}
