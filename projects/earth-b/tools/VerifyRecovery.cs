// Run with dotnet run --file tools/VerifyRecovery.cs. Use only a temporary world created for this probe.
#:property TargetFramework=net10.0
#:property PublishAot=false
#:project ../src/Game.Session/Game.Session.csproj
using EarthB.Session;
using System.Diagnostics;
using System.Reflection;

static void Require(bool ok, string message)
{
    if (!ok) throw new InvalidDataException(message);
}

if (args is ["--worker", var path])
{
    var session = GameSession.Load(path);
    Require(session.Original.Tick == 200 && session.Seed == 7 && !session.Recovered, "Unexpected test slot.");
    session.Original.AdvanceTo(512);
    session.CursorTick = 512;
    session.Fork(0, 457, 0, "rain").AdvanceTo(512);
    try
    {
        Require(session.AutoSave(path), "Autosave refused the test slot.");
        return 0;
    }
    catch (IOException error) when (error.InnerException is ArgumentOutOfRangeException)
    {
        return 23;
    }
}

if (args.Length != 0) throw new ArgumentException("No arguments expected.");
var scratch = Directory.CreateTempSubdirectory("earth-b-recovery-");
var slot = Path.Combine(scratch.FullName, "probe.eb");
try
{
    var game = new GameSession(7);
    game.Original.AdvanceTo(101);
    game.Save(slot);
    game.Original.AdvanceTo(200);
    game.Save(slot);
    var primary = File.ReadAllBytes(slot);
    var backup = File.ReadAllBytes(slot + ".bak");

    void CheckPrevious()
    {
        Require(primary.SequenceEqual(File.ReadAllBytes(slot)), "Primary changed.");
        Require(backup.SequenceEqual(File.ReadAllBytes(slot + ".bak")), "Backup changed.");
        Require(GameSession.Load(slot).Original.Fingerprint() == game.Original.Fingerprint(), "Resume diverged.");
        Require(GameSession.Load(slot + ".bak").Original.Tick == 101, "Backup tick changed.");
    }

    Process Spawn(bool limited = false)
    {
        var dotnet = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";
        var start = new ProcessStartInfo(limited ? "/bin/sh" : dotnet) { UseShellExecute = false };
        if (limited)
        {
            // Limit only this writer. No need to fill a disk or alter the caller's limits.
            start.ArgumentList.Add("-c");
            start.ArgumentList.Add("trap '' XFSZ; ulimit -f 64 || exit 90; exec \"$@\"");
            start.ArgumentList.Add("earth-b-save-limit");
            start.ArgumentList.Add(dotnet);
        }
        start.ArgumentList.Add(Assembly.GetExecutingAssembly().Location);
        start.ArgumentList.Add("--worker");
        start.ArgumentList.Add(slot);
        return Process.Start(start) ?? throw new InvalidOperationException("Could not start worker.");
    }

    if (OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
    {
        using var limited = Spawn(limited: true);
        limited.WaitForExit();
        Require(limited.ExitCode == 23, $"Expected a file-size error. Worker exit {limited.ExitCode}.");
        Require(!scratch.EnumerateFiles("*.tmp").Any(), "Failed write left a temporary file.");
        CheckPrevious();
        Console.WriteLine("Write limit OK. Original and backup intact.");
    }
    else Console.WriteLine("File-size limit skipped on this platform.");

    using var worker = Spawn();
    try
    {
        var writing = SpinWait.SpinUntil(() => worker.HasExited ||
            scratch.EnumerateFiles("*.tmp").Any(file => file.Length > 0), TimeSpan.FromSeconds(15));
        Require(writing && !worker.HasExited, "Missed the temporary write. Repeat the probe.");
        worker.Kill();
        worker.WaitForExit();
        Require(worker.ExitCode != 0 && scratch.EnumerateFiles("*.tmp").Any(), "Missed interruption.");
    }
    finally
    {
        if (!worker.HasExited) { worker.Kill(); worker.WaitForExit(); }
    }
    CheckPrevious();
    Console.WriteLine("Interrupted autosave OK. Restored tick 200 and backup tick 101.");

    using var retry = Spawn();
    retry.WaitForExit();
    Require(retry.ExitCode == 0, "Retry failed.");
    var loaded = GameSession.Load(slot);
    Require(!loaded.Recovered && loaded.Original.Tick == 512 && loaded.Branches.Count == 2 &&
        GameSession.Load(slot + ".bak").Original.Tick == 200, "Retry did not preserve both histories.");
    Console.WriteLine("Retry OK. Tick 512 with two histories.");
    return 0;
}
finally { scratch.Delete(recursive: true); }
