namespace EmulatorManager.Services.Android;

public interface IApkWatcherService
{
    event EventHandler<ApkChangedEventArgs>? ApkChanged;
    bool IsEnabled { get; }
    string? LatestApkPath { get; }
    string? LatestApkChecksum { get; }
    string? LatestApkInfo { get; }
    void Initialize();
    void Refresh();
}

public class ApkChangedEventArgs : EventArgs
{
    public string? ApkPath { get; init; }
    public string? Checksum { get; init; }
    public string? ApkInfo { get; init; }
}
