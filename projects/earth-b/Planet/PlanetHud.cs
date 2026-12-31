using EarthB.Presentation;
using EarthB.Session;
using Godot;

namespace EarthB.Planet;

// The world stays interactive. Only the open guide and the labels with shortcuts consume clicks.
internal partial class PlanetHud : Control
{
    private static readonly Color Paper = new("fffdf3"), Quiet = new("d1dee4"), Mint = new("98f2d6"),
        Gold = new("ffdc9c"), Border = new("d9eee550"), Shade = new("020b13a0");
    private readonly SystemFont sans = new() { FontNames = ["Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "Arial"] };
    private readonly SystemFont bold = new() { FontNames = ["Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "Arial"], FontWeight = 700 };
    private readonly List<(Rect2 Rect, Key Code)> actions = new();
    private PlanetRun run;
    private Biosphere? displayed;
    private (int Count, bool IsHost, bool Connected) room;
    private bool english, ground, clouds, instructions, muted, following;
    private int selected, target;
    private int sampleCell = -1;
    private bool magnified, reef;
    private Microscope.Species? subject;
    private string activity = "";
    private bool observing;

    internal void ObserveLife(Underwater? dive, Microscope? scope, bool automatic, string task)
    {
        if (sampleCell == (dive?.Cell ?? -1) && magnified == (scope != null) && subject == scope?.Selected &&
            activity == task && observing == automatic) return;
        sampleCell = dive?.Cell ?? -1;
        reef = dive?.Reef ?? false;
        magnified = scope != null;
        subject = scope?.Selected;
        activity = task;
        observing = automatic;
        QueueRedraw();
    }
    private string notice = "";
    private string? arriving;

    public void Arriving(string? place)
    {
        arriving = place;
        QueueRedraw();
    }

    private Key hover;
    private int announcedAt;
    private double bannerUntil, nextAnnouncement;
    private bool showingTrip;
    internal (int Tick, int Origin, int Destination)? RecentTrip { get; private set; }
    private (bool, bool, bool, bool, bool, Blessing?, int, int, PlanetStorage, Vector2) last;
    private string T(string ko, string en) => english ? en : ko;
    private float Edge => Size.X - 395;
    private readonly GradientTexture2D veil = new()
    {
        Width = 256,
        Height = 1,
        FillFrom = Vector2.Zero,
        FillTo = Vector2.Right,
        Gradient = new Gradient
        {
            Offsets = [0, .32f, .53f, 1],
            Colors = [new Color("03121e00"), new Color("03121eb0"), new Color("03121eef"), new Color("061826fa")]
        }
    };

    public PlanetHud(PlanetRun game)
    {
        run = game;
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
    }

    internal void Bind(PlanetRun game)
    {
        run = game;
        room = default;
        selected = target = -1;
        arriving = null;
        notice = "";
        hover = Key.None;
        actions.Clear();
        BeginWorld();
    }

    internal void SetRoom(int count, bool isHost, bool connected)
    {
        if (room == (count, isHost, connected)) return;
        room = (count, isHost, connected);
        QueueRedraw();
    }

    // Hold the displayed destination steady for a click even when the game runs at 16x.
    // The camera stays with the player until they explicitly choose the new settlement.
    public void ObserveMigration(double now, bool inOrbit)
    {
        var trip = run.World.LastMigration;
        var previous = RecentTrip;
        if (trip == null || previous is { } old && run.World.Town[old.Destination] == 0)
        {
            RecentTrip = null;
            bannerUntil = 0;
        }
        if (now >= bannerUntil) RecentTrip = trip;
        var canShow = inOrbit && Visible && run.Power == null && !run.Tools;
        if (canShow && now >= nextAnnouncement && RecentTrip is { } found && found.Tick != announcedAt)
        {
            announcedAt = found.Tick;
            bannerUntil = now + 8;
            nextAnnouncement = now + 50;
        }
        var visible = RecentTrip != null && (run.Tools || canShow && now < bannerUntil);
        if (visible != showingTrip || visible && previous != RecentTrip) QueueRedraw();
        showingTrip = visible;
    }

    public void BeginWorld()
    {
        RecentTrip = null;
        announcedAt = 0;
        nextAnnouncement = bannerUntil = 0;
        showingTrip = false;
        QueueRedraw();
    }

    public void DismissTrip(double now)
    {
        announcedAt = run.World.LastMigration?.Tick ?? 0;
        nextAnnouncement = now + 50;
        bannerUntil = 0;
    }

    public Key At(Vector2 p)
    {
        foreach (var action in actions)
            if (action.Rect.HasPoint(p)) return action.Code;
        return run.Tools && p.X >= Edge - 14 ? Key.Unknown : Key.None;
    }

    public void ShowState(bool en, bool meadow, bool weather, bool silence, bool tracking, int cell, int over, string message, bool hint)
    {
        var next = At(GetLocalMousePosition());
        var state = (run.Tools, run.Paused, run.Orbit, Visible, run.ConfirmingRestart, run.Power, run.Speed, run.World.Tick, run.Storage, Size);
        var aimed = run.Power.HasValue ? over : -1;
        // Multiplayer interventions can change local weather even while the clock is paused.
        if (displayed == run.World && state == last && selected == cell && english == en && ground == meadow && clouds == weather &&
            silence == muted && tracking == following && message == notice && hint == instructions && hover == next && aimed == target) return;
        displayed = run.World;
        last = state;
        english = en;
        selected = cell;
        target = aimed;
        ground = meadow;
        clouds = weather;
        muted = silence;
        following = tracking;
        notice = message;
        instructions = hint;
        hover = next;
        QueueRedraw();
    }

    private void Text(float x, float y, string value, int size = 16, Color? ink = null, bool heavy = false, float center = 0)
    {
        var font = heavy ? bold : sans;
        var pen = new Vector2(Mathf.Round(x), Mathf.Round(y));
        var align = center > 0 ? HorizontalAlignment.Center : HorizontalAlignment.Left;
        var width = center > 0 ? center : -1;
        if (ground || !run.Tools || x < Edge)
        {
            DrawString(font, pen + new Vector2(0, 2), value, align, width, size, Shade);
            DrawStringOutline(font, pen, value, align, width, size, 3, new Color("03112042"));
        }
        DrawString(font, pen, value, align, width, size, ink ?? Paper);
    }

    private void Command(Key key, float x, float y, float width, string label, string binding, bool active = false)
    {
        var tint = key == hover ? Gold : active ? Mint : Paper;
        actions.Add((new Rect2(x - 5, y - 27, width + 8, 39), key));
        Text(x, y, label, 17, tint, true);
        var keyWidth = bold.GetStringSize(binding, fontSize: 15).X;
        Text(x + width - keyWidth, y, binding, 15, hover == key ? Paper : Gold, true);
        if (hover == key)
            DrawLine(new Vector2(x, y + 8), new Vector2(x + width, y + 8), Gold, 1);
    }

    private string RoomLabel()
    {
        if (!run.Shared) return T("함께하기", "Multiplayer");
        if (!room.Connected) return T("재연결 중", "Reconnecting");
        return room.IsHost
            ? T($"함께 {room.Count}명 · 방장", $"{room.Count} online · Host")
            : T($"함께 {room.Count}명 · 참여자", $"{room.Count} online · Guest");
    }

    private void ToolPanel()
    {
        DrawTextureRect(veil, new Rect2(Edge - 300, 0, Size.X - Edge + 300, Size.Y), false);
        var x = Edge;
        var y = Mathf.Max(0, (Size.Y - 810) * .5f);
        Text(x, y + 68, T("창조 도구", "Creator tools"), 27, Paper, true);
        Command(Key.Tab, x + 248, y + 65, 102, T("닫기", "Close"), "Tab");
        var w = run.World;
        Text(x, y + 108, T($"인구 {w.Population:N0}명     마을 {w.Villages:N0}곳     숲 {w.Trees:N0}곳",
            $"{w.Population:N0} people     {w.Villages:N0} towns     {w.Trees:N0} woods"), 16, Mint, true);
        Section(y + 138, T("자연과 정착", "Land & life"));
        Command(Key.R, x, y + 209, 350, T("이틀 동안 비나 눈 내리기", "Bring rain or snow for two days"), "R");
        Command(Key.F, x, y + 251, 350, T("주변까지 숲 가꾸기", "Grow a forest"), "F");
        Command(Key.V, x, y + 293, 350, w.Villages == 0 ? T("첫 무리 이끌기", "Guide the first band") :
            T("주민 15명 이주시키기", "Relocate 15 people"), "V");
        Section(y + 320, T("시간", "Time"));
        if (run.Shared)
            Command(Key.T, x + 185, y + 350, 165, T("동료에게 이동", "Visit a player"), "T");
        else
            Command(Key.B, x + 185, y + 350, 165, T("새 지구 시작", "New Earth"), "B");
        if (run.Shared && (!room.IsHost || !room.Connected))
        {
            var playback = run.Paused ? T("일시 정지", "Paused") : T("진행 중", "Playing");
            Text(x, y + 391, $"{playback}     {run.Speed}×", 17, Mint, true);
            Text(x, y + 435, room.Connected
                ? T("방장만 시간을 조절할 수 있습니다.", "Only the host can control time.")
                : T("서버에 다시 연결하고 있습니다.", "Reconnecting to the server…"), 16, Quiet);
        }
        else
        {
            Command(Key.Space, x, y + 391, 350, run.Paused ? T("계속하기", "Resume") : T("일시 정지", "Pause"), "Space");
            Command(Key.Key1, x, y + 435, 89, "1×", "1", run.Speed == 1);
            Command(Key.Key2, x + 130, y + 435, 89, "4×", "2", run.Speed == 4);
            Command(Key.Key3, x + 260, y + 435, 90, "16×", "3", run.Speed == 16);
        }
        Section(y + 463, T("관찰과 기록", "View & history"));
        Command(Key.G, x, y + 532, 169, ground ? T("지구로 돌아가기", "Return to orbit") : T("지상 내려가기", "Descend"), "G");
        Command(Key.E, x + 202, y + 532, 148, T("물속 생태계", "Aquatic life"), "E");
        Command(Key.U, x + 202, y + 573, 148, T("자동 관찰", "Auto camera"), "U");
        Command(Key.O, x, y + 573, 169, run.Orbit ? T("자동 회전 끄기", "Stop orbiting") : T("자동 회전 켜기", "Start orbiting"), "O");
        Command(Key.C, x, y + 614, 169, clouds ? T("구름 숨기기", "Hide clouds") : T("구름 보이기", "Show clouds"), "C");
        Command(Key.X, x + 202, y + 614, 148, T("날씨 탐방", "Weather tour"), "X");
        Command(Key.N, x, y + 655, 169, T("다음 생태계", "Next biome"), "N");
        Command(Key.H, x + 202, y + 655, 148, T("역사와 연구", "History"), "H");
        Command(Key.F11, x, y + 696, 191, T("전체 화면", "Fullscreen"), "F11");
        Command(Key.L, x + 238, y + 696, 112, T("English", "한국어"), "L");
        Command(Key.M, x, y + 737, 169, muted ? T("환경음 켜기", "Unmute") : T("환경음 끄기", "Mute"), "M");
        if (ground && selected >= 0)
        {
            var level = w.CultureAt(selected);
            var deer = level == Settlement.Wilderness && Ecoregions.At(w, selected) is Biome.Meadow or Biome.Boreal;
            var elephant = level == Settlement.Wilderness && Ecoregions.AfricanSavanna(w, selected);
            if (elephant || deer || level >= Settlement.Farming)
                Command(Key.P, x + 202, y + 737, 148, following && activity.Length == 0 ? T("추적 해제", "Stop tracking") :
                    elephant ? T("코끼리 따라가기", "Elephants") : deer ? T("노루 따라가기", "Follow deer") : T("개 따라가기", "Follow dog"), "P");
        }
        Text(x, y + 782, T("I  화면 숨김    Esc  뒤로", "I  Hide HUD    Esc  Back"), 15, Quiet);
        Command(Key.K, x + 185, y + 782, 165, RoomLabel(), "K", run.Shared && room.Connected);
    }

    private void Section(float y, string title)
    {
        DrawLine(new Vector2(Edge, y), new Vector2(Edge + 350, y), Border);
        Text(Edge, y + 30, title, 15, Quiet);
    }

    private string SkyName(SkyKind kind) => kind switch
    {
        SkyKind.Cloudy => T("흐림", "Cloudy"),
        SkyKind.Fog => T("안개", "Fog"),
        SkyKind.Rain => T("비", "Rain"),
        SkyKind.Storm => T("뇌우", "Thunderstorm"),
        SkyKind.Snow => T("눈", "Snow"),
        SkyKind.Blizzard => T("눈보라", "Blizzard"),
        SkyKind.Dust => T("먼지바람", "Blowing dust"),
        _ => T("맑음", "Clear")
    };

    private string Wind(WeatherState sky)
    {
        var speed = MathF.Sqrt(sky.WindX * sky.WindX + sky.WindZ * sky.WindZ);
        if (speed < .5f) return T($"고요  {speed:0.0} m/s", $"Calm  {speed:0.0} m/s");
        // Meteorological direction names the wind's origin. +X is east, +Z is south.
        var octant = (int)MathF.Round(MathF.Atan2(-sky.WindX, sky.WindZ) * 4 / MathF.PI) & 7;
        var from = octant switch
        {
            0 => T("북풍", "N"), 1 => T("북동풍", "NE"),
            2 => T("동풍", "E"), 3 => T("남동풍", "SE"),
            4 => T("남풍", "S"), 5 => T("남서풍", "SW"),
            6 => T("서풍", "W"), _ => T("북서풍", "NW")
        };
        return $"{from}  {speed:0.0} m/s";
    }

    private void Location()
    {
        var w = run.World;
        var h = Size.Y;
        if (selected < 0 || run.Power.HasValue) return;
        var location = Orbit.Coordinates(Orbit.CellNormal(selected));
        var lat = $"{Math.Abs(location.Y):0.0}°{(location.Y >= 0 ? "N" : "S")}";
        var lon = $"{Math.Abs(location.X):0.0}°{(location.X >= 0 ? "E" : "W")}";
        var place = selected == Earth.Home ? T("한반도", "Korea")
            : w.Terrain.HeightAt(selected) <= 0 ? T("바다", "Ocean")
            : location.Y < -66.5f ? T("남극 빙원", "Antarctic ice")
            : location.Y > 66.5f ? T("북극권", "Arctic")
            : Ecoregions.Name(Ecoregions.At(w, selected), english);
        var sky = w.WeatherAt(selected);
        Text(38, h - 65, place, 21, Paper, true);
        Text(56 + bold.GetStringSize(place, fontSize: 21).X, h - 65,
            $"{SkyName(sky.Kind)}    {sky.Temperature:0.0} °C", 18, Mint, true);
        var status = ground && !run.Tools
            ? activity.Length > 0 ? activity + (observing ? "" : T("    Z 다음 주민", "    Z Next resident")) : following ? T("따라가는 중       Esc 해제", "Tracking       Esc to leave") : w.PeopleAt(selected) > 0 ? T($"주민 {w.PeopleAt(selected):N0}명", $"Population {w.PeopleAt(selected):N0}")
                : T($"수분 {w.Moisture[selected]}%    숲 {w.Forest[selected]}%", $"Moisture {w.Moisture[selected]}%    Forest {w.Forest[selected]}%")
            : $"{lat}   {lon}     {PlanetTerrain.Elevation(location.X, location.Y):N0} m";
        Text(38, h - 37, status, 16, Paper, true);
        if (!run.Tools) return;
        var line = h - 108;
        if (w.Terrain.Habitable(selected))
        {
            Text(38, h - 108, T($"주민 {w.PeopleAt(selected):N0}명    수분 {w.Moisture[selected]}%    수목 {w.Forest[selected]}%",
                $"People {w.PeopleAt(selected):N0}    Moisture {w.Moisture[selected]}%    Trees {w.Forest[selected]}%"), 16, Mint, true);
            line -= 28;
        }
        Text(38, line, T($"구름 {sky.Cover * 100:0}%    강수 강도 {sky.Precipitation * 100:0}%    적설 {sky.SnowPack * 100:0}%",
            $"Cloud {sky.Cover * 100:0}%    Precipitation {sky.Precipitation * 100:0}%    Snowpack {sky.SnowPack * 100:0}%"), 16, Paper, true);
        Text(38, line - 28, $"{Wind(sky)}     {T("기압", "Pressure")}  {sky.Pressure:0} hPa", 16, Paper, true);
    }

    private string PowerHint(Blessing power)
    {
        if (target < 0) return T("지구에서 육지를 가리키세요", "Point at land on Earth");
        if (!run.World.Terrain.Habitable(target)) return T("바다와 극지, 높은 산을 피해 주세요", "Choose lower land away from the sea and polar ice");
        if (!run.World.CanApply(power, target) && power == Blessing.Village)
            return run.World.Villages == 0 ? T("이미 무리가 향하는 곳입니다", "The band is already heading here") :
                T("주민 35명 이상인 마을과 빈터가 필요합니다", "Choose open land once a village has 35 people");
        if (!run.World.CanApply(power, target))
            return run.World.Town[target] > 0 ? T("마을이 있습니다. 다른 땅을 고르세요", "A town already stands here") :
                run.World.Farms[target] ? T("농경지는 그대로 둡니다", "This land is cultivated") : T("숲이 무성합니다", "This forest is fully grown");
        if (power == Blessing.Rain)
        {
            var temperature = run.World.WeatherAt(target).Temperature;
            var action = temperature <= 0 ? T("클릭해 눈 내리기", "Click for snow") : T("클릭해 비 내리기", "Click for rain");
            return $"{temperature:0.0} °C     {action}";
        }
        return power switch
        {
            Blessing.Forest => T("클릭해 주변까지 숲 가꾸기", "Click to grow a forest"),
            _ when run.World.Villages == 0 => T("클릭해 첫 무리가 향할 곳 정하기", "Click to guide the first band here"),
            _ => T("클릭해 주민 15명 이주시키기", "Click to relocate 15 people")
        };
    }

    private void SamplePanel()
    {
        var w = Size.X;
        var h = Size.Y;
        // Keep pale specimens and shafts of sunlight clear of the labels.
        for (var i = 0; i < 36; i++)
        {
            var a = .76f * Mathf.Pow(1 - i / 36f, 1.42f);
            DrawRect(new Rect2(0, i * 4, w, 4), new Color(.003f, .04f, .066f, a));
            DrawRect(new Rect2(0, h - (i + 1) * 7, w, 7), new Color(.003f, .039f, .062f, a));
        }
        var web = run.World.EcologyAt(sampleCell);
        var sea = run.World.Terrain.HeightAt(sampleCell) <= 0;
        var title = sea ? T("바닷물", "Seawater") : Hydrography.Freshwater(sampleCell) > 0
            ? T("강과 호수", "Rivers and lakes") : T("물웅덩이", "Pool");
        var state = run.Paused ? T("일시 정지", "Paused") : $"{run.Speed}×";
        var habitat = magnified ? T("현미경", "Microscope") : reef ? T("산호초", "Coral reef") :
            sea ? T("해조 숲", "Kelp forest") : T("수중 관찰", "Underwater");
        Text(38, 54, $"{title}     {habitat}     {state}", 20, Paper, true);
        Command(Key.E, w - 178, 54, 138, magnified ? T("관찰 마치기", "Leave view") : T("현미경", "Microscope"), "E");
        Command(Key.Escape, w - 178, 96, 138, magnified ? T("물속으로", "Underwater") : T("수면 위로", "Surface"), "Esc");
        if (run.Storage is PlanetStorage.Unavailable or PlanetStorage.Conflict or PlanetStorage.Retry)
            Text(0, 54, run.Storage == PlanetStorage.Retry ? T("저장 재시도 대기 중", "Save pending") :
                T("저장이 중단되었습니다.", "Saving stopped."), 17, Gold, true, w);
        if (!magnified)
        {
            Command(Key.N, w - 178, 138, 138, T("다음 수역", "Next waters"), "N");
            var outlet = Biosphere.Downstream(sampleCell);
            if (outlet >= 0) Command(Key.F2, w - 178, 180, 138, T("하류 따라가기", "Downstream"), "F2");
            var position = Orbit.Coordinates(Orbit.CellNormal(sampleCell));
            var latitude = $"{Math.Abs(position.Y):0.0}°{(position.Y >= 0 ? "N" : "S")}";
            var longitude = $"{Math.Abs(position.X):0.0}°{(position.X >= 0 ? "E" : "W")}";
            Text(38, 87, $"{latitude}    {longitude}", 16, Quiet, true);
            var process = notice.Length > 0 ? notice :
                web.Oxygen < 34 ? T("산소 부족으로 물고기가 줄어듭니다.", "Low oxygen limits the fish population.") :
                web.Bacteria > 56 ? T("미생물이 유기물을 분해하며 산소를 소비합니다.", "Decomposers use oxygen as they recycle organic matter.") :
                sea ? T("플랑크톤은 어류의 먹이가 됩니다.", "Fish feed on plankton.") :
                outlet >= 0 ? T("비가 오면 유기물과 양분이 하류로 흘러갑니다.", "Rain carries organic matter and nutrients downstream.") :
                T("이곳에 모인 유기물이 분해되며 양분으로 돌아갑니다.", "Decaying matter releases nutrients in this basin.");
            Text(38, h - 73, process, 18, Paper, true);
            Text(38, h - 40, T($"생태 지수    어류 {web.Fish}    산소 {web.Oxygen}    유기물 {web.Litter}    세균 {web.Bacteria}",
                $"Index    Fish {web.Fish}    Oxygen {web.Oxygen}    Organic matter {web.Litter}    Bacteria {web.Bacteria}"), 16, Mint, true);
            return;
        }
        var focus = subject switch
        {
            Microscope.Species.Bacteria => T("세균이 유기물을 분해하면 양분이 돌아오고 산소가 줄어듭니다.",
                "Bacteria break down organic matter, releasing nutrients and using oxygen."),
            Microscope.Species.Alga => T("식물성 플랑크톤은 빛과 양분으로 자라며 산소를 만듭니다.",
                "Phytoplankton use light and nutrients to grow and release oxygen."),
            Microscope.Species.Grazer => T("동물성 플랑크톤이 미세조류를 먹고 물고기의 먹이가 됩니다.",
                "Zooplankton graze on algae and feed the fish."),
            Microscope.Species.Detritus => T("생물의 잔해에 분해자가 모입니다.", "Decomposers gather on dead matter."),
            _ => T("생물 클릭해 추적    드래그 회전    휠 확대", "Click to follow    Drag to rotate    Scroll to zoom")
        };
        Text(0, h - 121, notice.Length == 0 ? focus : notice, 18, notice.Length == 0 ? Paper : Gold, true, w);
        Text(0, h - 75, T($"유기물  {web.Litter}      세균  {web.Bacteria}      양분  {web.Nutrients}      산소  {web.Oxygen}",
            $"Organic matter  {web.Litter}      Bacteria  {web.Bacteria}      Nutrients  {web.Nutrients}      Oxygen  {web.Oxygen}"), 16, Quiet, true, w);
        Text(0, h - 42, T($"식물성 플랑크톤  {web.Algae}      동물성 플랑크톤  {web.Plankton}      어류  {web.Fish}       생태 지수 0~100",
            $"Phytoplankton  {web.Algae}      Zooplankton  {web.Plankton}      Fish  {web.Fish}       Index 0–100"), 16, Mint, true, w);
    }

    public override void _Draw()
    {
        actions.Clear();
        var w = Size.X;
        var h = Size.Y;
        if (sampleCell >= 0) { SamplePanel(); return; }
        if (run.ConfirmingRestart)
        {
            DrawRect(new Rect2(0, 0, w, h), new Color("03111cd2"));
            var middle = h * .5f;
            Text(0, middle - 55, T("인류 이전부터 시작할까요?", "Start again before humans?"), 30, Paper, true, w);
            Text(0, middle - 10, T("지금까지의 지구를 별도 파일로 보관한 뒤 새 지구를 엽니다.",
                "Your current Earth will be archived before a new world opens."), 18, Quiet, false, w);
            Command(Key.Escape, w * .5f - 199, middle + 61, 130, T("돌아가기", "Go back"), "Esc");
            Command(Key.Enter, w * .5f + 12, middle + 61, 188, T("보관하고 시작", "Archive & start"), "Enter", true);
            return;
        }
        if (arriving != null)
        {
            DrawRect(new Rect2(Vector2.Zero, Size), new Color("020e1a68"));
            Text(0, h - 86, arriving, 26, Paper, true, w);
            Text(0, h - 49, T("지형과 식생을 불러오는 중", "Preparing terrain and vegetation"), 16, Paper, false, w);
            return;
        }
        if (ground)
        {
            var depth = run.Tools ? 246f : 132f;
            for (var i = 0; i < 44; i++)
            {
                var opacity = .62f * Mathf.Pow(1 - i / 44f, 2);
                DrawRect(new Rect2(0, i * 3, w, 3), new Color(.01f, .04f, .068f, opacity));
                DrawRect(new Rect2(0, h - (i + 1) * depth / 44, w, depth / 44), new Color(.01f, .042f, .068f, opacity));
            }
        }
        var day = run.World.Tick / Biosphere.TicksPerDay + 1;
        var state = run.Paused ? T("일시 정지", "Paused") : run.Speed == 1 ? "" : $"{run.Speed}×";
        var world = run.World;
        var era = world.Epoch switch
        {
            Settlement.Wilderness => T("인류 이전", "Before humans"),
            Settlement.Camp => T("수렵과 채집", "Hunting and gathering"),
            Settlement.Hamlet => T("첫 정착", "First settlement"),
            Settlement.Farming => T("농경의 시작", "Early farming"),
            _ => T("마을의 시대", "Village life")
        };
        Text(38, 53, T($"{day:N0}일째     {era}     {state}", $"Day {day:N0}     {era}     {state}"), 17, run.Paused ? Gold : Paper, true);
        if (showingTrip && RecentTrip is { } trip)
        {
            var biome = Ecoregions.Name(Ecoregions.At(run.World, trip.Destination), english);
            var label = T($"새 마을  ·  {biome}", $"New village  ·  {biome}");
            var width = bold.GetStringSize(label, fontSize: 17).X + 38;
            Command(Key.J, 38, 91, width, label, "J", true);
        }
        else if (RecentTrip == null && world.FocusSite >= 0 && !run.Power.HasValue &&
            (run.Tools || world.FocusSite != selected && (world.Villages < 2 || instructions)))
        {
            var text = world.Epoch switch
            {
                Settlement.Wilderness => T("무리가 향할 곳", "Chosen site"),
                Settlement.Camp => T("첫 야영지 찾기", "Find the first camp"),
                _ => T("정착지 찾기", "Find a settlement")
            };
            Command(Key.J, 38, 91, bold.GetStringSize(text, fontSize: 17).X + 38, text, "J", true);
        }
        if (run.Tools && world.Villages == 0)
        {
            var description = world.Camp < 0
                ? T($"첫 무리의 서식 여건    {world.WildProgress}%", $"Habitat readiness    {world.WildProgress}%")
                : T($"첫 무리  {Biosphere.Pioneers}명    식량 비축  {world.CampProgress}%", $"First band    {Biosphere.Pioneers} people    Food stores    {world.CampProgress}%");
            Text(38, 132, description, 16, Quiet, true);
        }
        if (run.Tools && selected >= 0 && (world.Terrain.Habitable(selected) || world.Terrain.HeightAt(selected) <= 0))
        {
            var web = world.EcologyAt(selected);
            var land = world.Terrain.Habitable(selected);
            var north = selected / Biosphere.Width < Biosphere.Height / 2;
            var season = (world.Tick / Biosphere.TicksPerDay + (north ? 9 : 45)) % 72 / 18;
            var label = season switch
            {
                0 => T("여름", "Summer"), 1 => T("가을", "Autumn"), 2 => T("겨울", "Winter"), _ => T("봄", "Spring")
            };
            Text(38, 189, T($"생태 지수 0~100    {label}", $"Ecosystem index 0–100    {label}"), 17, Gold, true);
            if (land)
            {
                Text(38, 225, T($"풀  {web.Grass}     꽃  {web.Flowers}     수분 곤충  {web.Pollinators}     초식동물  {web.Grazers}     포식자  {web.Predators}",
                    $"Grass  {web.Grass}     Flowers  {web.Flowers}     Pollinators  {web.Pollinators}     Grazers  {web.Grazers}     Predators  {web.Predators}"), 16, Paper, true);
            }
            var y = land ? 258 : 225;
            Text(38, y, T($"유기물  {web.Litter}     세균  {web.Bacteria}     양분  {web.Nutrients}     산소  {web.Oxygen}",
                $"Organic matter  {web.Litter}     Bacteria  {web.Bacteria}     Nutrients  {web.Nutrients}     Oxygen  {web.Oxygen}"), 16, Paper, true);
            Text(38, y + 33, T($"식물성 플랑크톤  {web.Algae}     동물성 플랑크톤  {web.Plankton}     어류  {web.Fish}",
                $"Phytoplankton  {web.Algae}     Zooplankton  {web.Plankton}     Fish  {web.Fish}"), 16, Mint, true);
            if (ground)
            {
                Command(Key.F2, 38, y + 82, 173, T("서식지 둘러보기", "Visit habitats"), "F2");
                if (world.PeopleAt(selected) > 0) Command(Key.Z, 260, y + 82, 169, T("주민 따라가기", "Follow resident"), "Z");
            }
        }
        Location();
        if (run.Tools) ToolPanel();
        else
        {
            Command(Key.Tab, w - 159, 53, 119, T("창조 도구", "Tools"), "Tab");
            if (run.Shared || instructions && !run.Power.HasValue)
            {
                var label = RoomLabel();
                var width = Mathf.Max(119, bold.GetStringSize(label, fontSize: 17).X + 34);
                Command(Key.K, w - 40 - width, 95, width, label, "K", run.Shared && room.Connected);
            }
            if (observing) Command(Key.U, w - 207, h - 41, 167, T("자동 관찰 마치기", "Stop camera"), "U", true);
            else if (run.Power.HasValue) Command(Key.Escape, w - 144, h - 41, 104, T("취소", "Cancel"), "Esc");
            else if (selected < 0 || ground || run.World.Terrain.Habitable(selected))
                Command(Key.G, w - 203, h - 41, 163, ground ? T("지구로 돌아가기", "Back to Earth") :
                    selected < 0 ? T("한반도 내려가기", "Visit Korea") : T("지상 내려가기", "Descend"), "G");
        }
        var hint = notice;
        if (run.Power is { } power && hint.Length == 0) hint = PowerHint(power);
        if (run.Storage is PlanetStorage.Unavailable or PlanetStorage.Conflict or PlanetStorage.Retry)
            hint = run.Storage == PlanetStorage.Retry ? T("저장 재시도 대기 중", "Save pending") : T("저장이 중단되었습니다. 기존 파일을 보존합니다.", "Saving stopped. The existing file is safe.");
        if (hint.Length > 0)
        {
            var available = run.Tools ? w - 410 : w;
            var left = (available - bold.GetStringSize(hint, fontSize: 17).X) / 2;
            var separate = selected >= 0 && !run.Power.HasValue && left < 355;
            Text(0, h - (separate ? run.Tools ? 210 : 108 : 40), hint, 17, Gold, true, available);
        }
        else if (instructions && !run.Tools && !observing)
            Text(0, h - 40, ground ? T("WASD 이동    F2 서식지    E 물속 생태계    N 다음 생태계", "WASD move    F2 Habitats    E Aquatic life    N Next biome") :
                T("드래그 회전     휠 확대     더블클릭 지상 보기     U 자동 관찰", "Drag to orbit     Scroll to zoom     Double-click to descend     U Auto camera"), 15, Paper, true, w);
    }
}
