using System.Text.Json;
using EarthB.Core;
using EarthB.Learning;

namespace EarthB.Experiments;

// A replay is a self-contained, read-only film. Checkpoints are separate exact engine states.
internal sealed class Replay
{
    private readonly World world;
    private readonly Trial trial;
    private readonly Learner[] policies;
    private readonly string folder;
    private readonly string name;
    private readonly List<object> frames = new(Study.Ticks + 1);
    private readonly int[] wet;

    public Replay(string folder, World world, Trial trial, Learner[] policies)
    {
        this.world = world;
        this.trial = trial;
        this.policies = policies;
        this.folder = folder;
        name = $"{trial.Condition}-{trial.Episode}";
        wet = Enumerable.Range(0, world.Cells.Count).Where(i => world.Cells[i].Wet).ToArray();
        Directory.CreateDirectory(Path.Combine(folder, "snapshot"));
        if (!trial.Baseline)
        {
            // Evaluation never updates the policy. One shared table is enough for all its checkpoints.
            using var writer = new BinaryWriter(File.Create(Path.Combine(folder, "snapshot", name + ".policy")));
            writer.Write(policies.Length);
            foreach (var learner in policies) learner.Write(writer);
        }
        Capture(null);
    }

    public void Capture(TickResult? result)
    {
        var cells = world.Cells.Select((c, i) => new { cell = i, c.Stage, c.Grain, c.Count })
            .Where(c => c.Count != 0).ToArray();
        var people = world.People.Select(p =>
        {
            var decision = result?.Actions[p.Id] ?? default;
            var state = decision.Observation.State;
            var scores = result == null || trial.Baseline ? Array.Empty<float>()
                : Enumerable.Range(0, 8).Select(a => policies[p.Id].Value(state, (Act)a)).ToArray();
            return new
            {
                p.Id, p.Cell, p.Satiety, carried = p.Bag.Count,
                action = result == null ? -1 : (int)decision.Action,
                decision.Success, decision.Reward, state, decision.Observation.Mask, scores
            };
        }).ToArray();
        frames.Add(new { world.Tick, wet, cells, people, events = result?.Events ?? Array.Empty<Fact>() });
        if (world.Tick % 32 != 0) return;
        using var writer = new BinaryWriter(File.Create(Path.Combine(folder, "snapshot", $"{name}-{world.Tick}.bin")));
        world.Write(writer);
    }

    public void Save(int repeated, int hungryTicks)
    {
        using var stream = File.Create(Path.Combine(folder, $"replay-{name}.json"));
        JsonSerializer.Serialize(stream, new
        {
            version = 1, world.Seed, world.Episode, trial.Condition, world.Size, population = world.People.Count,
            repeated, hungryTicks, engine = World.Version, policy = Learner.Version, random = Draw.Version,
            world.Growth, world.Delay, frames
        }, Study.Json);
    }
}
