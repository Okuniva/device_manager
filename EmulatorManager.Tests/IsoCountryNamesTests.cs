using EmulatorManager.Helpers;

namespace EmulatorManager.Tests;

public class IsoCountryNamesTests
{
    [Theory]
    [InlineData("KZ", "Kazakhstan")]
    [InlineData("EG", "Egypt")]
    [InlineData("GB", "United Kingdom")]
    [InlineData("XK", "Kosovo")]
    public void TryGetDisplayName_KnownCode_ReturnsTrue(string code, string expected)
    {
        var ok = IsoCountryNames.TryGetDisplayName(code, out var name);

        Assert.True(ok);
        Assert.Equal(expected, name);
    }

    [Fact]
    public void TryGetDisplayName_Lowercase_ReturnsFalse()
    {
        var ok = IsoCountryNames.TryGetDisplayName("kz", out var name);

        Assert.False(ok);
        Assert.Null(name);
    }

    [Fact]
    public void GetDisplayNameOrCode_UnknownCode_ReturnsInput()
    {
        var s = IsoCountryNames.GetDisplayNameOrCode("ZZ");

        Assert.Equal("ZZ", s);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void TryGetDisplayName_Empty_ReturnsFalse(string? code)
    {
        var ok = IsoCountryNames.TryGetDisplayName(code, out var name);

        Assert.False(ok);
        Assert.Null(name);
    }

    [Fact]
    public void GetDisplayNameOrCode_NullOrEmpty_ReturnsEmpty()
    {
        Assert.Equal(string.Empty, IsoCountryNames.GetDisplayNameOrCode(null));
        Assert.Equal(string.Empty, IsoCountryNames.GetDisplayNameOrCode(""));
    }
}
