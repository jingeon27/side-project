using System;
using System.Collections.Generic;
using System.Linq;

namespace EarthB.Core;

public sealed partial class World
{
    public const string Version = "soil-v1";
    public int Seed { get; }
    public int Episode { get; }
    public Mode Mode { get; }
    public bool Growth { get; }
    public int Delay { get; }
    public int Size { get; }
    public int Tick { get; private set; }
    public int Harvests { get; private set; }
    public int Consumed { get; private set; }
    public int Food => initial + 2 * Harvests - Consumed;
    public IReadOnlyList<Cell> Cells { get; }
    public IReadOnlyList<Resident> People { get; }
    private readonly Cell[] cells;
    private readonly Resident[] people;
    private readonly int initial;
    private readonly int[,] neighbors;
    private readonly List<Fact> rain = new();
    private int nextId = 1;
    private readonly List<int>?[] requests;
    private readonly List<int> contested = new();
    private readonly Observation[] observations;
    private readonly Act[] actions;
    private readonly bool[] accepted;

    public World(int seed, int population = 100, int episode = 0, Mode mode = Mode.Research,
        bool growth = true, int delay = 12) : this(seed, population, episode, mode, growth, delay, false)
    {
        var positions = Enumerable.Range(0, cells.Length).ToArray();
        for (var i = positions.Length - 1; i > 0; i--)
        {
            var j = (int)(Draw.At(seed, episode, 0, i, 1) % (i + 1));
            (positions[i], positions[j]) = (positions[j], positions[i]);
        }
        var wetCount = (int)Math.Round(positions.Length * 0.35);
        for (var i = 0; i < wetCount; i++) cells[positions[i]].Wet = true;
        foreach (var person in people)
            person.Cell = (int)(Draw.At(seed, episode, 0, person.Id, 2) % cells.Length);
        for (var i = 0; i < population * 2; i++) cells[positions[wetCount + i]].SetGrain(nextId++, -1);
    }

    private World(int seed, int population, int episode, Mode mode, bool growth, int delay, bool fixture)
    {
        if (population < 1 || population > 100) throw new ArgumentOutOfRangeException(nameof(population));
        if (delay is not (3 or 6 or 12) || mode == Mode.Game && delay != 12)
            throw new ArgumentOutOfRangeException(nameof(delay));
        if (mode is not (Mode.Research or Mode.Game)) throw new ArgumentOutOfRangeException(nameof(mode));
        Seed = seed;
        Episode = episode;
        Mode = mode;
        Delay = delay;
        Growth = growth;
        Size = population == 1 ? 4 : population <= 10 ? 10 : 32;
        cells = new Cell[Size * Size];
        neighbors = new int[cells.Length, 4];
        for (var i = 0; i < cells.Length; i++)
        {
            cells[i] = new Cell();
            neighbors[i, 0] = (i + cells.Length - Size) % cells.Length;
            neighbors[i, 1] = (i + Size) % cells.Length;
            neighbors[i, 2] = i % Size == 0 ? i + Size - 1 : i - 1;
            neighbors[i, 3] = i % Size == Size - 1 ? i + 1 - Size : i + 1;
        }
        people = new Resident[population];
        for (var i = 0; i < population; i++)
        {
            people[i] = new Resident(i, 0);
            for (var j = 0; j < 4; j++) people[i].Inventory.Add(nextId++);
        }
        initial = population * (fixture ? 4 : 6);
        Cells = Array.AsReadOnly(cells);
        People = Array.AsReadOnly(people);
        requests = new List<int>?[cells.Length];
        observations = new Observation[population];
        actions = new Act[population];
        accepted = new bool[population];
    }

    public static World CreateClustered(int seed, int population = 100)
    {
        var world = new World(seed, population, mode: Mode.Game);
        foreach (var person in world.people) person.Cell = world.people[0].Cell;
        return world;
    }

    public static World Fixture(bool wet, bool growth = true, int population = 1, Mode mode = Mode.Research)
    {
        var world = new World(1, population, 0, mode, growth, 12, true);
        world.cells[0].Wet = wet;
        return world;
    }

    public void ApplyRain(int cell)
    {
        if (Mode != Mode.Game) throw new InvalidOperationException("Research worlds reject interventions.");
        if ((uint)cell >= cells.Length) throw new ArgumentOutOfRangeException(nameof(cell));
        if (cells[cell].RainUntil == Tick + 4) return;
        cells[cell].RainUntil = Tick + 4;
        rain.Add(new Fact(Tick, EventKind.Rain, -1, cell, 0));
    }

