namespace EmulatorManager.Services.Android;

public interface IChecksumLoopService : IDisposable
{
    void Start();
    void Pause();
    void Resume();
    Task RunOnceAsync();
}
