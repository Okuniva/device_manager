namespace EmulatorManager.Services;

public class AppLifecycleService : IAppLifecycleService
{
    public event EventHandler? Sleeping;
    public event EventHandler? Resuming;

    public void NotifySleeping() => Sleeping?.Invoke(this, EventArgs.Empty);
    public void NotifyResuming() => Resuming?.Invoke(this, EventArgs.Empty);
}
