using EmulatorManager.Models;

namespace EmulatorManager.Services.Android;

public class ApkStatusService : IApkStatusService
{
    private readonly IAdbService _adbService;
    private readonly IApkWatcherService _apkWatcherService;

    public ApkStatusService(
        IAdbService adbService,
        IApkWatcherService apkWatcherService)
    {
        _adbService = adbService;
        _apkWatcherService = apkWatcherService;
    }

    public bool IsEnabled =>
        _apkWatcherService.IsEnabled &&
        !string.IsNullOrEmpty(_apkWatcherService.LatestApkChecksum);

    public async Task CheckAsync(
        IReadOnlyList<AndroidDevice> devices,
        Action<string, ApkChecksumStatus, string?, string?> updateCallback)
    {
        var localChecksum = _apkWatcherService.LatestApkChecksum;
        if (string.IsNullOrEmpty(localChecksum))
        {
            using var logContext = LogStore.Instance.PushContext("No local APK checksum available, skipping device check", LogSources.Global);
            return;
        }

        string packageName;
        try
        {
            packageName = SettingsService.Current.Settings.PackageName;
        }
        catch
        {
            LogStore.Instance.LogInfo("Package name not configured, skipping checksum check", LogSources.Global);
            return;
        }

        var onlineDevices = devices.Where(d => d.IsOnline).ToList();
        var tasks = onlineDevices.Select(async device =>
        {
            try
            {
                var (status, message, checksum) = await Task.Run(() =>
                    CompareChecksum(device.DeviceId, packageName, localChecksum));
                updateCallback(device.DeviceId, status, message, checksum);
            }
            catch (Exception ex)
            {
                LogStore.Instance.LogError($"Error checking APK on {device.DeviceId}: {ex.Message}", device.DeviceId);
                updateCallback(device.DeviceId, ApkChecksumStatus.Error, ex.Message, null);
            }
        });
        await Task.WhenAll(tasks);
    }

    private (ApkChecksumStatus status, string? message, string? checksum)
        CompareChecksum(string deviceId, string packageName, string localChecksum)
    {
        if (!_adbService.IsPackageInstalled(deviceId, packageName))
            return (ApkChecksumStatus.NotInstalled, "APK not installed", null);

        var deviceChecksum = _adbService.GetInstalledApkChecksum(deviceId, packageName);

        if (string.IsNullOrEmpty(deviceChecksum))
            return (ApkChecksumStatus.Error, "Could not get device APK checksum", null);

        var localApkName = _apkWatcherService.LatestApkPath != null
            ? Path.GetFileName(_apkWatcherService.LatestApkPath)
            : null;

        LogStore.Instance.LogInfo(
            $"Checksum check: device={deviceChecksum}, " +
            $"local={localApkName ?? "n/a"} ({localChecksum})",
            deviceId);

        if (string.Equals(deviceChecksum, localChecksum, StringComparison.OrdinalIgnoreCase))
            return (ApkChecksumStatus.Match, "APK is up to date", deviceChecksum);

        return (ApkChecksumStatus.Mismatch,
            "Mismatch between last downloaded APK and installed on device, check both",
            deviceChecksum);
    }
}
