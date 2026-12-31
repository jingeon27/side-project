using EarthB.Presentation;
using EarthB.Session;

namespace EarthB.Planet;

public partial class Earth
{
    private static readonly SkyKind[] WeatherRoute =
    [
        SkyKind.Storm, SkyKind.Snow, SkyKind.Blizzard, SkyKind.Fog,
        SkyKind.Dust, SkyKind.Rain, SkyKind.Clear, SkyKind.Cloudy
    ];

    private int nextWeather, requestedWeather;

    // Visit real conditions on land the player can enter. A broad front has a better
    // chance of still being there after the camera flight than an isolated edge cell.
    private int FindWeather(SkyKind kind)
    {
        var world = game.World;
        const int width = Biosphere.Width;
        var best = -1;
        var bestScore = float.MinValue;
        for (var i = 0; i < width * Biosphere.Height; i++)
        {
            if (!world.Terrain.Habitable(i)) continue;
            var sky = world.WeatherAt(i);
            if (sky.Kind != kind) continue;
            var habitat = Ecoregions.At(world, i);
            var latitude = 90 - (i / width + .5f) * 180 / Biosphere.Height;
            var score = kind switch
            {
                SkyKind.Storm => sky.Precipitation + (1014 - sky.Pressure) / 24 +
                    (habitat == Biome.Rainforest ? .65f : 0),
                // Keep snow in the northern conifer belt when possible, and blizzards on high ground.
                SkyKind.Snow => sky.Precipitation + sky.SnowPack +
                    (habitat == Biome.Boreal ? latitude > 0 ? 1.4f : .45f : 0),
                SkyKind.Blizzard => sky.Precipitation + sky.SnowPack + (habitat == Biome.Alpine ? .85f : 0),
                SkyKind.Fog => sky.Fog + world.Moisture[i] / 150f + (habitat == Biome.Meadow ? .6f : 0),
                SkyKind.Dust => 1 - world.Moisture[i] / 26f + (habitat == Biome.Desert ? 1 : 0),
                SkyKind.Rain => sky.Precipitation + (habitat == Biome.Savanna ? .65f : 0),
                SkyKind.Clear => 1 - sky.Cover - sky.Fog + (habitat == Biome.Meadow ? .55f : 0),
                _ => sky.Cover + (habitat == Biome.Boreal ? .55f : 0)
            };
            // Avoid taking a forest tour to the Antarctic ice sheet.
            if (latitude < -66.5f && habitat != Biome.Alpine) score -= 2;
            var row = i - i % width;
            if (world.WeatherAt(i - width).Kind == kind) score += .2f;
            if (world.WeatherAt(i + width).Kind == kind) score += .2f;
            if (world.WeatherAt(row + (i + width - 1) % width).Kind == kind) score += .2f;
            if (world.WeatherAt(row + (i + 1) % width).Kind == kind) score += .2f;
            if (score <= bestScore) continue;
            bestScore = score;
            best = i;
        }
        return best;
    }

    private void VisitWeather()
    {
        metrics.Click(Intent.Weather);
        for (var step = 0; step < WeatherRoute.Length; step++)
        {
            var index = (nextWeather + step) % WeatherRoute.Length;
            var cell = FindWeather(WeatherRoute[index]);
            if (cell < 0) continue;
            requestedWeather = index;
            if (meadow != null)
            {
                // Travel records the outcome only when the terrain is ready or the player cancels.
                Travel(cell, Intent.Weather);
                return;
            }
            game.Cancel();
            orbit.FrameSite(cell);
            cameraUntil = clock + 12;
            WeatherArrived();
            metrics.Complete(Intent.Weather);
            return;
        }
        Say(T("지금은 탐방할 육지가 없습니다.", "No land is available for a weather tour."));
        metrics.Complete(Intent.Weather, Failure.Invalid);
    }

    private void WeatherArrived()
    {
        nextWeather = (requestedWeather + 1) % WeatherRoute.Length;
        Say(meadow == null
            ? T("X  다음 날씨     G  지상 내려가기", "X  Next weather     G  Descend")
            : T("X  다음 날씨     N  다음 생태계", "X  Next weather     N  Next biome"), 3.5);
    }
}
