namespace EmulatorManager.Services.Android;

public interface IEmulatorCreationService
{
    Task<string> CreateAndInitAndroid33Async(CancellationToken ct = default);
}
