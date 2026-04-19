using EmulatorManager.Models;

namespace EmulatorManager.Services.Android;

public class DeviceService : IDeviceService
{
    private readonly IAdbService _adbService;

    public DeviceService(IAdbService adbService)
    {
        _adbService = adbService;
    }

    public Task<bool> IsAdbAvailableAsync() =>
        Task.Run(() => _adbService.IsAdbAvailable());

    public async Task<IReadOnlyList<AndroidDevice>> GetDevicesAsync(
        ApkChecksumStatus initialApkStatus = ApkChecksumStatus.NotConfigured)
    {
        return await Task.Run(() =>
        {
            var adbDevices = _adbService.GetDevices();

            var statusMessage = initialApkStatus == ApkChecksumStatus.Checking
                ? "Checking APK status..."
                : null;

            return adbDevices
                .Select(d => new AndroidDevice(d, initialApkStatus, statusMessage))
                .ToArray();
        });
    }

    public async Task StopEmulatorAsync(string deviceId)
    {
        var label = LogStore.Instance.GetDisplayName(deviceId);
        var header = label == deviceId ? deviceId : $"{label} ({deviceId})";
        using var logContext = LogStore.Instance.PushContext($"Stopping emulator: {header}", deviceId);

        await Task.Run(() => _adbService.StopEmulator(deviceId));
    }
}
