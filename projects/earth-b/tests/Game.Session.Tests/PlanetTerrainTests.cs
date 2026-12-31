using EarthB.Session;

namespace EarthB.Tests;

public sealed class PlanetTerrainTests
{
    [Theory]
    [InlineData(127.97, 37.97, 50, 2000)]
    [InlineData(86.925, 27.988, 5000, 8900)]
    [InlineData(-149.0, 0, -6800, -2800)]
    [InlineData(0, 90, -6000, -2000)]
    [InlineData(0, -90, 2200, 3500)]
    public void CoordinatesIdentifyKoreaTheHimalayasThePacificAndThePoles(
        double longitude, double latitude, float low, float high)
    {
        Assert.InRange(PlanetTerrain.Elevation(longitude, latitude), low, high);
    }

    [Fact]
    public void DatelineAndPolesDoNotIntroduceCracks()
    {
        for (var lat = -90; lat <= 90; lat++)
            Assert.Equal(PlanetTerrain.Elevation(-180, lat), PlanetTerrain.Elevation(180, lat));
        foreach (var lat in new[] { -90, 90 })
            Assert.Equal(PlanetTerrain.Elevation(-125, lat), PlanetTerrain.Elevation(72, lat));
    }

    [Fact]
    public void APointBetweenFourCentersUsesAllFourSamples()
    {
        const double offset = 1.0 / 24;
        var average = (PlanetTerrain.Elevation(86 - offset, 28 + offset)
            + PlanetTerrain.Elevation(86 + offset, 28 + offset)
            + PlanetTerrain.Elevation(86 - offset, 28 - offset)
            + PlanetTerrain.Elevation(86 + offset, 28 - offset)) / 4;
        Assert.Equal(average, PlanetTerrain.Elevation(86, 28));
    }

    [Fact]
    public void CellCentersUseTheSameGeographyForEverySeed()
    {
        var a = new PlanetTerrain(7);
        var b = new PlanetTerrain(83);
        for (var y = 0; y < Biosphere.Height; y++)
        for (var x = 0; x < Biosphere.Width; x++)
        {
            var cell = y * Biosphere.Width + x;
            var meters = PlanetTerrain.Elevation((x + .5) * 360 / Biosphere.Width - 180,
                90 - (y + .5) * 180 / Biosphere.Height);
            var height = Math.Clamp(meters / (meters > 0 ? 5000 : 6500), -1, 1);
            Assert.Equal(height, a.HeightAt(cell));
            Assert.Equal(height, b.HeightAt(cell));
            if (height <= 0 || height >= .63 || y is < 7 or >= 57)
            {
                Assert.False(a.Habitable(cell));
                Assert.Equal(0, a.Fertility(cell));
            }
        }
        var korea = 18 * Biosphere.Width + 109;
        Assert.True(a.Habitable(korea));
        Assert.InRange(a.Fertility(korea), 40, 100);
    }
}
