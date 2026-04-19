namespace EmulatorManager.Services;

public interface IAppLifecycleService
{
    event EventHandler Sleeping;
    event EventHandler Resuming;

    void NotifySleeping();
    void NotifyResuming();
}
