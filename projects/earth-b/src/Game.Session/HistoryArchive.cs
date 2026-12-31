using System;
using System.IO;
using System.Linq;

namespace EarthB.Session;

public sealed partial class History
{
    // Store the oldest required checkpoint and the inputs, not another Q table for every frame.
    // Standalone anchors are necessary when a parent has already advanced beyond a fork.
    internal void Write(BinaryWriter writer)
    {
        writer.Write(ParentId);
        writer.Write(ForkTick);
        writer.Write(RestoredFrom);
        writer.Write(CommandId ?? "");
        writer.Write(rain?.Tick == ForkTick ? rain.Cell : -1);
        writer.Write(rain?.Tick == ForkTick ? rain.ExpectedGrain ?? 0 : 0);
        writer.Write(OldestTick);
        writer.Write(Tick);
        writer.Write(Fingerprint());
        var floor = Nearest(OldestTick);
        WriteSnapshot(writer, snapshots[floor]);
        var marks = anchors.Union(bookmarks).OrderBy(t => t).ToArray();
        writer.Write(marks.Length);
        foreach (var tick in marks)
        {
            writer.Write(tick);
            writer.Write(anchors.Contains(tick));
            writer.Write(bookmarks.Contains(tick));
            if (tick < OldestTick && tick != floor) WriteSnapshot(writer, snapshots[tick]);
        }
    }

    private static void WriteSnapshot(BinaryWriter writer, byte[] snapshot)
    {
        writer.Write(snapshot.Length);
        writer.Write(snapshot);
    }

    private static byte[] ReadSnapshot(BinaryReader reader)
    {
        var length = reader.ReadInt32();
        if (length < 1 || length > reader.BaseStream.Length - reader.BaseStream.Position)
            throw new InvalidDataException("Invalid snapshot length.");
        return reader.ReadBytes(length);
    }

    internal static History Read(BinaryReader reader, GameSession game, int branchCount)
    {
        var id = game.Branches.Count;
        var parentId = reader.ReadInt32();
        var forkTick = reader.ReadInt32();
        var from = reader.ReadInt32();
        var command = reader.ReadString();
        var cell = reader.ReadInt32();
        var grain = reader.ReadInt32();
        var oldest = reader.ReadInt32();
        var end = reader.ReadInt32();
        var fingerprint = reader.ReadString();
        if (oldest < 0 || end < oldest || end - oldest > Window || forkTick < 0 || forkTick > end
            || from < 0 || from > forkTick || forkTick - from >= Interval || command.Length > 128
            || (command.Length != 0 && string.IsNullOrWhiteSpace(command)) || grain < 0 || cell < -1
            || (cell == -1 && grain != 0) || (cell != -1 && command.Length == 0))
            throw new InvalidDataException("Invalid branch metadata.");

        if (id == 0 ? parentId != -1 || forkTick != 0 || command != "" : (uint)parentId >= id)
            throw new InvalidDataException("Invalid branch parent.");
        var parent = id == 0 ? null : game.Branches[parentId];
        var own = cell < 0 ? null : new Rain(forkTick, cell, grain == 0 ? null : grain);
        var state = new Simulation(ReadSnapshot(reader), game.Seed, game.Population);
        var floor = state.Tick;
        if (floor > oldest || oldest - floor >= Interval || cell >= state.View().Cells.Count)
            throw new InvalidDataException("Invalid restore window.");
        var branch = new History(game, id, parent, forkTick, command == "" ? null : command, own, state, from);
        branch.AdvanceTo(end);
        if (branch.Fingerprint() != fingerprint) throw new InvalidDataException("Branch did not replay exactly.");
        branch.OldestTick = oldest;
        branch.ReadMarks(reader, floor, branchCount);
        for (var t = floor; t < oldest; t++)
            if (!branch.Reserved(t)) branch.frames.Remove(t);

        if (parent != null)
        {
            if (!branch.anchors.Contains(forkTick) || !parent.anchors.Contains(forkTick)
                || !branch.At(forkTick).Matches(parent.At(forkTick)))
                throw new InvalidDataException("Branch point does not match its parent.");
            if (own != null) own.Check(branch.At(forkTick).Cells[own.Cell]);
        }
        return branch;
    }

    private void ReadMarks(BinaryReader reader, int floor, int branchCount)
    {
        var count = reader.ReadInt32();
        if ((uint)count > branchCount + 5) throw new InvalidDataException("Invalid bookmark count.");
        var previous = -1;
        for (var i = 0; i < count; i++)
        {
            var tick = reader.ReadInt32();
            var anchor = reader.ReadBoolean();
            var pinned = reader.ReadBoolean();
            if (tick <= previous || tick > Tick || (!anchor && !pinned) || (pinned && bookmarks.Count == 5))
                throw new InvalidDataException("Invalid bookmark.");
            if (anchor) anchors.Add(tick);
            if (pinned) bookmarks.Add(tick);
            previous = tick;
            if (tick >= OldestTick)
            {
                if (!snapshots.ContainsKey(tick)) snapshots[tick] = Restore(tick, out _).Snapshot();
                continue;
            }
            var bytes = tick == floor ? snapshots[floor] : ReadSnapshot(reader);
            var restored = new Simulation(bytes, game.Seed, game.Population);
            if (restored.Tick != tick) throw new InvalidDataException("Incorrect bookmark tick.");
            snapshots[tick] = bytes;
            frames[tick] = restored.View();
        }
    }
}
