using EmulatorManager.Models;

namespace EmulatorManager.Services.iOS;

public class IosActions
{
    private readonly ISimulatorService _simulatorService;
    private readonly ISystemService _system;
    private readonly IIosAppWatcherService _iosAppWatcher;
    private readonly IIosLocationService _iosLocationService;

    public List<TestCommand> TestCommands { get; }

    public IosActions(ISimulatorService simulatorService, ISystemService system, IIosAppWatcherService iosAppWatcher, IIosLocationService iosLocationService)
    {
        _simulatorService = simulatorService;
        _system = system;
        _iosAppWatcher = iosAppWatcher;
        _iosLocationService = iosLocationService;

        TestCommands =
        [
            new TestCommand
            {
                Name = "Chain of Commands",
                AutomationId = "MainPage_iOS_ChainOfCommands",
                Action = ChainOfCommands,
                Icon = "↑",
                Platform = EmulatorPlatform.IOS,
                PostExecuteHint = PostExecuteHint.RefreshIosAppStatus,
                Tooltip = "Uninstall → Install → Grant Permissions → Open App"
            },
            new TestCommand
            {
                Name = "Set Location",
                AutomationId = "MainPage_iOS_SetLocation",
                Action = SetLocation,
                Icon = "⌖",
                Platform = EmulatorPlatform.IOS,
            },
            new TestCommand
            {
                Name = "Open App",
                AutomationId = "MainPage_iOS_LaunchApp",
                Action = LaunchApp,
                Icon = "▶",
                Platform = EmulatorPlatform.IOS,
            },
            new TestCommand
            {
                Name = "Install App",
                AutomationId = "MainPage_iOS_InstallApp",
                Action = InstallApp,
                Icon = "▣",
                Platform = EmulatorPlatform.IOS,
                PostExecuteHint = PostExecuteHint.RefreshIosAppStatus
            },
            new TestCommand
            {
                Name = "Grant Permissions",
                AutomationId = "MainPage_iOS_GrantPermissions",
                Action = GrantPermissions,
                Icon = "⊕",
                Platform = EmulatorPlatform.IOS,
            },
            new TestCommand
            {
                Name = "Take Screenshot",
                AutomationId = "MainPage_iOS_TakeScreenshot",
                Action = TakeScreenshot,
                Icon = "◎",
                Platform = EmulatorPlatform.IOS,
                IgnoreMerge = true
            },
            new TestCommand
            {
                Name = "Uninstall App",
                AutomationId = "MainPage_iOS_UninstallApp",
                Action = UninstallApp,
                Icon = "⊗",
                Platform = EmulatorPlatform.IOS,
            },
            new TestCommand
            {
                Name = "Reopen App",
                AutomationId = "MainPage_iOS_RelaunchApp",
                Action = RelaunchApp,
                Icon = "↻",
                Platform = EmulatorPlatform.IOS,
            },
            new TestCommand
            {
                Name = "Collect Logs",
                AutomationId = "MainPage_iOS_CollectLogs",
                Action = CollectLogs,
                Icon = "📋",
                Platform = EmulatorPlatform.IOS,
                IgnoreMerge = true
            },
            new TestCommand
            {
                Name = "Erase Simulator",
                AutomationId = "MainPage_iOS_EraseSimulator",
                Action = EraseSimulator,
                Icon = "⊗",
                Platform = EmulatorPlatform.IOS,
            },
        ];
    }

    private static string Label(string udid)
    {
        var friendly = LogStore.Instance.GetDisplayName(udid);
        return friendly == udid ? udid : $"{friendly} ({udid})";
    }

    private async Task InstallApp(string udid)
    {
        var appPath = _iosAppWatcher.LatestAppPath;
        if (string.IsNullOrEmpty(appPath))
        {
            LogStore.Instance.LogError($"No .app path found — configure iosAppDownloadPath in settings", udid);
            return;
        }

        using var logContext = LogStore.Instance.PushContext($"Installing {Path.GetFileName(appPath)} on {Label(udid)}", udid);
        var success = await _simulatorService.InstallApp(udid, appPath);

        if (success)
            LogStore.Instance.LogInfo($"✓ {udid}: App installed", udid);
        else
            LogStore.Instance.LogError($"✗ {udid}: Failed to install app", udid);
    }

    private async Task GrantPermissions(string udid)
    {
        var bundleId = SettingsService.Current.Settings.IosBundleId;
        if (string.IsNullOrEmpty(bundleId))
        {
            LogStore.Instance.LogError("No iOS bundle ID configured — set iosBundleId in settings", udid);
            return;
        }

        using var logContext = LogStore.Instance.PushContext($"Granting permissions for {bundleId} on {Label(udid)}", udid);

        if (await _simulatorService.GrantPermissions(udid, bundleId))
            LogStore.Instance.LogInfo($"✓ {udid}: All permissions granted", udid);
        else
            LogStore.Instance.LogError($"✗ {udid}: Failed to grant permissions", udid);
    }

