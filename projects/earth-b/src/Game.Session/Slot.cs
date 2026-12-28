using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using EarthB.Core;
using EarthB.Learning;

namespace EarthB.Session;

public sealed partial class GameSession
{
    private const int Magic = 0x4C534245; // EBSL
    public const int SaveVersion = 1;
    private const string SessionRules = "game-1";
    private const int DigestLength = 32;

    public void Save(string path)
    {
        ValidateSelection();
        path = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            var payload = Encode();
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(payload, 0, payload.Length);
                using var sha = SHA256.Create();
                stream.Write(sha.ComputeHash(payload), 0, DigestLength);
                stream.Flush(true);
            }
            // Verify the entire proposed slot, including deterministic reconstruction, before promotion.
            ReadSlot(temporary);
            if (!File.Exists(path)) File.Move(temporary, path);
            else
            {
                var backup = path + ".bak";
                var keepPrevious = IsIntact(path);
                if (keepPrevious && File.Exists(backup) && IsIntact(backup))
                {
                    var older = backup + ".2";
                    if (File.Exists(older)) File.Replace(backup, older, null);
                    else File.Move(backup, older);
                }
                // A corrupt primary must never be rotated over the last working backup.
                File.Replace(temporary, path, keepPrevious ? backup : null);
            }
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    public static GameSession Load(string path)
    {
        InvalidDataException? failure = null;
        foreach (var candidate in new[] { path, path + ".bak", path + ".bak.2" })
        {
            if (!File.Exists(candidate)) continue;
            try
            {
                var game = ReadSlot(candidate);
                game.Recovered = candidate != path;
                return game;
            }
            catch (InvalidDataException error) { failure = error; }
        }
        if (failure != null) throw new InvalidDataException("No intact save or backup was found.", failure);
        throw new FileNotFoundException("No save or backup was found.", path);
    }

    private static bool IsIntact(string path)
    {
        try
        {
            using var reader = OpenEnvelope(path);
            return true;
        }
        catch (InvalidDataException) { return false; }
    }

    private byte[] Encode()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        writer.Write(Magic);
        writer.Write(SaveVersion);
        writer.Write(SessionRules);
        writer.Write(World.Version);
        writer.Write(Draw.Version);
        writer.Write(Learner.Version);
        writer.Write(WorldId.ToByteArray());
        writer.Write(Seed);
        writer.Write(Population);
        writer.Write(Prepared);
        writer.Write(SelectedId);
        writer.Write(FocusPerson);
        writer.Write(CursorTick);
        writer.Write(branches.Count);
        foreach (var branch in branches) branch.Write(writer);
        return stream.ToArray();
    }

    private static BinaryReader OpenEnvelope(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var size = bytes.Length - DigestLength;
        using var sha = SHA256.Create();
        if (size < 8 || !sha.ComputeHash(bytes, 0, size).SequenceEqual(bytes.Skip(size)))
            throw new InvalidDataException("Save checksum mismatch.");
        var reader = new BinaryReader(new MemoryStream(bytes, 0, size, false));
        try
        {
            if (reader.ReadInt32() != Magic) throw new InvalidDataException("Invalid save header.");
            var version = reader.ReadInt32();
            if (version != SaveVersion || reader.ReadString() != SessionRules || reader.ReadString() != World.Version
                || reader.ReadString() != Draw.Version || reader.ReadString() != Learner.Version)
                throw new NotSupportedException($"Incompatible Earth B save. This build supports version {SaveVersion} and {SessionRules}. Open the original with its matching build.");
            return reader;
        }
        catch
        {
            reader.Dispose();
            throw;
        }
    }

    private static GameSession ReadSlot(string path)
    {
        try
        {
            using var reader = OpenEnvelope(path);
            var game = new GameSession(new Guid(reader.ReadBytes(16)), reader.ReadInt32(), reader.ReadInt32())
            {
                Prepared = reader.ReadBoolean(),
                SelectedId = reader.ReadInt32(),
                FocusPerson = reader.ReadInt32(),
                CursorTick = reader.ReadInt32()
            };
            var count = reader.ReadInt32();
            if (count <= 0) throw new InvalidDataException("No original history.");
            for (var i = 0; i < count; i++)
            {
                var branch = History.Read(reader, game, count);
                game.branches.Add(branch);
                if (branch.CommandId != null) game.commands.Add(branch.CommandId, branch);
            }
            if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException("Extra save data.");
            game.ValidateSelection();
            return game;
        }
        catch (Exception error) when (error is ArgumentException or EndOfStreamException or InvalidOperationException
            or FormatException or OverflowException)
        {
            throw new InvalidDataException("Invalid world or history in save.", error);
        }
    }

    private void ValidateSelection()
    {
        if ((uint)SelectedId >= branches.Count || FocusPerson < -1 || FocusPerson >= Population)
            throw new InvalidDataException("Invalid selected branch or resident.");
        branches[SelectedId].At(CursorTick);
    }
}
