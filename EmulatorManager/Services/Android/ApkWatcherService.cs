using System.Security.Cryptography;
using EmulatorManager.Utils;

namespace EmulatorManager.Services.Android;

public class ApkWatcherService : IApkWatcherService, IDisposable
{
    private FileSystemWatcher? _watcher;
    private readonly Lock _lock = new();

    private string? _latestApkPath;
    private string? _latestApkChecksum;
    private string? _latestApkInfo;
    private bool _isInitialized;

    public event EventHandler<ApkChangedEventArgs>? ApkChanged;

    public bool IsEnabled { get; private set; }

    public string? LatestApkPath
    {
        get { lock (_lock) { return _latestApkPath; } }
    }

    public string? LatestApkChecksum
    {
        get { lock (_lock) { return _latestApkChecksum; } }
    }

    public string? LatestApkInfo
    {
        get { lock (_lock) { return _latestApkInfo; } }
    }

    public ApkWatcherService() { }

    public void Initialize()
    {
        if (_isInitialized)
            return;

        _isInitialized = true;

        try
        {
            if (!SettingsService.Current.Settings.HasApkDownloadPath)
            {
                using var logContext = LogStore.Instance.PushContext("APK download path not configured, APK watcher disabled", LogSources.Global);
                IsEnabled = false;
                return;
            }

            var downloadPath = PathUtils.ExpandPath(SettingsService.Current.Settings.ApkDownloadPath!);

            if (!Directory.Exists(downloadPath))
            {
                LogStore.Instance.LogWarning($"APK download path does not exist: {downloadPath}", LogSources.Global);
                IsEnabled = false;
                return;
            }

            LogStore.Instance.LogInfo($"Initializing APK watcher for: {downloadPath}", LogSources.Global);

            FindLatestApk(downloadPath);

            _watcher = new FileSystemWatcher(downloadPath, "*.apk")
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.CreationTime,
                EnableRaisingEvents = true
            };

            _watcher.Created += OnApkFileChanged;
            _watcher.Changed += OnApkFileChanged;
            _watcher.Renamed += OnApkFileRenamed;

            IsEnabled = true;
            LogStore.Instance.LogInfo("APK watcher initialized successfully", LogSources.Global);
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Failed to initialize APK watcher: {ex.Message}", LogSources.Global);
            IsEnabled = false;
        }
    }

    public void Refresh()
    {
        try
        {
            if (!SettingsService.Current.Settings.HasApkDownloadPath)
                return;

            var downloadPath = PathUtils.ExpandPath(SettingsService.Current.Settings.ApkDownloadPath!);
            FindLatestApk(downloadPath);
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Error refreshing APK watcher: {ex.Message}", LogSources.Global);
        }
    }

    private void FindLatestApk(string downloadPath)
    {
        try
        {
            var latestApk = PathUtils.GetLatestFile(downloadPath, "*.apk");

            if (latestApk == null)
            {
                using var logContext = LogStore.Instance.PushContext("No APK files found in download path", LogSources.Global);
                lock (_lock)
                {
                    _latestApkPath = null;
                    _latestApkChecksum = null;
                    _latestApkInfo = null;
                }
                return;
            }

            UpdateLatestApk(latestApk.FullName);
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Error finding latest APK: {ex.Message}", LogSources.Global);
        }
    }

    private void UpdateLatestApk(string apkPath)
    {
        string? newChecksum;
        string? newInfo;
        bool changed;

        lock (_lock)
        {
            if (_latestApkPath == apkPath && _latestApkChecksum != null)
                return;

            _latestApkPath = apkPath;
            _latestApkChecksum = ComputeFileChecksum(apkPath);

            var fileName = Path.GetFileName(apkPath);
            var shortChecksum = _latestApkChecksum?.Substring(0, Math.Min(16, _latestApkChecksum.Length));
            _latestApkInfo = $"{fileName} ({shortChecksum}...)";

            newChecksum = _latestApkChecksum;
            newInfo = _latestApkInfo;
            changed = true;

            LogStore.Instance.LogInfo($"Latest APK: {fileName}, Checksum: {newChecksum}", LogSources.Global);
        }

        if (changed)
        {
            ApkChanged?.Invoke(this, new ApkChangedEventArgs
            {
                ApkPath = apkPath,
                Checksum = newChecksum,
                ApkInfo = newInfo
            });
        }
    }

    private string? ComputeFileChecksum(string filePath)
    {
        try
        {
            using var sha256 = SHA256.Create();
            using var stream = File.OpenRead(filePath);
            var hash = sha256.ComputeHash(stream);
            return BitConverter.ToString(hash).Replace("-", "").ToUpperInvariant();
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Error computing checksum for {filePath}: {ex.Message}", LogSources.Global);
            return null;
        }
    }

    private void OnApkFileChanged(object sender, FileSystemEventArgs e)
    {
        using var logContext = LogStore.Instance.PushContext($"APK file changed: {e.Name}", LogSources.Global);

        Task.Delay(1000).ContinueWith(_ =>
        {
            try
            {
                if (SettingsService.Current.Settings.HasApkDownloadPath)
                {
                    var downloadPath = PathUtils.ExpandPath(SettingsService.Current.Settings.ApkDownloadPath!);
                    FindLatestApk(downloadPath);
                }
            }
            catch (Exception ex)
            {
                LogStore.Instance.LogError($"Error handling APK change: {ex.Message}", LogSources.Global);
            }
        });
    }

    private void OnApkFileRenamed(object sender, RenamedEventArgs e)
    {
        using var logContext = LogStore.Instance.PushContext($"APK file renamed: {e.OldName} -> {e.Name}", LogSources.Global);

        try
        {
            if (SettingsService.Current.Settings.HasApkDownloadPath)
            {
                var downloadPath = PathUtils.ExpandPath(SettingsService.Current.Settings.ApkDownloadPath!);
                FindLatestApk(downloadPath);
            }
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Error handling APK rename: {ex.Message}", LogSources.Global);
        }
    }

    public void Dispose()
    {
        _watcher?.Dispose();
    }
}
