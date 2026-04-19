using System.Globalization;
using System.Text.Json.Serialization;

namespace EmulatorManager.Models;

public class FavoriteLocation
{
    public string Name { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }

    [JsonIgnore]
    public string CoordText =>
        $"{Latitude.ToString("F4", CultureInfo.InvariantCulture)}, {Longitude.ToString("F4", CultureInfo.InvariantCulture)}";
}
