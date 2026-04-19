using System.Globalization;
using EmulatorManager.Helpers;

namespace EmulatorManager.Models;

public record CityEntry(string Name, string AsciiName, double Latitude, double Longitude, string Country)
{
    public string DetailText =>
        $"{IsoCountryNames.GetDisplayNameOrCode(Country)}  {Latitude.ToString("F4", CultureInfo.InvariantCulture)}, {Longitude.ToString("F4", CultureInfo.InvariantCulture)}";
}
