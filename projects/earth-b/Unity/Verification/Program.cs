using System.Text.Json;
using EarthB.Viewer;
using EarthB.Presentation;
using EarthB.Game;
using EarthB.Session;

var jsonOptions = new JsonSerializerOptions { IncludeFields = true };
ReplayData Read(string path)
{
    var value = JsonSerializer.Deserialize<ReplayData>(ReplayData.ReadFile(path), jsonOptions);
    if (value == null) throw new InvalidDataException("Empty replay.");
    value.Validate();
    return value;
}

void Require(bool valid, string label)
{
    if (!valid) throw new InvalidDataException(label);
}

void Reject(Action attempt, string label)
{
    try { attempt(); }
    catch (InvalidDataException) { return; }
    throw new InvalidDataException(label);
}

void Check(ReplayData data)
{
    var timeline = new ReplayIndex(data);
    var terrain = new Landscape();
    foreach (var frame in data.frames)
    {
        terrain.Render(frame, data.size, 0, -1, false, null);
        Require(terrain.Pixels.Length == 4 * terrain.Side * terrain.Side, "Map dimensions");
    }
    Require(timeline.Markers.All(x => x >= -1 && x < data.frames.Length), "Event times");
    var complete = data.frames;
    data.frames = complete[..^1];
    Reject(data.Validate, "Truncated replay accepted");
    data.frames = complete;
    var last = data.frames[^1];
    var original = last.tick;
    last.tick = -9;
    Reject(data.Validate, "Missing tick accepted");
    last.tick = original;
    var position = last.people[0].cell;
    last.people[0].cell = data.size * data.size;
    Reject(data.Validate, "Impossible position accepted");
    last.people[0].cell = position;
    data.Validate();
    Console.WriteLine($"OK {data.condition} seed={data.seed} episode={data.episode} " +
        $"people={data.population} ticks={data.frames.Length - 1} markers={string.Join(',', timeline.Markers)}");
}

if (args is ["check", _, ..])
{
    var first = Read(args[1]);
    Check(first);
    foreach (var path in args.Skip(2))
    {
        var second = Read(path);
        Check(second);
        Require(first.Comparable(second), "Replay conditions differ");
        second.seed++;
        Require(!first.Comparable(second), "Mismatched seed accepted");
    }
    return;
}

if (args is ["prepare"])
{
    var assets = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../Assets"));
    var plugins = Directory.CreateDirectory(Path.Combine(assets, "Plugins"));
    foreach (var name in new[] { "World.Core.dll", "Learning.dll", "Game.Session.dll", "Game.Presentation.dll" })
        File.Copy(Path.Combine(AppContext.BaseDirectory, name), Path.Combine(plugins.FullName, name), true);
    var streaming = Directory.CreateDirectory(Path.Combine(assets, "StreamingAssets"));
    var atlas = Path.GetFullPath(Path.Combine(assets, "../../Planet/Atlas"));
    foreach (var name in PlanetGrid.Textures)
        File.Copy(Path.Combine(atlas, name), Path.Combine(streaming.FullName, name), true);

    var globe = new Biosphere();
    for (var i = 0; i < Biosphere.Width * Biosphere.Height; i++)
    {
        var (longitude, latitude) = PlanetGrid.Center(i);
        var h = PlanetGrid.Relief(PlanetTerrain.Elevation(longitude, latitude));
        var r = PlanetGrid.Radius + h;
        var (x, y, z) = PlanetGrid.Direction(longitude, latitude);
        Require(PlanetGrid.Pick(x * r, y * r, z * r) == i, "Cannot pick cell " + i);
        Require((h > 0) == (globe.Terrain.HeightAt(i) > 0), "Incorrect shoreline");
    }
    Require(globe.Terrain.Habitable(PlanetGrid.Home) && globe.Population == 0 && globe.Villages == 0
        && !globe.Farms.Any(p => p), "The planet must begin before settlement");
    for (var i = 0; i < 100; i++) globe.Step();
    Require(globe.Camp >= 0 && globe.Villages == 0 && !globe.Farms.Any(p => p), "Missing foragers");
    for (var i = 0; i < 600; i++) globe.Step();
    Require(globe.Villages > 0 && globe.Farms.Any(p => p), "No autonomous settlement");
    Console.WriteLine($"Planet grid OK: {PlanetGrid.Columns} × {PlanetGrid.Rows}, all cell centers matched.");
    var baseline = Path.Combine(streaming.FullName, "earth-parity.txt");
    File.WriteAllLines(baseline, Parity.Run());
    Parity.Verify(baseline);
    var scratch = Directory.CreateTempSubdirectory("earth-b-ui-");
    try { CheckHistorySwitch(scratch.FullName); }
    finally { scratch.Delete(true); }
    Console.WriteLine("Prepared Unity plug-ins and 100 .NET reference ticks. Unity player verification still required.");
    return;
}

