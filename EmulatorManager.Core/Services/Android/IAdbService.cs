using EmulatorManager.Models;

namespace EmulatorManager.Services.Android;

public interface IAdbService
{
    bool IsAdbAvailable();
    List<AdbDeviceInfo> GetDevices();
    List<string> GetAvailableAvds();
    void StartEmulator(string avdName);
    void StopEmulator(string deviceId);
    bool IsBootCompleted(string deviceId);
    string? GetAvdName(string deviceId);
    string? GetInstalledApkChecksum(string deviceId, string packageName);
    bool IsPackageInstalled(string deviceId, string packageName);
    Task<bool> InstallApk(string deviceId, string apkPath);
    bool TakeScreenshot(string deviceId, string screenshotPath);
    bool PullFile(string deviceId, string remotePath, string localPath);
    bool Reboot(string deviceId);
    bool CloseApp(string deviceId, string packageName);
    bool OpenApp(string deviceId, string packageName, string? activity = null);
    bool ReopenApp(string deviceId, string packageName, string? activity = null);
    bool UninstallPackage(string deviceId, string packageName);
    Task<bool> GrantPermission(string deviceId, string packageName, string permission);
    Task<bool> GrantAppOpsPermission(string deviceId, string packageName, string appOp);
    Task<bool> DisableStylusHandwriting(string deviceId);
    Task<bool> DisableBatteryOptimization(string deviceId, string packageName);
    void WipeData(string deviceId);
    bool SetEmuGeoFix(string deviceId, double latitude, double longitude);
    (double Lat, double Lon)? GetCurrentLocation(string deviceId);
    string CollectLogcat(string deviceId, string packageName, int minutes);
}
