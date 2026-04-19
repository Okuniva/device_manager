namespace EmulatorManager.Models;

/// <summary>
/// Raw device information from ADB
/// </summary>
public record AdbDeviceInfo(
    string Id,
    string Name,
    EmulatorState State,
    string RawState,
    string? AvdName = null
)
{
    public override string ToString() => $"{Name} ({Id}) - {RawState}";
}
