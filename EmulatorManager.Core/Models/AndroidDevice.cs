using CommunityToolkit.Mvvm.ComponentModel;

namespace EmulatorManager.Models;

/// <summary>
/// Android device data model for UI display.
/// Mutable APK-status properties enable in-place updates without
/// replacing items in the ObservableCollection (fewer UI glitches, cleaner bindings).
/// </summary>
public partial class AndroidDevice : DeviceBase
{
    public AndroidDevice(
        AdbDeviceInfo adbDeviceInfo,
        ApkChecksumStatus apkStatus = ApkChecksumStatus.NotConfigured,
        string? apkStatusMessage = null,
        string? installedApkChecksum = null,
        bool isPending = false)
    {
        AdbDeviceInfo = adbDeviceInfo;
        _apkStatus = apkStatus;
        _apkStatusMessage = apkStatusMessage;
        _installedApkChecksum = installedApkChecksum;
        IsPending = isPending;
    }

    /// <summary>
    /// Immutable device info from ADB.
    /// </summary>
    public AdbDeviceInfo AdbDeviceInfo { get; }

    public override string DeviceId => AdbDeviceInfo.Id;
    public override string DisplayName => AdbDeviceInfo.AvdName ?? AdbDeviceInfo.Id;
    public override EmulatorPlatform Platform => EmulatorPlatform.Android;
    public override EmulatorState State => AdbDeviceInfo.State;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ApkStatusIcon))]
    [NotifyPropertyChangedFor(nameof(ApkStatusTooltip))]
    [NotifyPropertyChangedFor(nameof(ShowApkStatusMessage))]
    private ApkChecksumStatus _apkStatus;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ApkStatusTooltip))]
    [NotifyPropertyChangedFor(nameof(ShowApkStatusMessage))]
    private string? _apkStatusMessage;

    [ObservableProperty]
    private string? _installedApkChecksum;

    /// <summary>
    /// Get the status icon for APK checksum.
    /// </summary>
    public string ApkStatusIcon => ApkStatus switch
    {
        ApkChecksumStatus.Match => "✓",
        ApkChecksumStatus.Mismatch => "⚠",
        ApkChecksumStatus.NotInstalled => "✗",
        ApkChecksumStatus.Checking => "↻",
        ApkChecksumStatus.Error => "!",
        ApkChecksumStatus.NotConfigured => "−",
        _ => "−"
    };

    /// <summary>
    /// Get the tooltip message for APK status.
    /// </summary>
    public string ApkStatusTooltip => ApkStatus switch
    {
        ApkChecksumStatus.Match => "APK is up to date",
        ApkChecksumStatus.Mismatch => ApkStatusMessage ?? "APK needs update - checksum mismatch",
        ApkChecksumStatus.NotInstalled => "APK is not installed on this device",
        ApkChecksumStatus.Checking => "Checking APK checksum...",
        ApkChecksumStatus.Error => ApkStatusMessage ?? "Error checking APK",
        ApkChecksumStatus.NotConfigured => "APK monitoring not configured",
        _ => "APK status unknown"
    };

    /// <summary>
    /// Whether to show the APK status message below device info.
    /// Only show for actionable statuses.
    /// </summary>
    public bool ShowApkStatusMessage => ApkStatus is ApkChecksumStatus.Mismatch
        or ApkChecksumStatus.Error
        or ApkChecksumStatus.NotInstalled;

    /// <summary>
    /// Update all APK status fields in one call.
    /// Sets <see cref="ApkStatus"/> last so dependent property-change notifications
    /// fire with the correct <see cref="ApkStatusMessage"/> and <see cref="InstalledApkChecksum"/>.
    /// </summary>
    public void UpdateApkStatus(ApkChecksumStatus status, string? message, string? checksum)
    {
        InstalledApkChecksum = checksum;
        ApkStatusMessage = message;
        ApkStatus = status;
    }
}
