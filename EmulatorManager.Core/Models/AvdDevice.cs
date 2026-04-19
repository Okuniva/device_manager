namespace EmulatorManager.Models;

/// <summary>
/// Represents a virtual device (AVD or iOS Simulator) with its current running state
/// </summary>
public record AvdDevice(
    string AvdName,
    bool IsRunning,
    string? DeviceId = null,
    EmulatorState State = EmulatorState.Offline,
    bool IsFavorite = false,
    EmulatorPlatform Platform = EmulatorPlatform.Android,
    string? DisplayName = null,
    string? SimulatorName = null,
    string? SimulatorVersionNumber = null
)
{
    public string StatusText => IsRunning ? "device" : "offline";
    public bool IsNotRunning => !IsRunning;
    public string DeviceIdDisplay => DeviceId ?? (Platform == EmulatorPlatform.IOS ? "iOS Simulator" : "Android Virtual Device");
    public string PlatformIcon => Platform == EmulatorPlatform.IOS ? "📱" : "🤖";
    public string NameDisplay => DisplayName ?? AvdName;
}
