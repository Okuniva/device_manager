using EmulatorManager.Models;

namespace EmulatorManager.Services.iOS;

public interface ISimulatorService
{
    bool IsXcrunAvailable();
    List<SimulatorDeviceInfo> GetDevices();
    List<SimulatorRuntimeJson> GetRuntimes();
    void BootSimulator(string udid);
    void ShutdownSimulator(string udid);
    void EraseSimulator(string udid);
    Task<bool> InstallApp(string udid, string appPath);
    bool UninstallApp(string udid, string bundleId);
    bool LaunchApp(string udid, string bundleId);
    bool LaunchAppWithArgs(string udid, string bundleId, string[] args);
    bool TerminateApp(string udid, string bundleId);
    bool TakeScreenshot(string udid, string outputPath);
    void OpenDeepLink(string udid, string url);
    void SetAppearance(string udid, string mode);
    string CreateSimulator(string name, string deviceTypeId, string? runtimeId = null);
    void DeleteSimulator(string udid);
    string? GetInstalledAppVersion(string udid, string bundleId);
    Task<bool> GrantPermissions(string udid, string bundleId);
    bool SetLocation(string udid, double latitude, double longitude);
    string CollectLogs(string udid, string bundleId, int minutes);
}
