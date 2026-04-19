using EmulatorManager.Models;

namespace EmulatorManager.Services.Android;

public class AndroidActions
{
    private readonly IAdbService _adbService;
    private readonly IApkWatcherService _apkWatcher;
    private readonly ISystemService _system;
    private readonly ILocationService _locationService;

    public List<TestCommand> TestCommands { get; }

    public AndroidActions(IAdbService adbService, IApkWatcherService apkWatcher, ISystemService system, ILocationService locationService)
    {
        _adbService = adbService;
        _apkWatcher = apkWatcher;
        _system = system;
        _locationService = locationService;

        TestCommands =
        [
            new TestCommand
            {
                Name = "Chain of Commands",
                AutomationId = "MainPage_InstallAndLaunch",
                Action = ChainOfCommands,
                Icon = "↑",
                PostExecuteHint = PostExecuteHint.RefreshApkStatus,
                Tooltip = "Uninstall → Install APK → Grant Permissions → Open App",
            },
            new TestCommand
            {
                Name = "Set Location",
                AutomationId = "MainPage_SetLocation",
                Action = SetLocation,
                Icon = "⌖"
            },
            new TestCommand
            {
                Name = "Open App",
                AutomationId = "MainPage_OpenApp",
                Action = OpenApp,
                Icon = "▶",
            },
            new TestCommand
            {
                Name = "Install APK",
                AutomationId = "MainPage_InstallAPK",
                Action = InstallApk,
                Icon = "▣",
                PostExecuteHint = PostExecuteHint.RefreshApkStatus,
            },
            new TestCommand
            {
                Name = "Grant Permissions",
                AutomationId = "MainPage_GrantPermissions",
                Action = GrantPermissions,
                Icon = "⊕",
            },
            new TestCommand
            {
                Name = "Take Screenshot",
                AutomationId = "MainPage_TakeScreenshot",
                Action = TakeScreenshot,
                Icon = "◎",
                IgnoreMerge = true
            },
            new TestCommand
            {
                Name = "Uninstall App",
                AutomationId = "MainPage_UninstallApp",
                Action = UninstallApp,
                Icon = "⊗",
            },
            new TestCommand
            {
                Name = "Reopen App",
                AutomationId = "MainPage_ReopenApp",
                Action = ReopenApp,
                Icon = "↻",
            },
            new TestCommand
            {
                Name = "Collect Logs",
                AutomationId = "MainPage_CollectLogs",
                Action = CollectLogs,
                Icon = "📋",
                IgnoreMerge = true
            },
            new TestCommand
            {
                Name = "Wipe Data",
                AutomationId = "MainPage_WipeData",
                Action = WipeData,
                Icon = "⊗",
            },
        ];
    }

    private static string Label(string deviceId)
    {
        var friendly = LogStore.Instance.GetDisplayName(deviceId);
        return friendly == deviceId ? deviceId : $"{friendly} ({deviceId})";
    }

    private Task WipeData(string deviceId)
    {
        using var logContext = LogStore.Instance.PushContext($"Wiping data on {Label(deviceId)}", deviceId);

        _adbService.WipeData(deviceId);

        LogStore.Instance.LogInfo($"✓ {deviceId}: Wipe data initiated — emulator is restarting", deviceId);
        return Task.CompletedTask;
    }

    private async Task InstallApk(string deviceId)
    {
        var apkPath = _apkWatcher.LatestApkPath;
        if (string.IsNullOrEmpty(apkPath))
        {
            LogStore.Instance.LogError($"✗ {deviceId}: No APK found in download folder — configure apkDownloadPath in settings", deviceId);
            return;
        }

        using var logContext = LogStore.Instance.PushContext($"Installing APK from {apkPath} on {Label(deviceId)}", deviceId);
        var isInstalled = await Task.Run(() => _adbService.InstallApk(deviceId, apkPath));

        if (isInstalled)
            LogStore.Instance.LogInfo($"✓ {deviceId}: APK installed successfully", deviceId);
        else
            LogStore.Instance.LogError($"✗ {deviceId}: Failed to install APK", deviceId);
    }

    private Task TakeScreenshot(string deviceId)
    {
        var screenshotPath = SettingsService.Current.Settings.ScreenshotPath;
        using var logContext = LogStore.Instance.PushContext($"Taking screenshot on {Label(deviceId)}", deviceId);

        if (!_adbService.TakeScreenshot(deviceId, screenshotPath))
        {
            LogStore.Instance.LogError($"✗ {deviceId}: Failed to take screenshot", deviceId);
            return Task.CompletedTask;
        }

        LogStore.Instance.LogInfo($"✓ {deviceId}: Screenshot saved to {screenshotPath}", deviceId);

        var localPath = Path.Combine(Path.GetTempPath(), $"emgr_screenshot_{deviceId}.png");

        if (!_adbService.PullFile(deviceId, screenshotPath, localPath))
        {
            LogStore.Instance.LogWarning($"⚠ {deviceId}: Screenshot taken but could not pull to local disk", deviceId);
            return Task.CompletedTask;
        }

        if (_system.CopyImageToClipboard(localPath))
            LogStore.Instance.LogInfo($"✓ {deviceId}: Screenshot copied to clipboard", deviceId);
        else
            LogStore.Instance.LogWarning($"⚠ {deviceId}: Could not copy screenshot to clipboard", deviceId);
        return Task.CompletedTask;
    }

