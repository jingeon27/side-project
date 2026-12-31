using System.IO;

namespace EarthB.Core;

public sealed partial class World
{
    // Only simulation state goes into a checkpoint. Neighbor indices and allocation buffers are derived.
    public void Write(BinaryWriter writer)
    {
        writer.Write(Version);
        writer.Write(Seed);
        writer.Write(people.Length);
        writer.Write(Episode);
        writer.Write((byte)Mode);
        writer.Write(Growth);
        writer.Write(Delay);
        writer.Write(initial == people.Length * 4);
        writer.Write(Tick);
        writer.Write(Harvests);
        writer.Write(Consumed);
        writer.Write(nextId);
        foreach (var cell in cells)
        {
            writer.Write(cell.Wet);
            writer.Write(cell.RainUntil);
            writer.Write(cell.WetSince);
            writer.Write(cell.MatureAt);
            writer.Write((byte)cell.Stage);
            writer.Write(cell.Grain);
            writer.Write((byte)cell.Count);
        }
        foreach (var person in people)
        {
            writer.Write(person.Cell);
            writer.Write((byte)person.Satiety);
            writer.Write((byte)person.Bag.Count);
            foreach (var grain in person.Bag) writer.Write(grain);
        }
        writer.Write(rain.Count);
        foreach (var entry in rain) writer.Write(entry.Cell);
    }

    public static World Read(BinaryReader reader)
    {
        if (reader.ReadString() != Version) throw new InvalidDataException("Unsupported world version.");
        var world = new World(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), (Mode)reader.ReadByte(),
            reader.ReadBoolean(), reader.ReadInt32(), reader.ReadBoolean())
        {
            Tick = reader.ReadInt32(),
            Harvests = reader.ReadInt32(),
            Consumed = reader.ReadInt32(),
            nextId = reader.ReadInt32()
        };
        if (world.Tick < 0 || world.Harvests < 0 || world.Consumed < 0)
            throw new InvalidDataException("Invalid world counters.");
        foreach (var cell in world.cells)
        {
            cell.Wet = reader.ReadBoolean();
            cell.RainUntil = reader.ReadInt32();
            cell.WetSince = reader.ReadInt32();
            cell.MatureAt = reader.ReadInt32();
            cell.Stage = (Stage)reader.ReadByte();
            cell.Grain = reader.ReadInt32();
            cell.Count = reader.ReadByte();
            if (cell.RainUntil < 0 || cell.RainUntil > world.Tick + 4 || cell.WetSince < -1 ||
                cell.WetSince > world.Tick || cell.Stage != Stage.Grain && cell.WetSince != -1 ||
                cell.Stage != Stage.Sprout && cell.MatureAt != -1)
                throw new InvalidDataException("Invalid growth schedule.");
        }
        foreach (var person in world.people)
        {
            person.Cell = reader.ReadInt32();
            person.Satiety = reader.ReadByte();
            person.Inventory.Clear();
            var count = reader.ReadByte();
            if (count > 6) throw new InvalidDataException("Invalid inventory.");
            for (var i = 0; i < count; i++) person.Inventory.Add(reader.ReadInt32());
        }
        var pending = reader.ReadInt32();
        if (pending < 0 || pending > world.cells.Length || pending > 0 && world.Mode != Mode.Game)
            throw new InvalidDataException("Invalid rain record.");
        for (var i = 0; i < pending; i++)
        {
            var id = reader.ReadInt32();
            if ((uint)id >= world.cells.Length || world.cells[id].RainUntil != world.Tick + 4)
                throw new InvalidDataException("Invalid rain cell.");
            world.rain.Add(new Fact(world.Tick, EventKind.Rain, -1, id, 0));
        }
        world.CheckLedger();
        return world;
    }
}