throw new ArgumentException("prepare | check <replay.json> [comparison.json]");

void CheckHistorySwitch(string folder)
{
    var modes = new PlayModes(folder, new Metrics());
    Require(!modes.InHistory && modes.History == null, "History should only start on H");
    modes.AdvancePlanet(.5);
    modes.Planet.Select(Blessing.Rain);
    modes.OpenHistory();
    modes.AdvancePlanet(3);
    var planet = Path.Combine(folder, "planet.eb");
    Require(modes.InHistory && modes.Planet.World.Tick == 2 && modes.Planet.Power == null &&
        new PlanetSlot(planet).Open().Tick == 2, "H must save and suspend the planet");
    var board = modes.History;
    var before = board.Original.Fingerprint();
    var options = board.Choices().Take(2).ToArray();
    Require(options.Length == 2 && board.Tick == 45, "Missing tutorial options");
    var terrain = new Landscape();
    foreach (var drop in options)
    {
        var branchCount = board.Session.Branches.Count;
        board.Choose(drop);
        board.Preview();
        board.Cancel();
        Require(board.Tick == 45 && board.Session.Branches.Count == branchCount,
            "Cancel changed history");
        board.Preview();
        board.Confirm();
        board.Comparison(true);
        Require(board.Tick == 58 && board.From == 45 && board.To == 100, "Comparison window and ripe frame");
        Require(board.Current.Cells[drop.Cell].Stage == EarthB.Core.Stage.Ripe, "Opening frame missed the crop");
        var result = board.Measure(false);
        Require(board.Measure(true).SproutTick < 0 && result.SproutTick == 47 && result.MatureTick == 57,
            "Incorrect rain timing");
        Require((drop.Person == result.Picker) == (drop.Grain == options[0].Grain), "Picker identity");
        board.Seek(46);
        Require(board.Measure(false).PickTick == result.PickTick, "Scrubbing changed the comparison period");
        Require(board.Project().wet.Contains(drop.Cell) && !board.Project(true).wet.Contains(drop.Cell), "Rain location");
        var map = board.Project();
        terrain.Render(map, board.Current.Size, board.Person, board.Target, false, null, true);
        Require(terrain.CellAt(16, 16) == map.people[board.Person].cell, "Followed cell");
        Console.WriteLine($"Grain {drop.Grain} drop={drop.Person} pickup={result.Picker} sprout={result.SproutTick} mature={result.MatureTick}");
        board.Select(0, board.Active.ForkTick);
    }
    Require(board.Original.Fingerprint() == before, "The original was changed");
    var slot = modes.HistoryPath;
    board.Select(1, 73);
    board.Focus(options[0].Person);
    board.Session.Save(slot);
    board.Select(2, 98);
    board.Session.Save(slot);
    var loaded = new HistoryBoard(GameSession.Load(slot));
    Require(loaded.Tick == 98 && loaded.Active.Id == 2 && loaded.Grain == options[1].Grain, "Restore selection");
    File.WriteAllText(slot, "interrupted");
    var recovery = new HistoryBoard(GameSession.Load(slot));
    Require(recovery.Session.Recovered && recovery.Tick == 73 && recovery.Active.Id == 1 &&
        recovery.Grain == options[0].Grain && recovery.Original.Fingerprint() == before, "Recover selection");
    modes.Install(recovery.Session);
    var restored = modes.History;
    var savedHistory = File.ReadAllBytes(slot);
    modes.OpenPlanet();
    modes.AdvancePlanet(.5);
    modes.OpenHistory();
    Require(ReferenceEquals(modes.History, restored) && restored.Tick == 73 && restored.Active.Id == 1 &&
        restored.Original.Fingerprint() == before, "Reopening H replaced the recovered branch");
    Require(new PlanetSlot(planet).Open().Tick == 4 && savedHistory.SequenceEqual(File.ReadAllBytes(slot)),
        "Planet and history autosaves must be independent");
    Console.WriteLine("Mode switch OK: independent clocks, original, branches, backup and planet save.");
}
