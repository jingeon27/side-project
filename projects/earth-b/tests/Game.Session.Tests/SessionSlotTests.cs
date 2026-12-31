using System.Security.Cryptography;
using EarthB.Core;
using EarthB.Session;

namespace EarthB.Tests;

public sealed class SessionSlotTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("earth-b-slot-").FullName;
    private string Slot => Path.Combine(folder, "world.eb");

    [Fact]
    public void PendingRainSurvivesRestartAndItsCommandCanOnlyBeSpentOnce()
    {
        var game = new GameSession(75) { Prepared = true, FocusPerson = 12 };
        game.Original.AdvanceTo(100);
        var branch = game.Fork(0, 45, 19, "rain");
        game.SelectedId = branch.Id;
        game.CursorTick = branch.Tick;
        game.Save(Slot);
        var loaded = GameSession.Load(Slot);
        Assert.Equal(game.WorldId, loaded.WorldId);
        Assert.True(loaded.Prepared);
        Assert.Equal(12, loaded.FocusPerson);
        Assert.Equal(45, loaded.CursorTick);
        Assert.Equal(1, loaded.SelectedId);
        Assert.False(loaded.Recovered);
        var replay = loaded.Fork(0, 45, 19, "rain");
        Assert.Same(loaded.Branches[1], replay);
        Assert.Equal(branch.Fingerprint(), replay.Fingerprint());
        Assert.Single(replay.Step().Events, x => x.Kind == EventKind.Rain);
        replay.AdvanceTo(100);
        branch.AdvanceTo(100);
        Assert.Equal(branch.Fingerprint(), replay.Fingerprint());
        Assert.Equal(game.Original.Fingerprint(), loaded.Original.Fingerprint());

        loaded.Save(Slot);
        var second = GameSession.Load(Slot);
        var resumed = second.Fork(0, 45, 19, "rain");
        Assert.Equal(100, resumed.Tick);
        Assert.DoesNotContain(resumed.Step().Events, x => x.Kind == EventKind.Rain);
        Assert.Equal(2, second.Branches.Count);
    }

    [Fact]
    public void RestoreWindowAndReservedTicksSurviveTrimmingAndSaving()
    {
        var game = new GameSession(420, 10);
        var original = game.Original;
        original.AdvanceTo(110);
        original.Pin(10);
        var branch = game.Fork(0, 45, 8);
        original.AdvanceTo(405);
        branch.AdvanceTo(365);
        var fork = game.Fork(branch.Id, 188);
        fork.AdvanceTo(400);
        game.Save(Slot);
        var loaded = GameSession.Load(Slot);
        Assert.Equal(10, loaded.Original.At(10).Tick);
        Assert.Equal(45, loaded.Original.At(45).Tick);
        Assert.Throws<ArgumentOutOfRangeException>(() => loaded.Original.At(148));
        Assert.Equal(original.At(149).Actions, loaded.Original.At(149).Actions);
        for (var i = 0; i < game.Branches.Count; i++)
        {
            var a = game.Branches[i];
            var b = loaded.Branches[i];
            Assert.Equal(a.OldestTick, b.OldestTick);
            Assert.Equal(a.Fingerprint(), b.Fingerprint());
            a.AdvanceTo(500);
            b.AdvanceTo(500);
            Assert.Equal(a.Fingerprint(), b.Fingerprint());
        }
        var retry = loaded.Fork(0, 10);
        retry.AdvanceTo(500);
        Assert.Equal(loaded.Original.Fingerprint(), retry.Fingerprint());
    }

    [Fact]
    public void DamagedPrimaryAndBackupDoNotEraseTheLastGoodCopy()
    {
        var game = new GameSession(130, 1);
        for (var i = 1; i <= 3; i++)
        {
            game.Original.Step();
            game.Save(Slot);
        }
        File.WriteAllBytes(Slot, [1, 2, 3]);
        var loaded = GameSession.Load(Slot);
        Assert.True(loaded.Recovered);
        Assert.Equal(2, loaded.Original.Tick);
        Assert.Equal(3, new FileInfo(Slot).Length);
        File.WriteAllBytes(Slot + ".bak", [1]);
        var oldest = GameSession.Load(Slot);
        Assert.True(oldest.Recovered);
        Assert.Equal(1, oldest.Original.Tick);
        oldest.Save(Slot);
        Assert.Equal(1, GameSession.Load(Slot).Original.Tick);
        Assert.Equal(1, GameSession.Load(Slot + ".bak.2").Original.Tick);
    }

    [Fact]
    public void UnknownVersionsAndTruncatedSlotsAreNeverSilentlyReplaced()
    {
        var game = new GameSession(42, 1);
        game.Save(Slot);
        var bytes = File.ReadAllBytes(Slot);
        File.WriteAllBytes(Slot, bytes[..^10]);
        Assert.Throws<InvalidDataException>(() => GameSession.Load(Slot));
        BitConverter.GetBytes(999).CopyTo(bytes, 4);
        SHA256.HashData(bytes.AsSpan(0, bytes.Length - 32)).CopyTo(bytes, bytes.Length - 32);
        File.WriteAllBytes(Slot, bytes);
        Assert.Throws<NotSupportedException>(() => GameSession.Load(Slot));
        Assert.Throws<NotSupportedException>(() => game.Save(Slot));
        Assert.Equal(bytes, File.ReadAllBytes(Slot));
        Assert.Single(Directory.GetFiles(folder));
    }

    [Fact]
    public void AutoSaveRequiresAnOwnedSlotAtANewBoundaryAndPreservesThePreviousWorld()
    {
        var game = new GameSession(7, 10);
        game.Original.AdvanceTo(256);
        Assert.False(game.AutoSave(Slot));
        Assert.False(File.Exists(Slot));
        game.Save(Slot);
        Assert.False(game.AutoSave(Slot));
        game.Original.AdvanceTo(511);
        Assert.False(game.AutoSave(Slot));
        game.Original.Step();
        Assert.True(game.AutoSave(Slot));
        Assert.Equal(512, GameSession.Load(Slot).Original.Tick);
        Assert.Equal(256, GameSession.Load(Slot + ".bak").Original.Tick);
        Assert.False(game.AutoSave(Slot));
        var other = new GameSession(22, 10);
        other.Save(Slot);
        game.Original.AdvanceTo(768);
        Assert.False(game.AutoSave(Slot));
        Assert.Equal(other.WorldId, GameSession.Load(Slot).WorldId);
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);
}
