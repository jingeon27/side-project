#nullable disable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace EarthB.Viewer
{
    // The replay assembly has no dependency on the simulation or the game session.
    // Public fields map directly onto JsonUtility's v1 format.
    [Serializable]
    public sealed class ReplayData
    {
        public int version, seed, episode, size, population, repeated, hungryTicks, delay;
        public string engine, random, condition, policy;
        public bool growth;
        public MapFrame[] frames;

        public static string ReadFile(string path)
        {
            using var stream = File.OpenRead(path);
            if (stream.Length > 64 * 1024 * 1024) throw new InvalidDataException("Replay exceeds 64 MiB.");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        public void Validate()
        {
            if (version != 1 || string.IsNullOrEmpty(engine) || string.IsNullOrEmpty(random)
                || string.IsNullOrEmpty(condition) || (size != 4 && size != 10 && size != 32)
                || population < 1 || population > 100 || repeated < 0 || repeated > population
                || frames == null || frames.Length != 257)
                throw new InvalidDataException("Invalid replay header.");
            var hunger = 0;
            for (var t = 0; t < frames.Length; t++)
            {
                var f = frames[t];
                if (f == null || f.tick != t || f.people == null || f.people.Length != population
                    || f.wet == null || f.cells == null || f.events == null)
                    throw new InvalidDataException("Missing frame.");
                var area = size * size;
                if (f.wet.Any(i => (uint)i >= area) || f.wet.Distinct().Count() != f.wet.Length)
                    throw new InvalidDataException("Invalid soil.");
                var occupied = new HashSet<int>();
                foreach (var tile in f.cells)
                    if (tile == null || (uint)tile.cell >= area || !occupied.Add(tile.cell)
                        || tile.stage < 1 || tile.stage > 3 || tile.grain < 1
                        || tile.count < 1 || tile.count > (tile.stage == 3 ? 3 : 1))
                        throw new InvalidDataException("Invalid grain.");
                for (var i = 0; i < population; i++)
                {
                    var p = f.people[i];
                    if (p == null || p.id != i || (uint)p.cell >= area || (uint)p.satiety > 8
                        || (uint)p.carried > 6 || (t == 0 ? p.action != -1 : (uint)p.action > 7)
                        || (t > 0 && ((uint)p.state >= 12000 || (uint)p.mask > 255))
                        || p.scores == null || (p.scores.Length != 0 && p.scores.Length != 8)
                        || p.scores.Any(x => float.IsNaN(x) || float.IsInfinity(x)))
                        throw new InvalidDataException("Invalid resident.");
                    if (t > 0 && p.satiety == 0) hunger++;
                }
                foreach (var e in f.events)
                    if (e == null || t == 0 || e.tick != t - 1 || (uint)e.cell >= area || e.person < -1
                        || e.person >= population || (uint)e.kind > 4 || e.grain < 1)
                        throw new InvalidDataException("Invalid event.");
            }
            if (hunger != hungryTicks) throw new InvalidDataException("Hunger count does not match frames.");
        }

        public bool Comparable(ReplayData other) =>
            other != null && seed == other.seed && episode == other.episode && size == other.size
            && population == other.population && frames.Length == other.frames.Length && engine == other.engine
            && growth == other.growth && delay == other.delay && random == other.random
            && frames[0].wet.SequenceEqual(other.frames[0].wet)
            && frames[0].people.Select(p => (p.id, p.cell, p.satiety, p.carried))
                .SequenceEqual(other.frames[0].people.Select(p => (p.id, p.cell, p.satiety, p.carried)))
            && frames[0].cells.Select(t => (t.cell, t.stage, t.grain, t.count))
                .SequenceEqual(other.frames[0].cells.Select(t => (t.cell, t.stage, t.grain, t.count)));
    }

    [Serializable]
    public sealed class MapFrame
    {
        public int tick;
        public int[] wet;
        public Tile[] cells;
        public Person[] people;
        public GrainEvent[] events;
    }

    [Serializable]
    public sealed class Tile
    {
        public int cell, stage, grain, count;
    }

    [Serializable]
    public sealed class Person
    {
        public int id, cell, satiety, carried, action, state, mask;
        public bool success;
        public float reward;
        public float[] scores;
    }

    [Serializable]
    public sealed class GrainEvent
    {
        public int tick, kind, person, cell, grain, product;
    }

    public sealed class ReplayIndex
    {
        // First sprout, pickup, re-investment and pickup by a different resident.
        public readonly int[] Markers = { -1, -1, -1, -1 };
        private readonly Dictionary<int, List<GrainEvent>> byGrain = new Dictionary<int, List<GrainEvent>>();

        public ReplayIndex(ReplayData data)
        {
            var owner = new Dictionary<int, int>();
            var products = new HashSet<int>();
            foreach (var frame in data.frames)
            {
                foreach (var e in frame.events)
                {
                    Add(e.grain, e);
                    switch (e.kind)
                    {
                        case 0:
                            owner[e.grain] = e.person;
                            if (products.Contains(e.grain)) Mark(2, frame.tick);
                            break;
                        case 1:
                            Mark(0, frame.tick);
                            break;
                        case 2:
                            for (var n = 0; n < 3; n++)
                            {
                                var grain = e.product + n;
                                products.Add(grain);
                                if (owner.TryGetValue(e.grain, out var grownBy)) owner[grain] = grownBy;
                                Add(grain, e);
                            }
                            break;
                        case 3:
                            Mark(1, frame.tick);
                            if (owner.TryGetValue(e.grain, out var id) && id != e.person) Mark(3, frame.tick);
                            break;
                    }
                }
            }
        }

        private void Add(int grain, GrainEvent e)
        {
            if (!byGrain.TryGetValue(grain, out var log))
            {
                log = new List<GrainEvent>();
                byGrain.Add(grain, log);
            }
            log.Add(e);
        }

        private void Mark(int key, int tick)
        {
            if (Markers[key] < 0) Markers[key] = tick;
        }

        public IEnumerable<GrainEvent> Trail(int grain)
        {
            if (!byGrain.TryGetValue(grain, out var log)) yield break;
            foreach (var e in log) yield return e;
        }
    }
}
