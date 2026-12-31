namespace EarthB.Online;

// AudioEffectCapture provides stereo at the engine's mix rate. Keep fractional time across buffer
// boundaries, so even 44.1 kHz devices send exactly fifty 20 ms packets per second.
public sealed class VoiceEncoder
{
    private readonly int rate;
    private int filled, phase;
    private float sum, previous, filtered;
    private readonly byte[] block = new byte[Wire.VoiceSamples];

    public VoiceEncoder(int sampleRate)
    {
        if (sampleRate is < 8000 or > 384000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
        rate = sampleRate;
    }

    public byte[]? Push(float left, float right)
    {
        var value = Math.Clamp((left + right) * .5f, -1f, 1f);
        var remaining = Wire.VoiceRate;
        byte[]? completed = null;
        while (remaining > 0)
        {
            var count = Math.Min(rate - phase, remaining);
            sum += value * count;
            phase += count;
            remaining -= count;
            if (phase != rate) continue;
            var sample = sum / rate;
            filtered = .975f * filtered + sample - previous;
            previous = sample;
            block[filled++] = VoiceSample.Compress(filtered);
            phase = 0;
            sum = 0;
            if (filled == block.Length)
            {
                completed = block.ToArray();
                filled = 0;
            }
        }
        return completed;
    }
}
