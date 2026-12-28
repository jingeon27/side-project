using EarthB.Core;
using EarthB.Learning;

namespace EarthB.Tests;

public sealed class LearningTests
{
    private static readonly Observation WaitOnly = new(0, 1 << (int)Act.Wait);

    [Fact]
    public void DelayedUpdatesAndTerminalUseTheActualNextAction()
    {
        var learner = new Learner();
        var eat = new Observation(1, 1 << (int)Act.Eat);
        Assert.Equal(Act.Wait, learner.Choose(WaitOnly, 11, 1, 0, 0, 0, true));
        learner.Reward(1, false);
        Assert.Equal(0f, learner.Value(0, Act.Wait));
        Assert.Equal(Act.Eat, learner.Choose(eat, 11, 1, 1, 0, 0, true));
        Assert.Equal(.05f, learner.Value(0, Act.Wait));
        learner.Reward(0, false);
        learner.Choose(WaitOnly, 11, 1, 2, 0, 0, true);
        const float decay = .99f * .95f;
        const float first = .05f + .05f * .99f * .05f * decay;
        Assert.Equal(first, learner.Value(0, Act.Wait), 6);
        learner.Reward(-1, true);
        var delta = -1 - first;
        Assert.Equal(first + .05f * delta * (1 + decay * decay), learner.Value(0, Act.Wait), 6);
        var second = .05f * .99f * .05f + .05f * delta * decay;
        Assert.Equal(second, learner.Value(1, Act.Eat), 6);
        learner.Choose(WaitOnly, 11, 2, 0, 0, 0, true);
        learner.Reward(1, true);
        Assert.Equal(second, learner.Value(1, Act.Eat), 6);
        Assert.Throws<InvalidOperationException>(() => learner.Reward(1, true));
    }

    [Fact]
    public void ACheckpointPreservesTracesAndPendingRewardAndEvaluationIsReadOnly()
    {
        var learner = new Learner();
        var choices = new Observation(45, 0xff);
        for (var tick = 0; tick < 36; tick++)
        {
            learner.Choose(choices, 11, 2, tick, 0, .3, true);
            learner.Reward(.3f, false);
        }
        var before = Serialize(learner);
        var copy = Learner.Read(new BinaryReader(new MemoryStream(before)));
        for (var tick = 0; tick < 64; tick++) learner.Choose(choices, 11, 3, tick, 0, 0, false);
        Assert.Equal(before, Serialize(learner));
        Assert.Equal(learner.Choose(choices, 11, 2, 36, 0, .1, true), copy.Choose(choices, 11, 2, 36, 0, .1, true));
        learner.Reward(1, true);
        copy.Reward(1, true);
        Assert.Equal(Serialize(learner), Serialize(copy));
        Assert.Throws<EndOfStreamException>(() => Learner.Read(new BinaryReader(new MemoryStream(before[..^1]))));
    }

    [Fact]
    public void BaselinesAndImitationNeverChooseImpossibleActionsOrCopyParentalValues()
    {
        var options = new Observation(2, (1 << (int)Act.Wait) | (1 << (int)Act.Pick) | (1 << (int)Act.Eat));
        Assert.Equal(Act.Eat, Baseline.Choose(options, 1, 0, 0, 0, true));
        Assert.Equal(Act.Pick, Baseline.Choose(new(0, 16 | 128), 1, 0, 0, 0, true));
        var data = Enumerable.Range(0, 80).Select(i => (i % 2 == 0 ? options : new Observation(3, options.Mask),
            i % 2 == 0 ? Act.Pick : Act.Eat)).Append((WaitOnly, Act.Wait)).ToArray();
        var direct = new Demonstration(data, 1, 2, false);
        var shuffled = new Demonstration(data, 1, 2, true);
        Assert.Equal(0, direct.Changed);
        Assert.InRange(shuffled.Changed, 1, 80);
        Assert.Equal(Act.Wait, shuffled.Sample(WaitOnly, 1, 1, 1, 1, 1));
        Assert.Null(direct.Sample(options, 1, 1, 1, 1, 0));
        Assert.Null(direct.Sample(new(33, options.Mask), 1, 1, 1, 1, 1));
        var child = new Learner();
        Assert.Equal(0f, child.Value(options.State, Act.Pick));
        var copied = direct.Sample(options, 1, 1, 1, 1, 1);
        Assert.Equal(Act.Pick, copied);
        Assert.Equal(Act.Pick, child.Choose(options, 1, 1, 1, 1, .3, true, copied));
        child.Reward(-.25f, true);
        Assert.Equal(-.0125f, child.Value(options.State, Act.Pick), 6);
        Assert.Equal(0f, child.Value(options.State, Act.Eat));
    }

    private static byte[] Serialize(Learner learner)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        learner.Write(writer);
        return stream.ToArray();
    }
}
