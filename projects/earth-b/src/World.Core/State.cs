using System.Collections.Generic;

namespace EarthB.Core;

public sealed class Cell
{
    public bool Wet { get; internal set; }
    public int RainUntil { get; internal set; }
    public int WetSince { get; internal set; } = -1;
    public int MatureAt { get; internal set; } = -1;
    public Stage Stage { get; internal set; }
    public int Grain { get; internal set; }
    public int Count { get; internal set; }
    public bool Moist(int tick) => Wet || tick < RainUntil;

    internal void SetGrain(int id, int since)
    {
        Stage = Stage.Grain;
        Grain = id;
        Count = 1;
        WetSince = since;
    }

    internal int Take()
    {
        var id = Grain;
        if (--Count > 0) Grain++;
        else
        {
            Stage = Stage.Empty;
            WetSince = -1;
            Grain = 0;
        }
        return id;
    }
}

public sealed class Resident
{
    public int Id { get; }
    public int Cell { get; internal set; }
    public int Satiety { get; internal set; } = 8;
    public IReadOnlyList<int> Bag { get; }
    internal List<int> Inventory { get; } = new(6);

    internal Resident(int id, int cell)
    {
        Id = id;
        Cell = cell;
        Bag = Inventory.AsReadOnly();
    }

    internal int Take()
    {
        var grain = Inventory[0];
        Inventory.RemoveAt(0);
        return grain;
    }
}
