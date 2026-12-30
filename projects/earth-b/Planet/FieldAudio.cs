using Godot;

namespace EarthB.Planet;

// Keep only the audible loops running. A short crossfade joins regions and weather changes.
internal sealed class FieldAudio(Node owner)
{
    private readonly Dictionary<string, AudioStreamPlayer> channels = new();
    public bool Muted { get; set; }
    internal bool Playing => channels.Values.Any(player => player.Playing && player.VolumeLinear > .001f);

    public void Stop()
    {
        foreach (var player in channels.Values)
        {
            player.Stop();
            player.Stream = null;
        }
        channels.Clear();
    }

    public void Mix(Biome? climate, float showers, float dt)
    {
        var volume = !Muted && climate.HasValue ? .68f : 0;
        var rain = climate == Biome.Alpine ? 0 : showers;
        var breeze = climate switch
        {
            Biome.Savanna => .62f,
            Biome.Boreal => .52f,
            Biome.Alpine or Biome.Desert => 1,
            _ => .13f
        };
        var dry = volume * (1 - .75f * rain);
        Blend("wind", dry * breeze);
        Blend("jungle", climate == Biome.Rainforest ? dry : 0);
        Blend("meadow", climate is Biome.Rainforest or Biome.Alpine or Biome.Desert ? 0 : dry * (1 - .64f * breeze));
        Blend("rain", volume * rain);

        void Blend(string id, float target)
        {
            if (!channels.TryGetValue(id, out var player))
            {
                if (target <= 0) return;
                var track = GD.Load<AudioStreamOggVorbis>("res://Audio/" + id + ".ogg");
                if (track == null) return;
                player = new AudioStreamPlayer { Stream = track, VolumeDb = -80 };
                owner.AddChild(player);
                channels[id] = player;
            }
            if (!player.Playing && target <= 0) return;
            if (!player.Playing) player.Play();
            var volume = Mathf.MoveToward(player.VolumeLinear, target, dt * (Muted ? 16 : .97f));
            if (volume <= .0002f && target <= 0)
            {
                player.Stop();
                player.VolumeDb = -80;
                return;
            }
            player.VolumeLinear = volume;
        }
    }
}