    private Task OpenApp(string deviceId)
    {
        var settings = SettingsService.Current.Settings;
        var packageName = settings.PackageName;
        var activity = settings.AppActivity;
        using var logContext = LogStore.Instance.PushContext($"Opening {packageName} on {Label(deviceId)}", deviceId);

        if (_adbService.OpenApp(deviceId, packageName, activity))
            LogStore.Instance.LogInfo($"✓ {deviceId}: App opened", deviceId);
        else
            LogStore.Instance.LogError($"✗ {deviceId}: Failed to open app", deviceId);
        return Task.CompletedTask;
    }

    private Task ReopenApp(string deviceId)
    {
        var settings = SettingsService.Current.Settings;
        var packageName = settings.PackageName;
        var activity = settings.AppActivity;
        using var logContext = LogStore.Instance.PushContext($"Reopening {packageName} on {Label(deviceId)}", deviceId);

        if (_adbService.ReopenApp(deviceId, packageName, activity))
            LogStore.Instance.LogInfo($"✓ {deviceId}: App relaunched", deviceId);
        else
            LogStore.Instance.LogError($"✗ {deviceId}: Failed to relaunch app", deviceId);
        return Task.CompletedTask;
    }

    private Task UninstallApp(string deviceId)
    {
        var packageName = SettingsService.Current.Settings.PackageName;
        using var logContext = LogStore.Instance.PushContext($"Uninstalling {packageName} from {Label(deviceId)}", deviceId);

        if (_adbService.UninstallPackage(deviceId, packageName))
            LogStore.Instance.LogInfo($"✓ {deviceId}: {packageName} uninstalled", deviceId);
        else
            LogStore.Instance.LogError($"✗ {deviceId}: Failed to uninstall {packageName}", deviceId);
        return Task.CompletedTask;
    }

    private async Task ChainOfCommands(string deviceId)
    {
        using var logContext = LogStore.Instance.PushContext($"Chain Of Commands on {Label(deviceId)}", deviceId);

        await UninstallApp(deviceId);
        
        await InstallApk(deviceId);

        await GrantPermissions(deviceId);

        await OpenApp(deviceId);
    }

    private Task CollectLogs(string deviceId)
    {
        var packageName = SettingsService.Current.Settings.PackageName;
        using var logContext = LogStore.Instance.PushContext($"Collecting logs for {packageName} on {Label(deviceId)}", deviceId);

        var path = _adbService.CollectLogcat(deviceId, packageName, 15);
        LogStore.Instance.LogInfo($"✓ {deviceId}: Logs saved to {path}", deviceId);
        _system.OpenFile(path);

        return Task.CompletedTask;
    }

    private Task SetLocation(string deviceId) => _locationService.SetLocationAsync(deviceId);

    private async Task GrantPermissions(string deviceId)
    {
        var packageName = SettingsService.Current.Settings.PackageName;
        using var logContext = LogStore.Instance.PushContext($"Granting permissions for {packageName} on {Label(deviceId)}", deviceId);

        var permissions = new[]
        {
            ("android.permission.POST_NOTIFICATIONS", "notifications"),
            ("android.permission.ACCESS_FINE_LOCATION", "fine location"),
            ("android.permission.ACCESS_COARSE_LOCATION", "coarse location"),
            ("android.permission.ACCESS_BACKGROUND_LOCATION", "background location"),
            ("android.permission.RECORD_AUDIO", "microphone"),
        };

        var anyFailed = false;
        foreach (var (permission, label) in permissions)
        {
            if (await _adbService.GrantPermission(deviceId, packageName, permission))
                LogStore.Instance.LogInfo($"✓ {deviceId}: Granted {label}", deviceId);
            else
            {
                LogStore.Instance.LogError($"✗ {deviceId}: Failed to grant {label}", deviceId);
                anyFailed = true;
            }
        }

        if (!anyFailed)
            LogStore.Instance.LogInfo($"✓ {deviceId}: All permissions granted", deviceId);

        if (await _adbService.GrantAppOpsPermission(deviceId, packageName, "SYSTEM_ALERT_WINDOW"))
            LogStore.Instance.LogInfo($"✓ {deviceId}: Granted display over other apps (SYSTEM_ALERT_WINDOW)", deviceId);
        else
            LogStore.Instance.LogWarning($"⚠ {deviceId}: Could not grant SYSTEM_ALERT_WINDOW", deviceId);

        if (await _adbService.DisableBatteryOptimization(deviceId, packageName))
            LogStore.Instance.LogInfo($"✓ {deviceId}: Battery optimisation disabled (always run in background)", deviceId);
        else
            LogStore.Instance.LogWarning($"⚠ {deviceId}: Could not disable battery optimisation", deviceId);

        if (await _adbService.DisableStylusHandwriting(deviceId))
            LogStore.Instance.LogInfo($"✓ {deviceId}: Stylus handwriting dialog disabled", deviceId);
        else
            LogStore.Instance.LogWarning($"⚠ {deviceId}: Could not disable stylus handwriting dialog", deviceId);
    }
}
