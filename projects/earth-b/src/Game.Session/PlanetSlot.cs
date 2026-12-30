using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace EarthB.Session;

public sealed class PlanetSlot
{
    private const int Magic = 0x4C504245; // EBPL
    private const int Version = 1;
    private const int DigestSize = 32;
    private readonly string path;
    private readonly string mutexName;
    private string Backup => path + ".bak";
    private Biosphere? active;
    private byte[]? primary;
    private byte[]? backup;
    private bool repairing;

    public bool Recovered { get; private set; }

    public PlanetSlot(string path)
    {
        this.path = Path.GetFullPath(path);
        using var sha = SHA256.Create();
        var key = sha.ComputeHash(Encoding.UTF8.GetBytes(this.path.ToUpperInvariant()));
        mutexName = "EarthB-Planet-" + BitConverter.ToString(key).Replace("-", "");
    }

    public Biosphere Open(int seed = 7) => Exclusive(() =>
    {
        active = null;
        Recovered = repairing = false;
        primary = ReadIfPresent(path);
        backup = ReadIfPresent(Backup);
        try
        {
            if (primary != null)
            {
                try { return active = Decode(primary); }
                catch (InvalidDataException) when (backup != null) { /* Try the previous generation. */ }
            }
            if (backup == null) return active = new Biosphere(seed);
            active = Decode(backup);
            Recovered = repairing = true;
            return active;
        }
        catch (NotSupportedException error)
        {
            // Opening an older backup must not claim a newer, incompatible planet for autosave.
            throw new InvalidDataException("This planet requires a different build of Earth B.", error);
        }
    });

    public bool Save(Biosphere world) => Exclusive(() => Persist(world, world));

    public Biosphere? ArchiveAndRestart(Biosphere world) => Exclusive(() =>
    {
        var next = new Biosphere(unchecked(world.Seed + 1));
        return Persist(world, next) ? next : null;
    });

    private bool Persist(Biosphere owner, Biosphere world)
    {
        if (active == null || !ReferenceEquals(owner, active)) return false;
        var bytes = Encode(world);
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            WriteAndVerify(temporary, bytes);
            if (!Unchanged(path, primary) || !Unchanged(Backup, backup))
            {
                active = null;
                return false;
            }

            // A new Earth must not replace the current one unless its latest, possibly
            // unsaved, state can be reopened from a separate permanent archive.
            if (!ReferenceEquals(owner, world)) Archive(owner);
            if (primary == null) File.Move(temporary, path);
            else if (repairing) File.Replace(temporary, path, QuarantinePath());
            else
            {
                // Keep an unreadable backup for manual recovery before replacing it with the good primary.
                if (backup != null && !Readable(backup)) File.Copy(Backup, QuarantinePath());
                File.Replace(temporary, path, Backup);
                backup = primary;
            }
            primary = bytes;
            active = world;
            repairing = false;
            return true;
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    private void Archive(Biosphere world)
    {
        var folder = Path.Combine(Path.GetDirectoryName(path)!, "archives");
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, $"planet-{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.eb");
        var pending = file + ".tmp";
        try
        {
            WriteAndVerify(pending, Encode(world));
            File.Move(pending, file);
        }
        finally
        {
            if (File.Exists(pending)) File.Delete(pending);
        }
    }

    private string QuarantinePath() => path + ".damaged-" + Guid.NewGuid().ToString("N");

    // The compare-and-replace must be indivisible across game processes, including first creation.
    private T Exclusive<T>(Func<T> action)
    {
        using var gate = new Mutex(false, mutexName);
        try
        {
            if (!gate.WaitOne(TimeSpan.FromSeconds(3))) throw new IOException("Planet save is busy.");
        }
        catch (AbandonedMutexException) { /* Ownership transferred after a process exited. */ }
        try { return action(); }
        finally { gate.ReleaseMutex(); }
    }

    private static byte[]? ReadIfPresent(string file)
    {
        try { return File.ReadAllBytes(file); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    private static bool Unchanged(string file, byte[]? expected)
    {
        var actual = ReadIfPresent(file);
        return expected == null ? actual == null : actual != null && actual.SequenceEqual(expected);
    }

    private static byte[] Encode(Biosphere world)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(Magic);
        writer.Write(Version);
        writer.Write(Guid.NewGuid().ToByteArray()); // Unique even if two windows save identical worlds.
        world.Write(writer);
        using var sha = SHA256.Create();
        writer.Write(sha.ComputeHash(stream.GetBuffer(), 0, checked((int)stream.Length)));
        return stream.ToArray();
    }

    private static void WriteAndVerify(string temporary, byte[] bytes)
    {
        try
        {
            using var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
        catch (ArgumentOutOfRangeException error)
        {
            throw new IOException("The planet exceeds the file size limit.", error);
        }
        var written = File.ReadAllBytes(temporary);
        if (!bytes.SequenceEqual(written)) throw new IOException("Incomplete planet save.");
        Decode(written);
    }

    private static bool Readable(byte[] bytes)
    {
        try { Decode(bytes); return true; }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException) { return false; }
    }

    private static Biosphere Decode(byte[] bytes)
    {
        var size = bytes.Length - DigestSize;
        using var sha = SHA256.Create();
        if (size < 24 || !sha.ComputeHash(bytes, 0, size).SequenceEqual(bytes.Skip(size)))
            throw new InvalidDataException("Invalid planet checksum.");
        using var reader = new BinaryReader(new MemoryStream(bytes, 0, size, false));
        if (reader.ReadInt32() != Magic || reader.ReadInt32() != Version)
            throw new NotSupportedException("Incompatible planet format.");
        reader.BaseStream.Position += 16;
        try
        {
            var world = Biosphere.Read(reader);
            if (reader.BaseStream.Position != size) throw new InvalidDataException("Unexpected planet data.");
            return world;
        }
        catch (EndOfStreamException error) { throw new InvalidDataException("Truncated planet.", error); }
    }
}
