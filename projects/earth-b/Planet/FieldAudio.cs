using Godot;
using EarthB.Session;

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
            player.QueueFree();
        }
        channels.Clear();
    }

    private float ambience = 1;

    public void Mix(Meadow? meadow, Biosphere world, float time, float dt, bool talking, bool submerged)
    {
        var climate = meadow?.Habitat;
        ambience = Mathf.MoveToward(ambience, talking ? .31f : 1, (talking ? 5 : 1.5f) * dt);
        var volume = !Muted && climate.HasValue ? .63f * ambience : 0;
        var weather = meadow == null ? default : world.WeatherAt(meadow.Cell);
        var rain = meadow?.Rain ?? 0;
        var snow = meadow?.Snow ?? 0;
        var wind = Mathf.SmoothStep(3, 16, new Vector2(weather.WindX, weather.WindZ).Length());
        var evening = Mathf.SmoothStep(.28f, .91f, .5f - .5f * Mathf.Cos(time * Mathf.Tau / 240));
        var warm = Mathf.SmoothStep(1, 17, weather.Temperature);
        var breeze = climate switch
        {
            Biome.Savanna => .62f,
            Biome.Boreal => .52f,
            Biome.Alpine or Biome.Desert => 1,
            _ => .13f
        };
        var dry = volume * (1 - .76f * Mathf.Max(rain, snow));
        var birds = dry * (.17f + .83f * warm) * (1 - .87f * evening);
        Blend("wind", dry * Mathf.Lerp(breeze, 1, wind * .81f));
        Blend("jungle", climate == Biome.Rainforest ? birds : 0);
        Blend("meadow", climate is Biome.Rainforest or Biome.Alpine or Biome.Desert ? 0 : birds * (1 - .64f * breeze));
        Blend("rain", volume * rain);
        Blend("thunder", weather.Kind == SkyKind.Storm ? volume * .87f : 0);
        Blend("snow", volume * snow * (.48f + wind * .5f));
        Blend("shore", submerged && !Muted ? ambience * .39f : dry * (meadow?.ShoreProximity ?? 0) * (.25f + .29f * warm));
        if (channels.TryGetValue("shore", out var water))
            water.PitchScale = Mathf.MoveToward(water.PitchScale, submerged ? .47f : 1, dt * 1.28f);
        Blend("fire", dry * (meadow?.CampProximity ?? 0) * (.61f + .28f * evening));
        Blend("evening", dry * evening * warm * .57f * (1 - wind * .54f));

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
