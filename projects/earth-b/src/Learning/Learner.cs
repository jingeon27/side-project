using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using EarthB.Core;

namespace EarthB.Learning;

// One policy per resident. A successor is selected exactly once, before updating the previous pair.
public sealed class Learner
{
    public const string Version = "sarsa-lambda-1";
    public const float Gamma = .99f, Lambda = .95f, Alpha = .05f;
    private const int States = 12000;

    private sealed class Entry(int key)
    {
        public readonly int Key = key;
        public float Q;
        public double Trace;
    }

    private readonly Dictionary<int, Entry?[]> rows = new();
    private readonly List<Entry> active = new();
    private Entry? pending;
    private float? lastReward;

    public int VisitedStates => rows.Count;

    public float Value(int state, Act action) =>
        rows.TryGetValue(state, out var row) ? row[(int)action]?.Q ?? 0 : 0;

    public Act Choose(Observation observation, int seed, int episode, int tick, int person,
        double epsilon, bool train, Act? imitation = null)
    {
        if ((uint)observation.State >= States || observation.Mask is <= 0 or > 255)
            throw new ArgumentOutOfRangeException(nameof(observation));
        if (!(epsilon >= 0 && epsilon <= 1)) throw new ArgumentOutOfRangeException(nameof(epsilon));
        if (!train && (epsilon != 0 || imitation != null))
            throw new ArgumentException("Evaluation requires a frozen, unaided policy.");
        if (imitation is Act example && ((uint)example >= 8 || !observation.Allows(example)))
            throw new ArgumentException("Invalid demonstration.", nameof(imitation));

        var explore = epsilon > 0 && Draw.At(seed, episode, tick, person, 10) < epsilon * 4294967296d;
        var mask = explore ? observation.Mask : GreedyMask(observation);
        var action = imitation ?? Baseline.Select(mask, Draw.At(seed, episode, tick, person, 11));
        if (!train) return action;
        if (pending != null)
        {
            if (!lastReward.HasValue) throw new InvalidOperationException("Missing previous action reward.");
            Update(lastReward.Value + Gamma * Value(observation.State, action));
        }
        pending = GetOrCreate(observation.State * 8 + (int)action);
        lastReward = null;
        return action;
    }

    private int GreedyMask(Observation observation)
    {
        if (!rows.TryGetValue(observation.State, out var row)) return observation.Mask;
        var best = float.NegativeInfinity;
        var mask = 0;
        for (var i = 0; i < 8; i++)
        {
            if ((observation.Mask & (1 << i)) == 0) continue;
            var value = row[i]?.Q ?? 0;
            if (value < best) continue;
            if (value > best) mask = 0;
            best = value;
            mask |= 1 << i;
        }
        return mask;
    }

    private Entry GetOrCreate(int key)
    {
        var state = key / 8;
        if (!rows.TryGetValue(state, out var row)) rows.Add(state, row = new Entry?[8]);
        return row[key % 8] ??= new Entry(key);
    }

    public void Reward(float reward, bool terminal)
    {
        if (pending == null || lastReward.HasValue) throw new InvalidOperationException("No unrewarded action.");
        if (!float.IsFinite(reward)) throw new ArgumentOutOfRangeException(nameof(reward));
        if (!terminal)
        {
            lastReward = reward;
            return;
        }
        Update(reward);
        foreach (var entry in active) entry.Trace = 0;
        active.Clear();
        pending = null;
        lastReward = null;
    }

    private void Update(float target)
    {
        var previous = pending!;
        var change = Alpha * (target - previous.Q);
        if (previous.Trace == 0) active.Add(previous);
        for (var i = active.Count - 1; i >= 0; i--)
        {
            var entry = active[i];
            entry.Trace = Gamma * Lambda * entry.Trace + (entry == previous ? 1 : 0);
            if ((float)entry.Trace == 0)
            {
                // Long-running games have no episode boundary. Discard only traces that round to zero.
                entry.Trace = 0;
                active[i] = active[active.Count - 1];
                active.RemoveAt(active.Count - 1);
                continue;
            }
            entry.Q += change * (float)entry.Trace;
        }
    }

    public void Write(BinaryWriter writer)
    {
        writer.Write(1);
        writer.Write(pending?.Key ?? -1);
        writer.Write(lastReward.HasValue);
        if (lastReward.HasValue) writer.Write(lastReward.Value);
        var entries = rows.OrderBy(x => x.Key).SelectMany(x => x.Value).OfType<Entry>().ToArray();
        writer.Write(entries.Length);
        foreach (var entry in entries)
        {
            writer.Write(entry.Key);
            writer.Write(entry.Q);
            writer.Write(entry.Trace);
        }
    }

    public static Learner Read(BinaryReader reader)
    {
        if (reader.ReadInt32() != 1) throw new InvalidDataException("Unsupported learner format.");
        var learner = new Learner();
        var key = reader.ReadInt32();
        learner.lastReward = reader.ReadBoolean() ? reader.ReadSingle() : null;
        if (key < -1 || (learner.lastReward.HasValue && (key == -1 || !float.IsFinite(learner.lastReward.Value))))
            throw new InvalidDataException("Invalid transition.");
        var count = reader.ReadInt32();
        if ((uint)count > States * 8) throw new InvalidDataException("Invalid table length.");
        var last = -1;
        for (var i = 0; i < count; i++)
        {
            var id = reader.ReadInt32();
            if (id <= last || id >= States * 8) throw new InvalidDataException("Invalid state-action index.");
            last = id;
            var entry = learner.GetOrCreate(id);
            entry.Q = reader.ReadSingle();
            entry.Trace = reader.ReadDouble();
            if (!float.IsFinite(entry.Q) || !(entry.Trace >= 0 && entry.Trace <= 1 / (1 - Gamma * Lambda) + .001))
                throw new InvalidDataException("Invalid Q-value or trace.");
            if (entry.Trace > 0) learner.active.Add(entry);
            if (id == key) learner.pending = entry;
        }
        if (key != -1 && learner.pending == null) throw new InvalidDataException("Missing state-action pair.");
        return learner;
    }
}
