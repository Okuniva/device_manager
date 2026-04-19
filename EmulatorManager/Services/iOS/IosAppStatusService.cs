using EmulatorManager.Models;

namespace EmulatorManager.Services.iOS;

public class IosAppStatusService : IIosAppStatusService
{
    private readonly ISimulatorService _simulatorService;
    private readonly IIosAppWatcherService _iosAppWatcher;

    public IosAppStatusService(ISimulatorService simulatorService, IIosAppWatcherService iosAppWatcher)
    {
        _simulatorService = simulatorService;
        _iosAppWatcher = iosAppWatcher;
    }

    public bool IsEnabled =>
        _iosAppWatcher.IsEnabled &&
        !string.IsNullOrEmpty(_iosAppWatcher.LatestAppVersion);

    public async Task CheckAsync(
        IReadOnlyList<IosSimulatorDevice> devices,
        Action<string, ApkChecksumStatus, string?, string?> updateCallback)
    {
        var localVersion = _iosAppWatcher.LatestAppVersion;
        if (string.IsNullOrEmpty(localVersion))
        {
            using var logContext = LogStore.Instance.PushContext("No local iOS app version available, skipping version check", LogSources.Global);
            return;
        }

        var bundleId = SettingsService.Current.Settings.IosBundleId;
        if (string.IsNullOrEmpty(bundleId))
        {
            LogStore.Instance.LogInfo("iOS bundle ID not configured, skipping version check", LogSources.Global);
            return;
        }

        var onlineDevices = devices.Where(d => d.IsOnline).ToList();
        var tasks = onlineDevices.Select(async device =>
        {
            try
            {
                var (status, message, version) = await Task.Run(() =>
                    CompareVersion(device.DeviceId, bundleId, localVersion));
                updateCallback(device.DeviceId, status, message, version);
            }
            catch (Exception ex)
            {
                LogStore.Instance.LogError($"Error checking iOS app version on {device.DeviceId}: {ex.Message}", device.DeviceId);
                updateCallback(device.DeviceId, ApkChecksumStatus.Error, ex.Message, null);
            }
        });
        await Task.WhenAll(tasks);
    }

    private (ApkChecksumStatus status, string? message, string? version)
        CompareVersion(string udid, string bundleId, string localVersion)
    {
        var installedVersion = _simulatorService.GetInstalledAppVersion(udid, bundleId);
        var localAppPath = _iosAppWatcher.LatestAppPath;
        var localAppName = localAppPath != null ? Path.GetFileName(localAppPath) : null;

        LogStore.Instance.LogInfo(
            $"Version check: simulator={installedVersion ?? "not installed"}, " +
            $"local={localAppName ?? "n/a"} (v{localVersion})",
            udid);

        if (installedVersion == null)
            return (ApkChecksumStatus.NotInstalled, "App not installed", null);

        if (string.Equals(installedVersion, localVersion, StringComparison.Ordinal))
        {
            var msg = localAppName != null
                ? $"v{installedVersion} ({localAppName})"
                : $"v{installedVersion}";
            return (ApkChecksumStatus.Match, msg, installedVersion);
        }

        return (ApkChecksumStatus.Mismatch,
            $"Installed: v{installedVersion}, local: v{localVersion}",
            installedVersion);
    }
}
