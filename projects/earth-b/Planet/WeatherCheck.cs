using EarthB.Presentation;
using EarthB.Session;
using Godot;

namespace EarthB.Planet;

public partial class Earth
{
    // The camera visits live weather in a temporary world. No patched maps, sky overrides or saves.
    private void VerifyWeather(int frame)
    {
        var world = game.World;
        void At(int tick)
        {
            if (game.Paused) Tap(Key.Space);
            AdvanceTo(tick);
            Tap(Key.Space);
            Check(game.Paused && world.Tick == tick, "sample clock");
        }
        void Local(string name, SkyKind expected)
        {
            var sky = world.WeatherAt(Home);
            Check(meadow?.Cell == Home && sky.Kind == expected, name);
            Check(Math.Abs(sky.SnowPack - meadow!.SnowCover) < .02f, "snow cover at " + name);
            GD.Print($"Korea {world.Tick} {sky.Kind} {sky.Temperature:F1}°C snow={sky.SnowPack:F2}");
            Snap(name);
        }
        if (frame == 5)
        {
            At(8);
            Tap(Key.X);
            Check(world.WeatherAt(orbit.Selected).Kind == SkyKind.Storm, "find storm");
            Tap(Key.G);
            return;
        }
        if (frame >= 16 && frame <= 100 && (frame - 16) % 12 == 0)
        {
            var index = (frame - 16) / 12;
            var kind = WeatherRoute[index];
            Check(world.Tick == 8 && game.Paused && meadow != null, "inspection keeps time");
            var air = world.WeatherAt(meadow!.Cell);
            GD.Print($"Tour {kind}, cell {meadow.Cell}, {air.Kind} rain={meadow.Rain:F2} snow={meadow.Snow:F2}");
            Check(air.Kind == kind && metrics.Results(Intent.Weather, Failure.None) == index + 1, "tour " + kind);
            var frozen = kind is SkyKind.Snow or SkyKind.Blizzard;
            Check(Math.Abs(air.Precipitation - (frozen ? meadow.Snow : meadow.Rain)) < .02f &&
                (frozen ? meadow.Rain : meadow.Snow) == 0, "phase " + kind);
            Snap("weather-" + kind.ToString().ToLowerInvariant());
            if (index == 7) Tap(Key.Tab);
            else Tap(Key.X);
            return;
        }
        switch (frame)
        {
            case 104:
                Check(game.Tools, "weather details");
                Snap("weather-tools");
                Tap(Key.Tab);
                Tap(Key.X);
                Tap(Key.Escape);
                Check(metrics.Results(Intent.Weather, Failure.Cancelled) == 1, "cancel tour");
                At(44);
                Tap(Key.I);
                Travel(Home);
                break;
            case 121:
                Local("thunderstorm", SkyKind.Storm);
                Check(sounds.Playing && meadow!.Rain > .8f, "rain sound");
                At(76);
                break;
            case 185:
                Local("morning-mist", SkyKind.Fog);
                At(300);
                break;
            case 248:
                Local("winter", SkyKind.Snow);
                Check(meadow is { Snow: > .85f, Rain: 0, SnowCover: > .14f }, "accumulation");
                At(308);
                break;
            case 307:
                Local("whiteout", SkyKind.Blizzard);
                At(360);
                break;
            case 368:
                Local("thaw", SkyKind.Rain);
                Check(meadow is { SnowCover: 0, Rain: > 0, Snow: 0 } && metrics.Count(Intent.Power, false) == 0, "natural thaw");
                Tap(Key.G);
                Tap(Key.C);
                orbit.CenterOn(Orbit.PositionAt(-62, -5));
                orbit.Zoom(3.6f);
                elapsed = 162;
                break;
            case 414:
                Snap("amazon");
                orbit.CenterOn(Orbit.PositionAt(-46, 68));
                orbit.Zoom(-1.6f);
                elapsed = 157;
                break;
            case 448:
                Snap("glaciers");
                Tap(Key.C);
                orbit.CenterOn(Orbit.PositionAt(-102, 61));
                orbit.Reset();
                elapsed = 16;
                break;
            case 488:
                Snap("aurora");
                At(677);
                Travel(FindWeather(SkyKind.Dust));
                break;
            case 500:
                Check(meadow?.Habitat == Biome.Desert, "desert dust");
                Snap("sandstorm");
                Travel(FindWeather(SkyKind.Snow));
                break;
            case 512:
                Check(meadow is { Habitat: Biome.Boreal, SnowCover: > .5f }, "boreal snow");
                Snap("snowfall");
                Tap(Key.Space);
                Tap(Key.P);
                break;
            case 628:
                Tap(Key.Space);
                var marks = meadow!.FindChildren("Tracks*", "MultiMeshInstance3D", owned: false)
                    .OfType<MultiMeshInstance3D>().Where(item => item.Visible)
                    .Sum(item => item.Multimesh.VisibleInstanceCount);
                GD.Print($"Snow tracks {marks} at {world.Tick}.");
                Check(meadow.Following && marks > 0, "walking through snow");
                Snap("hoofprints");
                Tap(Key.P);
                var north = Enumerable.Range(0, 13 * Biosphere.Width)
                    .Where(i => world.Terrain.Habitable(i) && world.WeatherAt(i).Kind == SkyKind.Clear)
                    .OrderBy(i => world.WeatherAt(i).Cover + world.WeatherAt(i).Fog + i / 2000f)
                    .First();
                Travel(north);
                elapsed = 151;
                break;
            case 640:
                meadow!.Drag(new Vector2(94, -64));
                break;
            case 646:
                Snap("polar-night");
                var cold = FindWeather(SkyKind.Snow);
                Check(cold >= 0, "cold target");
                Tap(Key.R);
                UsePower(cold);
                Check(world.WeatherAt(cold) is { Precipitation: 1, Kind: SkyKind.Snow or SkyKind.Blizzard }, "cold blessing");
                var saved = new PlanetSlot(Path.Combine(scratch!.FullName, "planet.eb")).Open();
                for (var i = 0; i < 8192; i++)
                    Check(saved.WeatherAt(i).Equals(world.WeatherAt(i)), "saved climate");
                GD.Print("EARTH B WEATHER PASS: 8 skies, tour, ground, accumulated snow, melt, cold intervention and 8192 restored observations.");
                CloseGame();
                break;
        }
    }
}
