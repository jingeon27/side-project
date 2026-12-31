using System;
using System.IO;
using EarthB.Session;

namespace EarthB.Presentation;

public enum PlanetStorage { Ready, Recovered, Retry, Conflict, Unavailable }

// Both players use the same elapsed-time clock and own a claim to one local planet slot.
// Moving the camera never changes the world. Menus stop the orbit, but time keeps running.
public sealed class PlanetRun
{
    private readonly PlanetSlot? slot;
    public bool Shared => slot == null;
    private readonly Metrics metrics;
    private double due;
    private bool dirty;

    public Biosphere World { get; private set; }
    public PlanetStorage Storage { get; private set; }
    private bool paused;
    public bool ConfirmingRestart { get; private set; }
    public bool Paused => paused || ConfirmingRestart;
    public int Speed { get; private set; } = 1;
    public bool Tools { get; private set; }
    public bool Orbit { get; private set; } = true;
    public bool Orbiting => Orbit && !Paused && !Tools && Power == null;
    public Blessing? Power { get; private set; }

    // Shared worlds are read-only projections. Only the server steps, edits and persists them.
    public PlanetRun(Biosphere snapshot, Metrics metrics, bool orbit)
    {
        World = snapshot;
        this.metrics = metrics;
        Orbit = orbit;
    }

    public void Synchronize(Biosphere snapshot, bool stopped, int speed, bool saved)
    {
        if (!Shared) throw new InvalidOperationException("Cannot replace a private planet.");
        World = snapshot;
        paused = stopped;
        Speed = speed;
        Storage = saved ? PlanetStorage.Ready : PlanetStorage.Retry;
    }

    public void ReleasePower()
    {
        if (Shared) Power = null;
    }

    public PlanetRun(string path, Metrics metrics, int seed = 7, bool orbit = true)
    {
        this.metrics = metrics;
        Orbit = orbit;
        slot = new PlanetSlot(path);
        var exists = File.Exists(path);
        try
        {
            World = slot.Open(seed);
            dirty = !exists || slot.Recovered;
            Storage = slot.Recovered ? PlanetStorage.Recovered : PlanetStorage.Ready;
            metrics.Complete(exists || slot.Recovered ? Intent.Restore : Intent.Create);
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            // A temporary world is safe to play, but must never replace an unreadable original.
            Storage = PlanetStorage.Unavailable;
            metrics.Complete(Intent.Restore, e is NotSupportedException || e.InnerException is NotSupportedException
                ? Failure.Unsupported : e is InvalidDataException ? Failure.Corrupt : Failure.Storage);
            World = new Biosphere(seed);
        }
    }

    public void Advance(double deltaSeconds)
    {
        if (Shared || Paused || deltaSeconds <= 0 || double.IsInfinity(deltaSeconds) || double.IsNaN(deltaSeconds)) return;
        due += deltaSeconds * Speed * 4;
        // Limit catch-up work in a single frame. Remaining ticks stay due.
        for (var i = 0; i < 128 && due >= 1; i++)
        {
            World.Step();
            dirty = true;
            due--;
            if (World.Tick % 128 == 0) Flush();
        }
    }

    public void ToggleTools()
    {
        metrics.Click(Intent.Toolkit);
        Tools = !Tools;
        Power = null;
        metrics.Complete(Intent.Toolkit);
    }

    public void TogglePause()
    {
        if (Shared) return;
        var intent = Paused ? Intent.Play : Intent.Pause;
        metrics.Click(intent);
        paused = !paused;
        metrics.Complete(intent);
    }

    public void SetOrbit(bool enabled) => Orbit = enabled;

    public void ToggleOrbit()
    {
        metrics.Click(Intent.Orbit);
        Orbit = !Orbit;
        metrics.Complete(Intent.Orbit);
    }

    public void SetSpeed(int speed)
    {
        if (Shared) return;
        if (speed is not (1 or 4 or 16)) throw new ArgumentOutOfRangeException(nameof(speed));
        metrics.Click(Intent.Speed);
        Speed = speed;
        metrics.Complete(Intent.Speed);
    }

    public void Select(Blessing power)
    {
        metrics.Click(Intent.Power);
        Power = power;
        Tools = false;
        metrics.Complete(Intent.Power);
    }

    public void Cancel()
    {
        if (!Tools && Power == null) return;
        metrics.Click(Intent.Cancel);
        Tools = false;
        Power = null;
        metrics.Complete(Intent.Cancel);
    }

    public bool Apply(int cell)
    {
        if (Shared || Power is not { } power) return false;
        var intent = power switch
        {
            Blessing.Rain => Intent.Rain,
            Blessing.Forest => Intent.Forest,
            Blessing.Village => Intent.Village,
            _ => throw new ArgumentOutOfRangeException(nameof(power))
        };
        metrics.Click(intent);
        if (cell < 0 || !World.Apply(power, cell))
        {
            metrics.Complete(intent, Failure.Invalid);
            return false;
        }
        Power = null;
        dirty = true;
        metrics.Complete(intent);
        Flush();
        return true;
    }

    public void RequestRestart()
    {
        if (Shared || ConfirmingRestart) return;
        metrics.Click(Intent.Restart);
        ConfirmingRestart = true;
    }

    public bool FinishRestart(bool confirm)
    {
        if (slot == null || !ConfirmingRestart) return false;
        ConfirmingRestart = false;
        if (!confirm)
        {
            metrics.Complete(Intent.Restart, Failure.Cancelled);
            return false;
        }
        if (Storage is PlanetStorage.Conflict or PlanetStorage.Unavailable)
        {
            metrics.Complete(Intent.Restart, Failure.Storage);
            return false;
        }
        try
        {
            var next = slot.ArchiveAndRestart(World);
            if (next == null)
            {
                Storage = PlanetStorage.Conflict;
                metrics.Complete(Intent.Restart, Failure.Invalid);
                return false;
            }
            World = next;
            Storage = PlanetStorage.Ready;
            due = 0;
            Speed = 1;
            paused = Tools = dirty = false;
            Power = null;
            metrics.Complete(Intent.Restart);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException)
        {
            // A failure to create an archive need not prevent saving the current Earth.
            metrics.Complete(Intent.Restart, Failure.Storage);
            return false;
        }
    }

    public void Flush()
    {
        if (slot == null || !dirty || Storage is PlanetStorage.Conflict or PlanetStorage.Unavailable) return;
        try
        {
            if (!slot.Save(World))
            {
                Storage = PlanetStorage.Conflict;
                metrics.Complete(Intent.Autosave, Failure.Invalid);
                return;
            }
            dirty = false;
            Storage = PlanetStorage.Ready;
            metrics.Complete(Intent.Autosave);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or NotSupportedException)
        {
            Storage = PlanetStorage.Retry;
            metrics.Complete(Intent.Autosave, Failure.Storage);
        }
    }
}