    private Task LaunchApp(string udid)
    {
        var bundleId = SettingsService.Current.Settings.IosBundleId;
        if (string.IsNullOrEmpty(bundleId))
        {
            LogStore.Instance.LogError("No iOS bundle ID configured — set iosBundleId in settings", udid);
            return Task.CompletedTask;
        }

        using var logContext = LogStore.Instance.PushContext($"Launching {bundleId} on {Label(udid)}", udid);

        if (_simulatorService.LaunchApp(udid, bundleId))
            LogStore.Instance.LogInfo($"✓ {udid}: App launched", udid);
        else
            LogStore.Instance.LogError($"✗ {udid}: Failed to launch app", udid);

        return Task.CompletedTask;
    }

    private Task RelaunchApp(string udid)
    {
        var bundleId = SettingsService.Current.Settings.IosBundleId;
        if (string.IsNullOrEmpty(bundleId))
        {
            LogStore.Instance.LogError("No iOS bundle ID configured — set iosBundleId in settings", udid);
            return Task.CompletedTask;
        }

        using var logContext = LogStore.Instance.PushContext($"Relaunching {bundleId} on {Label(udid)}", udid);

        _simulatorService.TerminateApp(udid, bundleId);

        if (_simulatorService.LaunchApp(udid, bundleId))
            LogStore.Instance.LogInfo($"✓ {udid}: App relaunched", udid);
        else
            LogStore.Instance.LogError($"✗ {udid}: Failed to relaunch app", udid);

        return Task.CompletedTask;
    }

    private Task TakeScreenshot(string udid)
    {
        using var logContext = LogStore.Instance.PushContext($"Taking screenshot on {Label(udid)}", udid);

        var localPath = Path.Combine(Path.GetTempPath(), $"emgr_screenshot_{udid}.png");

        if (!_simulatorService.TakeScreenshot(udid, localPath))
        {
            LogStore.Instance.LogError($"✗ {udid}: Failed to take screenshot", udid);
            return Task.CompletedTask;
        }

        LogStore.Instance.LogInfo($"✓ {udid}: Screenshot saved to {localPath}", udid);

        if (_system.CopyImageToClipboard(localPath))
            LogStore.Instance.LogInfo($"✓ {udid}: Screenshot copied to clipboard", udid);
        else
            LogStore.Instance.LogWarning($"⚠ {udid}: Could not copy screenshot to clipboard", udid);

        return Task.CompletedTask;
    }

    private Task UninstallApp(string udid)
    {
        var bundleId = SettingsService.Current.Settings.IosBundleId;
        if (string.IsNullOrEmpty(bundleId))
        {
            LogStore.Instance.LogError("No iOS bundle ID configured — set iosBundleId in settings", udid);
            return Task.CompletedTask;
        }

        using var logContext = LogStore.Instance.PushContext($"Uninstalling {bundleId} from {Label(udid)}", udid);

        if (_simulatorService.UninstallApp(udid, bundleId))
            LogStore.Instance.LogInfo($"✓ {udid}: App uninstalled", udid);
        else
            LogStore.Instance.LogError($"✗ {udid}: Failed to uninstall app", udid);

        return Task.CompletedTask;
    }

    private async Task ChainOfCommands(string udid)
    {
        using var logContext = LogStore.Instance.PushContext($"Chain Of Commands on {Label(udid)}", udid);

        await UninstallApp(udid);

        await InstallApp(udid);

        await GrantPermissions(udid);

        await LaunchApp(udid);
    }

    private Task CollectLogs(string udid)
    {
        var bundleId = SettingsService.Current.Settings.IosBundleId;
        if (string.IsNullOrEmpty(bundleId))
        {
            LogStore.Instance.LogError("No iOS bundle ID configured — set iosBundleId in settings", udid);
            return Task.CompletedTask;
        }

        using var logContext = LogStore.Instance.PushContext($"Collecting logs for {bundleId} on {Label(udid)}", udid);

        var path = _simulatorService.CollectLogs(udid, bundleId, 15);
        LogStore.Instance.LogInfo($"✓ {udid}: Logs saved to {path}", udid);
        _system.OpenFile(path);

        return Task.CompletedTask;
    }

    private Task SetLocation(string udid) => _iosLocationService.SetLocationAsync(udid);

    private Task EraseSimulator(string udid)
    {
        using var logContext = LogStore.Instance.PushContext($"Erasing simulator {Label(udid)}", udid);

        _simulatorService.ShutdownSimulator(udid);
        _simulatorService.EraseSimulator(udid);

        LogStore.Instance.LogInfo($"✓ {udid}: Simulator erased", udid);
        return Task.CompletedTask;
    }
}
