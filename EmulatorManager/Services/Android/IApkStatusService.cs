using EmulatorManager.Models;

namespace EmulatorManager.Services.Android;

public interface IApkStatusService
{
    bool IsEnabled { get; }
    Task CheckAsync(
        IReadOnlyList<AndroidDevice> devices,
        Action<string, ApkChecksumStatus, string?, string?> updateCallback);
}
