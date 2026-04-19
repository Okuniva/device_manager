using EmulatorManager.Utils;
using EmulatorManager.Utils.ProcessRunner;

namespace EmulatorManager.Services.iOS;

public class IosAppWatcherService : IIosAppWatcherService, IDisposable
{
    private FileSystemWatcher? _watcher;
    private readonly Lock _lock = new();

    private string? _latestAppPath;
    private string? _latestAppVersion;
    private string? _latestAppInfo;
    private bool _isInitialized;

    public event EventHandler<IosAppChangedEventArgs>? AppChanged;

    public bool IsEnabled { get; private set; }

    public string? LatestAppPath
    {
        get { lock (_lock) { return _latestAppPath; } }
    }

    public string? LatestAppVersion
    {
        get { lock (_lock) { return _latestAppVersion; } }
    }

    public string? LatestAppInfo
    {
        get { lock (_lock) { return _latestAppInfo; } }
    }

    public IosAppWatcherService() { }

    public void Initialize()
    {
        if (_isInitialized)
            return;

        _isInitialized = true;

        try
        {
            if (!SettingsService.Current.Settings.HasIosAppDownloadPath)
            {
                using var logContext = LogStore.Instance.PushContext("iOS app download path not configured, app watcher disabled", LogSources.Global);
                IsEnabled = false;
                return;
            }

            var downloadPath = PathUtils.ExpandPath(SettingsService.Current.Settings.IosAppDownloadPath!);

            if (!Directory.Exists(downloadPath))
            {
                LogStore.Instance.LogWarning($"iOS app download path does not exist: {downloadPath}", LogSources.Global);
                IsEnabled = false;
                return;
            }

            LogStore.Instance.LogInfo($"Initializing iOS app watcher for: {downloadPath}", LogSources.Global);

            FindLatestApp(downloadPath);

            _watcher = new FileSystemWatcher(downloadPath)
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.CreationTime,
                IncludeSubdirectories = true,
                EnableRaisingEvents = true
            };

            _watcher.Created += OnAppChanged;
            _watcher.Changed += OnAppChanged;
            _watcher.Renamed += OnAppRenamed;

            IsEnabled = true;
            LogStore.Instance.LogInfo("iOS app watcher initialized successfully", LogSources.Global);
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Failed to initialize iOS app watcher: {ex.Message}", LogSources.Global);
            IsEnabled = false;
        }
    }

    public void Refresh()
    {
        try
        {
            if (!SettingsService.Current.Settings.HasIosAppDownloadPath)
                return;

            var downloadPath = PathUtils.ExpandPath(SettingsService.Current.Settings.IosAppDownloadPath!);
            FindLatestApp(downloadPath);
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Error refreshing iOS app watcher: {ex.Message}", LogSources.Global);
        }
    }

    private void FindLatestApp(string downloadPath)
    {
        try
        {
            var latestApp = PathUtils.GetLatestDirectory(downloadPath, "*.app");

            if (latestApp == null)
            {
                using var logContext = LogStore.Instance.PushContext("No .app bundles found in iOS app download path", LogSources.Global);
                lock (_lock)
                {
                    _latestAppPath = null;
                    _latestAppVersion = null;
                    _latestAppInfo = null;
                }
                return;
            }

            UpdateLatestApp(latestApp.FullName);
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Error finding latest .app bundle: {ex.Message}", LogSources.Global);
        }
    }

    private void UpdateLatestApp(string appPath)
    {
        string? newVersion;
        string? newInfo;
        bool changed;

        lock (_lock)
        {
            var version = ReadAppVersion(appPath);

            if (_latestAppPath == appPath && _latestAppVersion == version && version != null)
                return;

            _latestAppPath = appPath;
            _latestAppVersion = version;

            var dirName = Path.GetFileName(appPath);
            _latestAppInfo = version != null ? $"{dirName} (v{version})" : dirName;

            newVersion = _latestAppVersion;
            newInfo = _latestAppInfo;
            changed = true;

            LogStore.Instance.LogInfo($"Latest .app: {dirName}, CFBundleVersion: {newVersion}", LogSources.Global);
        }

        if (changed)
        {
            AppChanged?.Invoke(this, new IosAppChangedEventArgs
            {
                AppPath = appPath,
                Version = newVersion,
                AppInfo = newInfo
            });
        }
    }

    private static string? ReadAppVersion(string appPath)
    {
        // Read CFBundleVersion from Info.plist via `defaults read`
        var infoPlistBase = Path.Combine(appPath, "Info");
        try
        {
            var result = ExternalProgramRunner.Run(
                path: "defaults",
                arguments: $"read \"{infoPlistBase}\" CFBundleVersion",
                assert: false,
                log: false,
                timeout: TimeSpan.FromSeconds(5),
                message: $"Reading CFBundleVersion from {appPath}");

            if (result.IsSuccess)
                return result.Output.Trim();

            LogStore.Instance.LogWarning($"Could not read CFBundleVersion from {appPath}", LogSources.Global);
            return null;
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Error reading CFBundleVersion from {appPath}: {ex.Message}", LogSources.Global);
            return null;
        }
    }

    private void OnAppChanged(object sender, FileSystemEventArgs e)
    {
        // Only react to changes inside a .app bundle
        if (!IsInsideAppBundle(e.FullPath))
            return;

        using var logContext = LogStore.Instance.PushContext($"iOS app changed: {e.Name}", LogSources.Global);

        Task.Delay(1000).ContinueWith(_ =>
        {
            try
            {
                if (SettingsService.Current.Settings.HasIosAppDownloadPath)
                {
                    var downloadPath = PathUtils.ExpandPath(SettingsService.Current.Settings.IosAppDownloadPath!);
                    FindLatestApp(downloadPath);
                }
            }
            catch (Exception ex)
            {
                LogStore.Instance.LogError($"Error handling iOS app change: {ex.Message}", LogSources.Global);
            }
        });
    }

    private void OnAppRenamed(object sender, RenamedEventArgs e)
    {
        using var logContext = LogStore.Instance.PushContext($"iOS app renamed: {e.OldName} -> {e.Name}", LogSources.Global);

        try
        {
            if (SettingsService.Current.Settings.HasIosAppDownloadPath)
            {
                var downloadPath = PathUtils.ExpandPath(SettingsService.Current.Settings.IosAppDownloadPath!);
                FindLatestApp(downloadPath);
            }
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Error handling iOS app rename: {ex.Message}", LogSources.Global);
        }
    }

    private static bool IsInsideAppBundle(string fullPath)
    {
        return fullPath.Contains(".app/") || fullPath.EndsWith(".app");
    }

    public void Dispose()
    {
        _watcher?.Dispose();
    }
}
