using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;

namespace EmulatorManager.Models;

public partial class IosSimulatorDevice : DeviceBase
{
    public IosSimulatorDevice(SimulatorDeviceInfo simInfo)
    {
        SimInfo = simInfo;
    }

    public SimulatorDeviceInfo SimInfo { get; }

    public override string DeviceId => SimInfo.Udid;
    public override string DisplayName => SimInfo.Name;
    public override EmulatorPlatform Platform => EmulatorPlatform.IOS;
    public override EmulatorState State => SimInfo.State;

    public string RuntimeVersion => ExtractVersion(SimInfo.RuntimeId);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AppVersionStatusIcon))]
    [NotifyPropertyChangedFor(nameof(AppVersionStatusTooltip))]
    [NotifyPropertyChangedFor(nameof(ShowAppVersionStatusMessage))]
    private ApkChecksumStatus _appVersionStatus;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AppVersionStatusTooltip))]
    [NotifyPropertyChangedFor(nameof(ShowAppVersionStatusMessage))]
    private string? _appVersionStatusMessage;

    [ObservableProperty]
    private string? _installedAppVersion;

    public string AppVersionStatusIcon => AppVersionStatus switch
    {
        ApkChecksumStatus.Match => "✓",
        ApkChecksumStatus.Mismatch => "⚠",
        ApkChecksumStatus.NotInstalled => "✗",
        ApkChecksumStatus.Checking => "↻",
        ApkChecksumStatus.Error => "!",
        ApkChecksumStatus.NotConfigured => "−",
        _ => "−"
    };

    public string AppVersionStatusTooltip => AppVersionStatus switch
    {
        ApkChecksumStatus.Match => "App is up to date",
        ApkChecksumStatus.Mismatch => AppVersionStatusMessage ?? "App version mismatch",
        ApkChecksumStatus.NotInstalled => "App is not installed on this simulator",
        ApkChecksumStatus.Checking => "Checking app version...",
        ApkChecksumStatus.Error => AppVersionStatusMessage ?? "Error checking app version",
        ApkChecksumStatus.NotConfigured => "iOS app monitoring not configured",
        _ => "App version status unknown"
    };

    public bool ShowAppVersionStatusMessage => AppVersionStatus is ApkChecksumStatus.Mismatch
        or ApkChecksumStatus.Error
        or ApkChecksumStatus.NotInstalled;

    public void UpdateAppVersionStatus(ApkChecksumStatus status, string? message, string? version)
    {
        InstalledAppVersion = version;
        AppVersionStatusMessage = message;
        AppVersionStatus = status;
    }

    private static string ExtractVersion(string runtimeId)
    {
        var match = RuntimeVersionRegex().Match(runtimeId);
        if (match.Success)
            return match.Groups[1].Value.Replace('-', '.');
        return runtimeId;
    }

    [GeneratedRegex(@"iOS-(\d+-\d+)$")]
    private static partial Regex RuntimeVersionRegex();
}
