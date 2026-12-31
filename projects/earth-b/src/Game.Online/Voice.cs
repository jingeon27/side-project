using System.Buffers.Binary;

namespace EarthB.Online;

public sealed record VoiceFrame(int PlayerId, int Sequence, byte[] Samples);

public static partial class Wire
{
    public const int VoiceRate = 16000, VoiceSamples = VoiceRate / 50, VoiceLimit = VoiceSamples + 9;
    private const byte VoiceType = 0x81;

    public static bool IsVoice(byte[] bytes) => bytes.Length != 0 && bytes[0] == VoiceType;

    public static byte[] Encode(VoiceFrame frame)
    {
        if (frame.Samples is not { Length: VoiceSamples } || frame.PlayerId < 0 || frame.Sequence < 1)
            throw new InvalidDataException("Invalid speech frame.");
        var data = new byte[VoiceLimit];
        data[0] = VoiceType;
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(1), frame.PlayerId);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(5), frame.Sequence);
        frame.Samples.CopyTo(data, 9);
        return data;
    }

    public static VoiceFrame ReadVoice(byte[] bytes)
    {
        if (bytes.Length != VoiceLimit || !IsVoice(bytes)) throw new InvalidDataException("Invalid speech frame.");
        var id = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(1));
        var sequence = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(5));
        if (id < 0 || sequence <= 0) throw new InvalidDataException("Invalid speaker or sequence.");
        return new VoiceFrame(id, sequence, bytes[9..]);
    }
}

// One independent 20 ms block per message. Loss of a block doesn't affect the next one.
public static class VoiceSample
{
    public static byte Compress(float amplitude)
    {
        var magnitude = Math.Min(32635, (int)(Math.Clamp(Math.Abs(amplitude), 0f, 1f) * 32768)) + 132;
        var exponent = System.Numerics.BitOperations.Log2((uint)magnitude) - 7;
        var fraction = magnitude >> (exponent + 3) & 15;
        return (byte)((amplitude < 0 ? 127 : 255) ^ ((exponent << 4) | fraction));
    }

    public static float Expand(byte code)
    {
        var value = ~code;
        var magnitude = (((value & 15) * 8 + 132) << ((value >> 4) & 7)) - 132;
        return ((value & 128) != 0 ? -magnitude : magnitude) / 32768f;
    }
}