    private void Grow(List<Fact> events)
    {
        if (!Growth) return;
        for (var i = 0; i < cells.Length; i++)
        {
            var cell = cells[i];
            if (cell.Stage == Stage.Grain)
            {
                // WetSince is the beginning of the first complete wet interval, not a dry drop date.
                if (cell.WetSince >= 0 && Tick - cell.WetSince >= 2)
                {
                    cell.Stage = Stage.Sprout;
                    cell.MatureAt = Tick + Delay - 2;
                    cell.WetSince = -1;
                    events.Add(new Fact(Tick, EventKind.Sprout, -1, i, cell.Grain));
                }
                else if (!cell.Moist(Tick)) cell.WetSince = -1;
                else if (cell.WetSince < 0) cell.WetSince = Tick;
            }
            else if (cell.Stage == Stage.Sprout && cell.MatureAt == Tick)
            {
                events.Add(new Fact(Tick, EventKind.Mature, -1, i, cell.Grain, nextId));
                cell.Stage = Stage.Ripe;
                cell.MatureAt = -1;
                cell.Count = 3;
                cell.Grain = nextId;
                nextId += 3;
                Harvests++;
            }
        }
    }

    public TickResult Step(Func<int, Observation, Act> choose, bool reverse = false)
    {
        var events = new List<Fact>(rain);
        rain.Clear();
        Grow(events);
        for (var id = 0; id < people.Length; id++)
        {
            var index = reverse ? people.Length - 1 - id : id;
            var person = people[index];
            var observation = Observe(person);
            var action = choose(index, observation);
            if ((uint)action > (uint)Act.Wait) throw new ArgumentOutOfRangeException(nameof(choose));
            actions[index] = action;
            observations[index] = observation;
            accepted[index] = observation.Allows(action);
            if (!accepted[index] || action is not (Act.Pick or Act.Drop)) continue;
            accepted[index] = false;
            var group = requests[person.Cell] ??= new List<int>();
            if (group.Count == 0) contested.Add(person.Cell);
            group.Add(index);
        }

        // Allocate against the pre-action stock. Commit in cell and priority order to fix FIFO identities.
        contested.Sort();
        foreach (var cellId in contested)
        {
            var group = requests[cellId]!;
            var cell = cells[cellId];
            if (group.Count > 1)
            {
                group.Sort((a, b) =>
                {
                    var result = Draw.At(Seed, Episode, Tick, a, 3, cellId)
                        .CompareTo(Draw.At(Seed, Episode, Tick, b, 3, cellId));
                    return result == 0 ? a.CompareTo(b) : result;
                });
            }
            var limit = Math.Min(group.Count, cell.Stage == Stage.Empty ? 1 : cell.Count);
            for (var k = 0; k < limit; k++)
            {
                var id = group[k];
                accepted[id] = true;
                if (actions[id] == Act.Pick)
                {
                    var grain = cell.Take();
                    people[id].Inventory.Add(grain);
                    events.Add(new Fact(Tick, EventKind.Pick, id, cellId, grain));
                }
                else
                {
                    var grain = people[id].Take();
                    cell.SetGrain(grain, cell.Moist(Tick) ? Tick : -1);
                    events.Add(new Fact(Tick, EventKind.Drop, id, cellId, grain));
                }
            }
            group.Clear();
        }
        contested.Clear();
        var results = new Decision[people.Length];
        foreach (var person in people)
        {
            var id = person.Id;
            var start = person.Cell;
            var action = actions[id];
            var restored = 0;
            if (action <= Act.Right) person.Cell = neighbors[start, (int)action];
            if (accepted[id] && action == Act.Eat)
            {
                events.Add(new Fact(Tick, EventKind.Eat, id, start, person.Take()));
                restored = 4;
                Consumed++;
            }
            person.Satiety = Math.Max(0, person.Satiety + restored - 1);
            var reward = restored / 4f - (person.Satiety == 0 ? 0.25f : 0f) - (action == Act.Wait ? 0f : 0.01f);
            results[id] = new Decision(id, start, person.Cell, observations[id], action, accepted[id],
                person.Satiety, person.Inventory.Count, reward);
        }
        return new TickResult(Tick++, results, events);
    }

    public void CheckLedger()
    {
        var ids = new HashSet<int>();
        void CheckId(int id)
        {
            if (id <= 0 || id >= nextId || !ids.Add(id)) throw new InvalidOperationException("Grain ID conflict.");
        }
        foreach (var person in people)
        {
            if ((uint)person.Cell >= cells.Length || person.Satiety is < 0 or > 8 || person.Bag.Count > 6)
                throw new InvalidOperationException("Invalid resident state.");
            foreach (var grain in person.Bag) CheckId(grain);
        }
        foreach (var cell in cells)
        {
            var valid = cell.Stage switch
            {
                Stage.Empty => cell.Count == 0 && cell.Grain == 0,
                Stage.Grain => cell.Count == 1,
                Stage.Sprout => cell.Count == 1 && cell.MatureAt >= Tick,
                Stage.Ripe => cell.Count is >= 1 and <= 3,
                _ => false
            };
            if (!valid) throw new InvalidOperationException("Invalid crop state.");
            for (var i = 0; i < cell.Count; i++) CheckId(cell.Grain + i);
        }
        if (ids.Count != Food || nextId != initial + 3 * Harvests + 1)
            throw new InvalidOperationException("Food ledger mismatch.");
    }
}
