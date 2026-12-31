using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace EarthB.Presentation;

public enum Intent
{
    Create, Pin, Seek, Preview, Cancel, Branch, Compare, Return, Rebranch, Save, Restore,
    Export, Play, Pause, Speed, Language, Replay, Step, Switch, Sound, View, Autosave, Follow, Alternative,
    Toolkit, Orbit, Rotate, Zoom, Clouds, Rain, Forest, Village, History, Planet, Inspect, Fullscreen, Power, Explore, Move, Approach, Companion, Migration, Origins, Restart,
    Multiplayer, Host, Join, Leave, Invite, Visit, StopServer, Reconnect, Talk, VoiceMute, VoiceVolume, MutePeer,
    Weather, Observe, Resident, Habitat, Dive, Surface, Microscope, Specimen, Downstream, Waters
}

public enum Failure { None, Invalid, Storage, Corrupt, Unsupported, Cancelled, Network, Denied, Throttled }

// Closed Amplitude catalogue. The local builds have no network sender or persistent device identity.
public readonly struct Metric
{
    public string EventName { get; }
    public string Build => "prototype-1";
    public string Mode { get; }
    public string DurationBucket { get; }
    public bool? Success { get; }
    public Failure Error { get; }

    internal Metric(Intent intent, bool completed, Failure failure, long elapsed, bool replay)
    {
        EventName = "earth_" + intent.ToString().ToLowerInvariant() + (completed ? "_completed" : "_clicked");
        Mode = replay ? "replay" : "game";
        Error = failure;
        Success = completed ? failure == Failure.None : null;
        DurationBucket = !completed ? "none" : elapsed < 1000 ? "under_1s" : elapsed < 5000 ? "1_to_5s" : "5s_or_more";
    }
}

public sealed class Metrics
{
    private readonly Dictionary<(Intent, bool), int> counts = new();
    private readonly Dictionary<(Intent, Failure), int> results = new();
    private readonly Dictionary<Intent, long> starts = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Action<Metric>? send;
    private readonly bool replay;

    public Metrics(string? apiKey = null, bool consent = false, Action<Metric>? amplitude = null, bool replay = false)
    {
        this.replay = replay;
        if (consent && !string.IsNullOrWhiteSpace(apiKey)) send = amplitude;
    }

    public int Count(Intent intent, bool completed) => counts.TryGetValue((intent, completed), out var n) ? n : 0;

    public int Results(Intent intent, Failure result) => results.TryGetValue((intent, result), out var n) ? n : 0;

    public void Click(Intent intent)
    {
        starts[intent] = clock.ElapsedMilliseconds;
        Record(intent, false, Failure.None, 0);
    }

    public void Complete(Intent intent, Failure failure = Failure.None)
    {
        var duration = starts.TryGetValue(intent, out var start) ? clock.ElapsedMilliseconds - start : 0;
        starts.Remove(intent);
        results[(intent, failure)] = Results(intent, failure) + 1;
        Record(intent, true, failure, duration);
    }

    private void Record(Intent intent, bool completed, Failure failure, long duration)
    {
        counts[(intent, completed)] = Count(intent, completed) + 1;
        if (send == null) return;
        try { send(new Metric(intent, completed, failure, duration, replay)); }
        catch (Exception) { /* An optional metrics sink cannot interrupt a save or a simulation tick. */ }
    }
}
