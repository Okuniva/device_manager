namespace EmulatorManager.Models;

public record SimulatorDeviceInfo(
    string Udid,
    string Name,
    string DeviceTypeId,
    string RuntimeId,
    EmulatorState State,
    string RawState
)
{
    /// <summary>Human-readable version string, e.g. "iOS 18.4". Parsed from RuntimeId.</summary>
    public string RuntimeVersion
    {
        get
        {
            if (string.IsNullOrEmpty(RuntimeId)) return string.Empty;
            var suffix = RuntimeId.Split('.').LastOrDefault() ?? string.Empty;
            var parts = suffix.Split('-');
            if (parts.Length < 2) return suffix;
            var version = string.Join(".", parts.Skip(1));
            return $"{parts[0]} {version}";
        }
    }

    /// <summary>Just the version number, e.g. "18.4". Parsed from RuntimeId without the OS prefix.</summary>
    public string RuntimeVersionNumber
    {
        get
        {
            if (string.IsNullOrEmpty(RuntimeId)) return string.Empty;
            var suffix = RuntimeId.Split('.').LastOrDefault() ?? string.Empty;
            var parts = suffix.Split('-');
            if (parts.Length < 2) return suffix;
            return string.Join(".", parts.Skip(1));
        }
    }

    public override string ToString() => $"{Name} ({Udid}) - {RawState}";
}
