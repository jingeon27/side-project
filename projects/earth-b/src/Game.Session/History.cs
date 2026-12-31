using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using EarthB.Core;

namespace EarthB.Session;

internal sealed class Rain(int tick, int cell, int? expectedGrain)
{
    public int Tick { get; } = tick;
    public int Cell { get; } = cell;
    public int? ExpectedGrain { get; } = expectedGrain;

    public void Check(CellView target)
    {
        if (ExpectedGrain.HasValue && (target.Stage != Stage.Grain || ExpectedGrain != target.Grain))
            throw new InvalidOperationException("The selected grain is no longer here.");
    }
}

public sealed partial class History
{
    public const int Interval = 32;
    public const int Window = 256;
    private readonly GameSession game;
    private readonly Simulation state;
    private readonly Rain? rain;
    private readonly Dictionary<int, Frame> frames = new();
    private readonly SortedDictionary<int, byte[]> snapshots = new();
    private readonly HashSet<int> anchors = new();
    private readonly HashSet<int> bookmarks = new();

    public int Id { get; }
    public int ParentId { get; }
    public int ForkTick { get; }
    public int RestoredFrom { get; }
    public int Tick => state.Tick;
    public int OldestTick { get; private set; }
    public int? RainCell => rain?.Cell;
    public int? RainTick => rain?.Tick;
    public string? CommandId { get; }
    public Frame Current => frames[Tick];
    public IReadOnlyList<int> Bookmarks => bookmarks.OrderBy(t => t).ToArray();

    internal History(GameSession game, int id, History? parent, int forkTick, string? commandId, Rain? own,
        Simulation state, int restoredFrom)
    {
        this.game = game;
        this.state = state;
        Id = id;
        ParentId = parent?.Id ?? -1;
        ForkTick = forkTick;
        RestoredFrom = restoredFrom;
        CommandId = commandId;
        var inherited = parent?.rain?.Tick < forkTick ? parent.rain : null;
        if (own != null && inherited != null) throw new InvalidOperationException("Rain already used in this history.");
        rain = own ?? inherited;
        OldestTick = Tick;
        frames.Add(Tick, state.View());
        snapshots.Add(Tick, state.Snapshot());
    }

    public Frame At(int tick)
    {
        if ((tick >= OldestTick || Reserved(tick)) && frames.TryGetValue(tick, out var frame)) return frame;
        throw new ArgumentOutOfRangeException(nameof(tick), "This tick is outside the restore window.");
    }

    public Frame Step()
    {
        state.Step(rain);
        frames.Add(Tick, state.View());
        if (Tick % Interval == 0) snapshots[Tick] = state.Snapshot();
        if (Tick - OldestTick > Window)
        {
            if (!Reserved(OldestTick)) frames.Remove(OldestTick);
            OldestTick++;
            if (snapshots.ContainsKey(OldestTick)) PruneCheckpoints();
        }
        return Current;
    }

    public Frame AdvanceTo(int tick)
    {
        if (tick < Tick) throw new ArgumentOutOfRangeException(nameof(tick), "Use At to read the past.");
        while (Tick < tick) Step();
        return Current;
    }

    private bool Reserved(int tick) => anchors.Contains(tick) || bookmarks.Contains(tick);
    private int Nearest(int tick) => snapshots.Keys.Last(t => t <= tick);

    private void PruneCheckpoints()
    {
        var floor = Nearest(OldestTick);
        foreach (var tick in snapshots.Keys.Where(t => t < floor && !Reserved(t)).ToArray()) snapshots.Remove(tick);
    }

    private Simulation Restore(int tick, out int from)
    {
        var reference = At(tick);
        from = Nearest(tick);
        var restored = new Simulation(snapshots[from], game.Seed, game.Population);
        while (restored.Tick < tick) restored.Step(rain);
        if (!reference.Matches(restored.View())) throw new InvalidDataException("Replayed state differs from history.");
        return restored;
    }

    public void Pin(int tick)
    {
        if (bookmarks.Contains(tick)) return;
        if (bookmarks.Count >= 5) throw new InvalidOperationException("This history already has five bookmarks.");
        At(tick);
        if (!snapshots.ContainsKey(tick)) snapshots[tick] = Restore(tick, out _).Snapshot();
        bookmarks.Add(tick);
    }

    public void Unpin(int tick)
    {
        if (!bookmarks.Remove(tick)) return;
        if (tick < OldestTick && !Reserved(tick)) frames.Remove(tick);
        if (!Reserved(tick) && tick % Interval != 0 && tick != Nearest(OldestTick)) snapshots.Remove(tick);
        PruneCheckpoints();
    }

    internal bool SameRequest(int parentId, int tick, int? cell, int? grain) =>
        ParentId == parentId && ForkTick == tick && (rain?.Tick == ForkTick ? rain.Cell : (int?)null) == cell
        && (rain?.Tick == ForkTick ? rain.ExpectedGrain : null) == grain;

    internal History Fork(int tick, string? commandId, Rain? own)
    {
        var requested = At(tick);
        if (own != null)
        {
            if ((uint)own.Cell >= requested.Cells.Count) throw new ArgumentOutOfRangeException("rainCell");
            own.Check(requested.Cells[own.Cell]);
        }
        var restored = Restore(tick, out var from);
        var child = new History(game, game.Branches.Count, this, tick, commandId, own, restored, from);
        // The immutable prefix may be shared. The live world, learners and future commands never are.
        anchors.Add(tick);
        child.anchors.Add(tick);
        snapshots[tick] = child.snapshots[tick];
        if (tick >= OldestTick)
        {
            child.OldestTick = OldestTick;
            var floor = Nearest(OldestTick);
            foreach (var pair in snapshots)
                if (pair.Key >= floor && pair.Key < tick) child.snapshots.Add(pair.Key, pair.Value);
            for (var i = OldestTick; i < tick; i++) child.frames.Add(i, frames[i]);
        }
        return child;
    }

    public string Fingerprint()
    {
        using var sha = SHA256.Create();
        var snapshot = state.Snapshot();
        if (rain?.Tick == Tick)
        {
            // A committed but not yet applied input also changes what will execute next.
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);
            writer.Write(snapshot);
            writer.Write(rain.Cell);
            writer.Write(rain.ExpectedGrain ?? 0);
            snapshot = stream.ToArray();
        }
        return BitConverter.ToString(sha.ComputeHash(snapshot)).Replace("-", "");
    }
}
