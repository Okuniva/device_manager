namespace EmulatorManager.Core;

public static class Timeouts
{
    // Health checks, getprop, version queries — should return instantly
    public static readonly TimeSpan Quick = TimeSpan.FromSeconds(5);

    // List commands, simple shell queries (pm list, dumpsys, devices)
    public static readonly TimeSpan Default = TimeSpan.FromSeconds(10);

    // Mutating actions: kill, broadcast, screenshot, pull, force-stop
    public static readonly TimeSpan Action = TimeSpan.FromSeconds(15);

    // Simulator lifecycle: boot, erase, create
    public static readonly TimeSpan Lifecycle = TimeSpan.FromSeconds(30);

    // CPU-heavy on-device work: sha256sum, install
    public static readonly TimeSpan Heavy = TimeSpan.FromSeconds(60);

    // Blocking waits: simctl bootstatus
    public static readonly TimeSpan Boot = TimeSpan.FromMinutes(2);

    // Polling internals
    public static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(500);
}
