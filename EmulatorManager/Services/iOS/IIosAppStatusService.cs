using EmulatorManager.Models;

namespace EmulatorManager.Services.iOS;

public interface IIosAppStatusService
{
    bool IsEnabled { get; }
    Task CheckAsync(
        IReadOnlyList<IosSimulatorDevice> devices,
        Action<string, ApkChecksumStatus, string?, string?> updateCallback);
}
