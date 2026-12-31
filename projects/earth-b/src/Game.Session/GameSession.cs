using System;
using System.Collections.Generic;

namespace EarthB.Session;

public sealed partial class GameSession
{
    private readonly List<History> branches = new();
    private readonly Dictionary<string, History> commands = new(StringComparer.Ordinal);
    private int? cursor;

    public Guid WorldId { get; }
    public int Seed { get; }
    public int Population { get; }
    public IReadOnlyList<History> Branches { get; }
    public History Original => branches[0];
    public bool Recovered { get; private set; }

    // UI state is preserved in the slot, never in the simulation or the comparison fingerprint.
    public bool Prepared { get; set; }
    public int SelectedId { get; set; }
    public int FocusPerson { get; set; }
    public int CursorTick { get => cursor ?? branches[SelectedId].Tick; set => cursor = value; }

    public GameSession(int seed, int population = 100, bool clustered = false) : this(Guid.NewGuid(), seed, population)
    {
        branches.Add(new History(this, 0, null, 0, null, null, new Simulation(seed, population, clustered), 0));
    }

    private GameSession(Guid worldId, int seed, int population)
    {
        if (population is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(population));
        WorldId = worldId;
        Seed = seed;
        Population = population;
        Branches = branches.AsReadOnly();
    }

    public History Fork(int parentId, int tick, int? rainCell = null, string? commandId = null, int? expectedGrain = null)
    {
        if ((uint)parentId >= branches.Count) throw new ArgumentOutOfRangeException(nameof(parentId));
        if (!rainCell.HasValue && expectedGrain.HasValue)
            throw new ArgumentException("A grain target requires rain.", nameof(expectedGrain));
        if (commandId != null && (string.IsNullOrWhiteSpace(commandId) || commandId.Length > 128))
            throw new ArgumentException("Invalid command ID.", nameof(commandId));
        if (commandId != null && commands.TryGetValue(commandId, out var prior))
        {
            if (!prior.SameRequest(parentId, tick, rainCell, expectedGrain))
                throw new InvalidOperationException("This command ID belongs to another request.");
            return prior;
        }

        var rain = rainCell.HasValue ? new Rain(tick, rainCell.Value, expectedGrain) : null;
        var id = commandId ?? (rain != null ? Guid.NewGuid().ToString("N") : null);
        var branch = branches[parentId].Fork(tick, id, rain);
        branches.Add(branch);
        if (id != null) commands.Add(id, branch);
        return branch;
    }
}
