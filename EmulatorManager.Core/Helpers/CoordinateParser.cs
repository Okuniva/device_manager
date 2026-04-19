using System.Globalization;

namespace EmulatorManager.Core.Helpers;

public enum CoordParseResult
{
    Ok,
    Empty,
    BadFormat,
    OutOfRange,
}

public static class CoordinateParser
{
    public static bool TryParse(string? input, out double latitude, out double longitude)
    {
        return TryParseDetailed(input, out latitude, out longitude) == CoordParseResult.Ok;
    }

    public static CoordParseResult TryParseDetailed(string? input, out double latitude, out double longitude)
    {
        latitude = 0;
        longitude = 0;

        if (string.IsNullOrWhiteSpace(input))
            return CoordParseResult.Empty;

        var cleaned = input.Replace("°", "").Trim();

        var parts = cleaned.Split(',', StringSplitOptions.TrimEntries);
        if (parts.Length != 2)
            return CoordParseResult.BadFormat;

        if (!double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out latitude) ||
            !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out longitude))
            return CoordParseResult.BadFormat;

        if (!IsValidLatitude(latitude) || !IsValidLongitude(longitude))
            return CoordParseResult.OutOfRange;

        return CoordParseResult.Ok;
    }

    public static bool IsValidLatitude(double lat) => lat is >= -90 and <= 90;
    public static bool IsValidLongitude(double lon) => lon is >= -180 and <= 180;

    public static string Format(double latitude, double longitude) =>
        $"{latitude.ToString("F6", CultureInfo.InvariantCulture)}, {longitude.ToString("F6", CultureInfo.InvariantCulture)}";
}
