using System;
using System.Collections.Generic;
using System.Linq;
using EarthB.Core;

namespace EarthB.Session;

public readonly struct CellView
{
    public bool Wet { get; }
    public int RainUntil { get; }
    public Stage Stage { get; }
    public int Grain { get; }
    public int Count { get; }

    internal CellView(Cell cell, int tick)
    {
        Wet = cell.Moist(tick);
        RainUntil = cell.RainUntil;
        Stage = cell.Stage;
        Grain = cell.Grain;
        Count = cell.Count;
    }
}

public readonly struct PersonView
{
    public int Id { get; }
    public int Cell { get; }
    public int Satiety { get; }
    public int Carried => Bag.Count;
    public IReadOnlyList<int> Bag { get; }
    public int HungerTicks { get; }
    public int LastMeal { get; }

    internal PersonView(Resident person, int hunger, int lastMeal)
    {
        Id = person.Id;
        Cell = person.Cell;
        Satiety = person.Satiety;
        Bag = Array.AsReadOnly(person.Bag.ToArray());
        HungerTicks = hunger;
        LastMeal = lastMeal;
    }
}

// Frame t is the instant before inputs at t. Events and actions are the outcome of tick t - 1.
public sealed class Frame
{
    public int Tick { get; }
    public int Size { get; }
    public int Food { get; }
    public IReadOnlyList<CellView> Cells { get; }
    public IReadOnlyList<PersonView> People { get; }
    public IReadOnlyList<Decision> Actions { get; }
    public IReadOnlyList<Fact> Events { get; }

    internal Frame(World world, int[] hunger, int[] meals, TickResult? last)
    {
        Tick = world.Tick;
        Size = world.Size;
        Food = world.Food;
        var cells = new CellView[world.Cells.Count];
        for (var i = 0; i < cells.Length; i++) cells[i] = new CellView(world.Cells[i], Tick);
        Cells = Array.AsReadOnly(cells);
        var people = new PersonView[world.People.Count];
        for (var i = 0; i < people.Length; i++) people[i] = new PersonView(world.People[i], hunger[i], meals[i]);
        People = Array.AsReadOnly(people);
        Actions = Array.AsReadOnly(last?.Actions ?? Array.Empty<Decision>());
        Events = Array.AsReadOnly(last?.Events.ToArray() ?? Array.Empty<Fact>());
    }

    internal bool Matches(Frame other)
    {
        if (Tick != other.Tick || Food != other.Food || !Events.SequenceEqual(other.Events)
            || !Actions.SequenceEqual(other.Actions) || !Cells.SequenceEqual(other.Cells)) return false;
        foreach (var person in People)
        {
            var copy = other.People[person.Id];
            if (person.Cell != copy.Cell || person.Satiety != copy.Satiety || person.HungerTicks != copy.HungerTicks
                || person.LastMeal != copy.LastMeal || !person.Bag.SequenceEqual(copy.Bag)) return false;
        }
        return true;
    }
}
