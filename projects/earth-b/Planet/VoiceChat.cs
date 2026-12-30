using EarthB.Online;
using Godot;

namespace EarthB.Planet;

// Godot resources belong to the main thread. The socket worker sees only short, independent blocks.
internal sealed class VoiceChat(Node owner)
{
    private const string InputBus = "EarthBVoiceInput";
    private readonly Dictionary<int, Speaker> speakers = new();
    private readonly HashSet<int> muted = new();
    private AudioStreamPlayer? microphone;
    private AudioEffectCapture? samples;
    private VoiceEncoder? encoder;
    private double quietUntil;
    private int volume = 75;
    public bool Talking => encoder != null;
    public int Volume => volume;
    public int LastVolume { get; private set; } = 75;
    public bool IsMuted(int id) => muted.Contains(id);
    public bool Hearing(int id, double now) => speakers.TryGetValue(id, out var voice) && voice.AudibleUntil > now;
    public bool HasInput(double now) => Talking && quietUntil > now;

    public void SetVolume(int value)
    {
        volume = Math.Clamp(value, 0, 100);
        if (volume > 0) LastVolume = volume;
        foreach (var voice in speakers.Values)
        {
            if (volume == 0) voice.Silence();
            else voice.Player.VolumeLinear = volume / 100f;
        }
    }

    public void TogglePeer(int id)
    {
        if (!muted.Remove(id))
        {
            muted.Add(id);
            if (speakers.TryGetValue(id, out var voice)) voice.Silence();
        }
    }

    public bool Begin()
    {
        if (Talking) return true;
        var rate = (int)AudioServer.GetMixRate();
        if (rate is < 8000 or > 384000 || AudioServer.GetDriverName() == "Dummy") return false;
        if (microphone == null)
        {
            // Effects receive input before the muted bus fader. Never play our own microphone back.
            var bus = AudioServer.BusCount;
            AudioServer.AddBus();
            AudioServer.SetBusName(bus, InputBus);
            AudioServer.SetBusMute(bus, true);
            samples = new AudioEffectCapture { BufferLength = .18f };
            AudioServer.AddBusEffect(bus, samples);
            microphone = new AudioStreamPlayer { Bus = InputBus, Stream = new AudioStreamMicrophone() };
            owner.AddChild(microphone);
        }
        samples!.ClearBuffer();
        encoder = new VoiceEncoder(rate);
        microphone.Play();
        return true;
    }

    public void End()
    {
        if (!Talking) return;
        encoder = null;
        microphone!.Stop();
        samples!.ClearBuffer();
        quietUntil = 0;
    }

    public bool Capture(PlanetClient client, double now)
    {
        if (encoder == null) return false;
        var count = samples!.GetFramesAvailable();
        if (count == 0) return false;
        if (count > AudioServer.GetMixRate() * .12)
        {
            // Skip a backlog after loading terrain rather than sending old speech.
            samples.ClearBuffer();
            encoder = new VoiceEncoder((int)AudioServer.GetMixRate());
            return false;
        }
        var active = false;
        foreach (var sample in samples.GetBuffer(count))
        {
            if (Mathf.Abs(sample.X) + Mathf.Abs(sample.Y) > .006f) quietUntil = now + .32;
            if (encoder.Push(sample.X, sample.Y) is { } frame && HasInput(now))
                active |= client.SendVoice(frame);
        }
        return active;
    }

    public void Listen(PlanetClient client, ServerPacket room, double now)
    {
        while (client.TryReadVoice(out var frame))
        {
            if (volume == 0 || frame.PlayerId == room.Self || muted.Contains(frame.PlayerId) ||
                !room.Players.Any(p => p.Id == frame.PlayerId)) continue;
            if (!speakers.TryGetValue(frame.PlayerId, out var voice))
                speakers[frame.PlayerId] = voice = new Speaker(owner, volume);
            voice.Push(frame, now);
        }
        foreach (var voice in speakers.Values) voice.Drain(now);
    }

    public void Roster(Peer[] players)
    {
        foreach (var id in speakers.Keys.Where(id => !players.Any(p => p.Id == id)).ToArray())
        {
            speakers[id].Remove();
            speakers.Remove(id);
        }
        muted.RemoveWhere(id => !players.Any(p => p.Id == id));
    }

    public void Clear()
    {
        End();
        foreach (var voice in speakers.Values) voice.Remove();
        speakers.Clear();
        muted.Clear();
    }

    public void Shutdown()
    {
        Clear();
        if (microphone == null) return;
        var bus = AudioServer.GetBusIndex(InputBus);
        if (bus > 0) AudioServer.RemoveBus(bus);
        microphone = null;
        samples = null;
    }

    // A separate short prebuffer per participant absorbs small variations in arrival time.
    private sealed class Speaker
    {
        public readonly AudioStreamPlayer Player;
        public double AudibleUntil { get; private set; }
        private readonly Queue<VoiceFrame> queue = new();
        private readonly Vector2[] pcm = new Vector2[Wire.VoiceSamples];
        private AudioStreamGeneratorPlayback? stream;
        private double started;
        private int latest;

        public Speaker(Node owner, int volume)
        {
            Player = new AudioStreamPlayer
            {
                Stream = new AudioStreamGenerator { MixRate = Wire.VoiceRate, BufferLength = .11f },
                VolumeLinear = volume / 100f
            };
            owner.AddChild(Player);
        }

        public void Push(VoiceFrame frame, double now)
        {
            if (frame.Sequence <= latest) return;
            if (queue.Count == 0) started = now;
            latest = frame.Sequence;
            if (queue.Count >= 5) queue.Dequeue();
            queue.Enqueue(frame);
        }

        public void Drain(double now)
        {
            if (queue.Count == 0)
            {
                if (stream != null && now > AudibleUntil) Silence();
                return;
            }
            if (stream == null)
            {
                if (queue.Count < 3 && now - started < .05) return;
                Player.Play();
                stream = (AudioStreamGeneratorPlayback)Player.GetStreamPlayback();
            }
            while (queue.Count > 0 && stream.CanPushBuffer(pcm.Length))
            {
                var block = queue.Dequeue().Samples;
                for (var i = 0; i < pcm.Length; i++)
                {
                    var value = VoiceSample.Expand(block[i]);
                    pcm[i] = new Vector2(value, value);
                }
                if (stream.PushBuffer(pcm)) AudibleUntil = now + .34;
            }
        }

        public void Silence()
        {
            queue.Clear();
            AudibleUntil = 0;
            if (stream != null) Player.Stop();
            stream = null;
        }

        public void Remove()
        {
            Silence();
            Player.QueueFree();
        }
    }
}
