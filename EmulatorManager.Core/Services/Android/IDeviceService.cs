using EmulatorManager.Models;

namespace EmulatorManager.Services.Android;

public interface IDeviceService
{
    Task<bool> IsAdbAvailableAsync();
    Task<IReadOnlyList<AndroidDevice>> GetDevicesAsync(
        ApkChecksumStatus initialApkStatus = ApkChecksumStatus.NotConfigured);
    Task StopEmulatorAsync(string deviceId);
}
