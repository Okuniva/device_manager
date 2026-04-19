using EmulatorManager.Core.Helpers;

namespace EmulatorManager.Tests;

public class CoordinateParserTests
{
    [Theory]
    [InlineData("43.2220, 76.8512", 43.2220, 76.8512)]
    [InlineData("43.2220,76.8512", 43.2220, 76.8512)]
    [InlineData(" 43.2220 , 76.8512 ", 43.2220, 76.8512)]
    [InlineData("-33.8688, 151.2093", -33.8688, 151.2093)]
    [InlineData("55.755800, 37.617300", 55.7558, 37.6173)]
    [InlineData("0, 0", 0, 0)]
    [InlineData("90, 180", 90, 180)]
    [InlineData("-90, -180", -90, -180)]
    public void TryParse_ValidInput_ReturnsTrue(string input, double expectedLat, double expectedLon)
    {
        var result = CoordinateParser.TryParse(input, out var lat, out var lon);

        Assert.True(result);
        Assert.Equal(expectedLat, lat, 4);
        Assert.Equal(expectedLon, lon, 4);
    }

    [Theory]
    [InlineData("43.2220°, 76.8512°", 43.2220, 76.8512)]
    public void TryParse_DegreeSymbol_Stripped(string input, double expectedLat, double expectedLon)
    {
        var result = CoordinateParser.TryParse(input, out var lat, out var lon);

        Assert.True(result);
        Assert.Equal(expectedLat, lat, 4);
        Assert.Equal(expectedLon, lon, 4);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("abc")]
    [InlineData("43.2220")]
    [InlineData("43.2220, 76.8512, 100")]
    [InlineData("91, 0")]
    [InlineData("-91, 0")]
    [InlineData("0, 181")]
    [InlineData("0, -181")]
    [InlineData("abc, 76.8512")]
    [InlineData("43.2220, xyz")]
    public void TryParse_InvalidInput_ReturnsFalse(string? input)
    {
        var result = CoordinateParser.TryParse(input, out _, out _);
        Assert.False(result);
    }

    [Fact]
    public void Format_ProducesInvariantCultureString()
    {
        var formatted = CoordinateParser.Format(43.222, 76.8512);
        Assert.Equal("43.222000, 76.851200", formatted);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(90, true)]
    [InlineData(-90, true)]
    [InlineData(90.001, false)]
    [InlineData(-90.001, false)]
    public void IsValidLatitude_ChecksBounds(double lat, bool expected)
    {
        Assert.Equal(expected, CoordinateParser.IsValidLatitude(lat));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(180, true)]
    [InlineData(-180, true)]
    [InlineData(180.001, false)]
    [InlineData(-180.001, false)]
    public void IsValidLongitude_ChecksBounds(double lon, bool expected)
    {
        Assert.Equal(expected, CoordinateParser.IsValidLongitude(lon));
    }

    [Theory]
    [InlineData(null, CoordParseResult.Empty)]
    [InlineData("", CoordParseResult.Empty)]
    [InlineData("   ", CoordParseResult.Empty)]
    [InlineData("abc", CoordParseResult.BadFormat)]
    [InlineData("43.2220", CoordParseResult.BadFormat)]
    [InlineData("abc, 76", CoordParseResult.BadFormat)]
    [InlineData("91, 0", CoordParseResult.OutOfRange)]
    [InlineData("-90.1, -90.2", CoordParseResult.OutOfRange)]
    [InlineData("0, 181", CoordParseResult.OutOfRange)]
    [InlineData("43.2220, 76.8512", CoordParseResult.Ok)]
    public void TryParseDetailed_ReturnsCorrectResult(string? input, CoordParseResult expected)
    {
        var result = CoordinateParser.TryParseDetailed(input, out _, out _);
        Assert.Equal(expected, result);
    }
}
