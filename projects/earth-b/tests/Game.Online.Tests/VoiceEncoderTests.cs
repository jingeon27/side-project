using EarthB.Online;

namespace EarthB.Tests;

public sealed class VoiceEncoderTests
{
    [Theory]
    [InlineData(44100)]
    [InlineData(48000)]
    [InlineData(96000)]
    [InlineData(8000)]
    public void DeviceClockProducesFiftyIndependentBlocks(int rate)
    {
        var encoder = new VoiceEncoder(rate);
        var blocks = new List<byte[]>();
        for (var i = 0; i < rate; i++)
        {
            var sample = (float)(.4 * Math.Sin(2 * Math.PI * 430 * i / rate));
            if (encoder.Push(sample, sample) is { } data) blocks.Add(data);
        }
        Assert.Equal(50, blocks.Count);
        Assert.Equal(50, blocks.Distinct().Count());
        Assert.All(blocks, block =>
        {
            Assert.Equal(Wire.VoiceSamples, block.Length);
            Assert.InRange(Math.Sqrt(block.Average(b => Math.Pow(VoiceSample.Expand(b), 2))), .24, .32);
        });
    }

    [Fact]
    public void ANewPressDoesNotReplayAPartialBlock()
    {
        var before = new VoiceEncoder(16000);
        for (var i = 0; i < 319; i++) Assert.Null(before.Push(.7f, 0));
        var after = new VoiceEncoder(16000);
        for (var i = 0; i < 319; i++) Assert.Null(after.Push(0, 0));
        Assert.All(after.Push(0, 0)!, b => Assert.Equal(0f, VoiceSample.Expand(b)));
    }
}
