namespace EmulatorManager.Services.iOS;

public interface IIosAppWatcherService
{
    event EventHandler<IosAppChangedEventArgs>? AppChanged;
    bool IsEnabled { get; }
    string? LatestAppPath { get; }
    string? LatestAppVersion { get; }
    string? LatestAppInfo { get; }
    void Initialize();
    void Refresh();
}

public class IosAppChangedEventArgs : EventArgs
{
    public string? AppPath { get; init; }
    public string? Version { get; init; }
    public string? AppInfo { get; init; }
}
