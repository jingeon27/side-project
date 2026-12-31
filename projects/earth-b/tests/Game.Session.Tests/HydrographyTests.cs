using EarthB.Session;

namespace EarthB.Tests;

public sealed class HydrographyTests
{
    [Fact]
    public void WaterAndIceShareTheNativeElevationGrid()
    {
        var data = Hydrography.ReadGrid();
        Assert.Equal(PlanetTerrain.Width, Hydrography.Width);
        Assert.Equal(PlanetTerrain.Height, Hydrography.Height);
        Assert.Equal(2 * PlanetTerrain.Relief.Length, data.Length);
        Assert.Equal("C1AAA9EEB0F39AC5CEABFB5A8E2255B0000CB4B919D17A335E21A58AADD1F7BD",
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)));
        static int At(double lon, double lat) => 2 * ((int)((90 - lat) * 12) * Hydrography.Width + (int)((180 + lon) * 12));
        Assert.Equal(255, data[At(-87, 47.5)]); // Lake Superior
        Assert.Equal(255, data[At(-42, 75) + 1]); // Greenland
        Assert.Equal(0, data[At(-149, 0)]); // Open ocean is not a river.
        Assert.Equal(0, data[At(13, 24)]); // Sahara
        Assert.Equal(0, data[At(13, 24) + 1]);
        Assert.True(data[At(-80, 40)] > 0);
    }

    [Fact]
    public void RiverCatchmentsCarryOverToTheSoilGrid()
    {
        var water = Enumerable.Range(0, Biosphere.Width * Biosphere.Height).Select(Hydrography.Freshwater).ToArray();
        Assert.All(water, amount => Assert.InRange(amount, 0f, 1f));
        Assert.InRange(water[2413], .2f, .32f);
        Assert.Equal(1f, water[4266]); // Amazon
        Assert.Equal(0f, water[3012]); // Sahara
        Assert.InRange(water[2762], .18f, .4f); // Lower Nile
        Assert.Equal(0f, water[4107]); // Pacific
    }
}
