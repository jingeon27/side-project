using System;
using System.IO;
using System.Linq;
using System.Text;
using EarthB.Core;
using EarthB.Learning;

namespace EarthB.Session;

// Only the session owns mutable worlds and policies. The RNG is keyed by the world clocks and resident ID.
internal sealed class Simulation
{
    private readonly World world;
    private readonly Learner[] learners;
    private readonly int[] hunger;
    private readonly int[] meals;
    private TickResult? last;

    public int Tick => world.Tick;
    public Frame View() => new(world, hunger, meals, last);

    public Simulation(int seed, int population, bool clustered)
    {
        world = clustered ? World.CreateClustered(seed, population) : new World(seed, population, mode: Mode.Game);
        learners = Enumerable.Range(0, population).Select(_ => new Learner()).ToArray();
        hunger = new int[population];
        meals = Enumerable.Repeat(-1, population).ToArray();
    }

    public void Step(Rain? command)
    {
        if (command?.Tick == Tick)
        {
            command.Check(new CellView(world.Cells[command.Cell], Tick));
            world.ApplyRain(command.Cell);
        }
        last = world.Step(Choose);
        foreach (var action in last.Actions)
        {
            learners[action.Person].Reward(action.Reward, terminal: false);
            if (action.Satiety == 0) hunger[action.Person]++;
            if (action.Action == Act.Eat && action.Success) meals[action.Person] = last.Tick;
        }
    }

    private Act Choose(int id, Observation observation) =>
        learners[id].Choose(observation, world.Seed, world.Episode, world.Tick, id, epsilon: 0.15, train: true);

    public byte[] Snapshot()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        world.Write(writer);
        for (var i = 0; i < learners.Length; i++)
        {
            learners[i].Write(writer);
            writer.Write(hunger[i]);
            writer.Write(meals[i]);
        }
        // A restored frame must also carry the immediately preceding actions and events.
        if (last != null)
        {
            foreach (var d in last.Actions)
            {
                writer.Write(d.Cell);
                writer.Write(d.Observation.State);
                writer.Write((byte)d.Observation.Mask);
                writer.Write((byte)d.Action);
                writer.Write(d.Success);
                writer.Write(d.Reward);
            }
            writer.Write(last.Events.Count);
            foreach (var fact in last.Events)
            {
                writer.Write((byte)fact.Kind);
                writer.Write(fact.Person);
                writer.Write(fact.Cell);
                writer.Write(fact.Grain);
                writer.Write(fact.Product);
            }
        }
        return stream.ToArray();
    }

    public Simulation(byte[] bytes, int seed, int population)
    {
        using var reader = new BinaryReader(new MemoryStream(bytes, false));
        world = World.Read(reader);
        if (world.Seed != seed || world.Mode != Mode.Game || world.People.Count != population || world.Episode != 0
            || !world.Growth || world.Delay != 12)
            throw new InvalidDataException("Checkpoint does not belong to this world.");
        learners = new Learner[population];
        hunger = new int[population];
        meals = new int[population];
        for (var i = 0; i < population; i++)
        {
            learners[i] = Learner.Read(reader);
            hunger[i] = reader.ReadInt32();
            meals[i] = reader.ReadInt32();
            if (hunger[i] < 0 || hunger[i] > Tick || meals[i] < -1 || meals[i] >= Tick)
                throw new InvalidDataException("Invalid meal history.");
        }
        if (Tick > 0) last = ReadLastTick(reader);
        if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException("Extra checkpoint data.");
    }

    private TickResult ReadLastTick(BinaryReader reader)
    {
        var actions = new Decision[world.People.Count];
        foreach (var person in world.People)
        {
            var from = reader.ReadInt32();
            var observation = new Observation(reader.ReadInt32(), reader.ReadByte());
            var action = (Act)reader.ReadByte();
            var success = reader.ReadBoolean();
            var reward = reader.ReadSingle();
            if ((uint)from >= world.Cells.Count || (uint)observation.State >= 12000 ||
                (uint)action > (uint)Act.Wait || !observation.Allows(action) || !float.IsFinite(reward))
                throw new InvalidDataException("Invalid saved decision.");
            actions[person.Id] = new Decision(person.Id, from, person.Cell, observation, action, success,
                person.Satiety, person.Bag.Count, reward);
        }
        var count = reader.ReadInt32();
        if ((uint)count > world.Cells.Count + actions.Length + 1) throw new InvalidDataException("Invalid fact count.");
        var facts = new Fact[count];
        for (var i = 0; i < count; i++)
        {
            var fact = new Fact(Tick - 1, (EventKind)reader.ReadByte(), reader.ReadInt32(), reader.ReadInt32(),
                reader.ReadInt32(), reader.ReadInt32());
            if ((uint)fact.Kind > (uint)EventKind.Rain || (uint)fact.Cell >= world.Cells.Count ||
                fact.Person < -1 || fact.Person >= actions.Length || fact.Grain < 0 || fact.Product < 0)
                throw new InvalidDataException("Invalid saved event.");
            facts[i] = fact;
        }
        return new TickResult(Tick - 1, actions, facts);
    }
}
