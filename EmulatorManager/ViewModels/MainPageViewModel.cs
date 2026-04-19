using System.Collections.ObjectModel;
using System.Collections.Specialized;
using CommunityToolkit.Maui.Alerts;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EmulatorManager.Models;
using EmulatorManager.Services;
using EmulatorManager.Services.Android;
using EmulatorManager.Services.Hotkey;
using EmulatorManager.Services.iOS;

namespace EmulatorManager.ViewModels;

public partial class MainPageViewModel : ViewModelBase, IDisposable
{
    private readonly IDeviceService _deviceService;
    private readonly IAdbService _adbService;
    private readonly ISimulatorService _simulatorService;
    private readonly IAppLifecycleService _lifecycle;
    private readonly IUiDispatcher _ui;
    private readonly DeviceRefreshOrchestrator _refreshOrchestrator;
    private readonly IChecksumLoopService _checksumLoop;
    private readonly IosVersionLoopService _iosVersionLoop;

    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private bool _refreshRequested;
    private volatile bool _isDisposed;

    [ObservableProperty]
    private ObservableCollection<MainPageDeviceItem> _displayDevices = new();

    [ObservableProperty]
    private bool _isGlobalLoading;

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private bool _isMergeMode;

    [ObservableProperty]
    private bool _showMergeableCommands;

    [ObservableProperty]
    private bool _showPerDeviceColumns;

    [ObservableProperty]
    private bool _showOnlinePlusFavorites = true;

    [ObservableProperty]
    private string? _selectedDeviceId;

    public List<TestCommand> AndroidMergeableCommands { get; } = new();
    public List<TestCommand> AndroidSeparatedCommands { get; } = new();
    public List<TestCommand> IosMergeableCommands { get; } = new();
    public List<TestCommand> IosSeparatedCommands { get; } = new();
    public List<TestCommand> AndroidAllCommands { get; } = new();
    public List<TestCommand> IosAllCommands { get; } = new();

    [ObservableProperty]
    private double _onlineDevicesMergeRowWidth;

    [ObservableProperty]
    private double _onlineAndroidDevicesMergeRowWidth;

    [ObservableProperty]
    private double _onlineIosDevicesMergeRowWidth;

    [ObservableProperty]
    private bool _hasOnlineAndroidDevices;

    [ObservableProperty]
    private bool _hasOnlineIosDevices;

    [ObservableProperty]
    private string? _latestApkInfo;

    [ObservableProperty]
    private string? _latestIosAppInfo;

    [ObservableProperty]
    private bool _isAutoRefreshEnabled;

    public MainPageViewModel(
        INavigationService navigationService,
        IDeviceService deviceService,
        IApkStatusService apkStatusService,
        IApkWatcherService apkWatcherService,
        IIosAppStatusService iosAppStatusService,
        IIosAppWatcherService iosAppWatcherService,
        IUiDispatcher uiDispatcher,
        AndroidActions androidActions,
        IosActions iosActions,
        IAdbService adbService,
        ISimulatorService simulatorService,
        IFavoritesService favoritesService,
        IAppLifecycleService lifecycle) : base(navigationService)
    {
        using var _ = LogStore.Instance.PushContext("[Perf] MainPageViewModel ctor", LogSources.Global);
        _deviceService = deviceService;
        _adbService = adbService;
        _simulatorService = simulatorService;
        _ui = uiDispatcher;
        _lifecycle = lifecycle;

        _refreshOrchestrator = new DeviceRefreshOrchestrator(
            deviceService, adbService, simulatorService, favoritesService);

        _checksumLoop = new ChecksumLoopService(
            apkStatusService, apkWatcherService, uiDispatcher,
            () => DisplayDevices);

        _iosVersionLoop = new IosVersionLoopService(
            iosAppStatusService, iosAppWatcherService, uiDispatcher,
            () => DisplayDevices);

        _lifecycle.Sleeping += OnSleeping;
        _lifecycle.Resuming += OnResuming;

        var androidIdx = 1;
        foreach (var cmd in androidActions.TestCommands)
        {
            if (cmd.IgnoreMerge)
                AndroidSeparatedCommands.Add(cmd);
            else
            {
                cmd.ShortcutIndex = androidIdx++;
                AndroidMergeableCommands.Add(cmd);
            }
        }
        AndroidAllCommands.AddRange(AndroidMergeableCommands);
        AndroidAllCommands.AddRange(AndroidSeparatedCommands);

        var iosIdx = 1;
        foreach (var cmd in iosActions.TestCommands)
        {
            if (cmd.IgnoreMerge)
                IosSeparatedCommands.Add(cmd);
            else
            {
                cmd.ShortcutIndex = iosIdx++;
                IosMergeableCommands.Add(cmd);
            }
        }
        IosAllCommands.AddRange(IosMergeableCommands);
        IosAllCommands.AddRange(IosSeparatedCommands);

        DisplayDevices.CollectionChanged += OnDisplayDevicesCollectionChanged;
        apkWatcherService.ApkChanged += (_, e) => LatestApkInfo = e.ApkInfo;
        LatestApkInfo = apkWatcherService.LatestApkInfo;
        iosAppWatcherService.AppChanged += (_, e) => LatestIosAppInfo = e.AppInfo;
        LatestIosAppInfo = iosAppWatcherService.LatestAppInfo;
    }

    protected override async Task OnInitializeAsync()
    {
        await RefreshDevicesAsync();

        if (IsAutoRefreshEnabled)
        {
            _checksumLoop.Start();
            _iosVersionLoop.Start();
        }
    }

    [RelayCommand]
    private async Task ToggleAutoRefreshAsync()
    {
        IsAutoRefreshEnabled = !IsAutoRefreshEnabled;
        LogStore.Instance.LogInfo($"Auto-refresh {(IsAutoRefreshEnabled ? "enabled" : "disabled")}");
        if (IsAutoRefreshEnabled)
        {
            _checksumLoop.Start();
            _iosVersionLoop.Start();
            await RefreshDevicesAsync();
        }
    }

    // ── Lifecycle ────────────────────────────────────────────────────

    private void OnSleeping(object? sender, EventArgs e)
    {
        _checksumLoop.Pause();
        _iosVersionLoop.Pause();
    }

    private void OnResuming(object? sender, EventArgs e)
    {
        _checksumLoop.Resume();
        _iosVersionLoop.Resume();
        if (IsAutoRefreshEnabled)
            _ = RefreshDevicesAsync();
    }

    // ── Commands ─────────────────────────────────────────────────────

    [RelayCommand]
    private async Task RefreshDevicesAsync()
    {
        if (!await _refreshLock.WaitAsync(0))
        {
            _refreshRequested = true;
            return;
        }

        IsGlobalLoading = true;
        _refreshRequested = false;
        ErrorMessage = null;

        try
        {
            using (LogStore.Instance.PushContext("[Perf] RefreshDevices total", LogSources.Global))
            {
                var result = await _refreshOrchestrator.FetchDevicesAsync(ShowOnlinePlusFavorites);

                if (_isDisposed) return;

                var unchanged = await _ui.RunAsync(() =>
                    _refreshOrchestrator.IsDeviceListUnchanged(DisplayDevices, result));
                if (unchanged)
                {
                    await _checksumLoop.RunOnceAsync();
                    await _iosVersionLoop.RunOnceAsync();
                    return;
                }

                _refreshOrchestrator.SyncLogSources(result.OnlineAndroidDevices, result.OnlineIosDevices);

                using (LogStore.Instance.PushContext("[Perf] RefreshDevices RunAsync(UI rebuild)", LogSources.Global))
                {
                    await _ui.RunAsync(() =>
                    {
                        DisplayDevices.CollectionChanged -= OnDisplayDevicesCollectionChanged;

                        DisplayDevices.Clear();

                        foreach (var device in result.OnlineAndroidDevices)
                            DisplayDevices.Add(new MainPageDeviceItem(device));

                        foreach (var device in result.OnlineIosDevices)
                            DisplayDevices.Add(new MainPageDeviceItem(device));

                        foreach (var avdName in result.OfflineFavoriteAvds)
                            DisplayDevices.Add(new MainPageDeviceItem(avdName));

                        foreach (var sim in result.OfflineFavoriteSimulators)
                            DisplayDevices.Add(new MainPageDeviceItem(sim));

                        DisplayDevices.CollectionChanged += OnDisplayDevicesCollectionChanged;
                        ApplySelectionAfterRefresh();
                        RefreshVisibility();
                    });
                }

                await _checksumLoop.RunOnceAsync();
                await _iosVersionLoop.RunOnceAsync();
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error fetching devices: {ex.Message}";
            LogStore.Instance.LogError($"Error fetching devices: {ex.Message}", LogSources.Global);
        }
        finally
        {
            IsGlobalLoading = false;
            _refreshRequested = false;
            try { _refreshLock.Release(); } catch (ObjectDisposedException) { }
        }
    }

    [RelayCommand]
    private async Task StopEmulatorAsync(string deviceId)
    {
        var item = DisplayDevices.FirstOrDefault(d =>
            d.IsOnline && d.Device!.DeviceId == deviceId);
        if (item?.Device?.IsLoading == true || IsGlobalLoading) return;

        item!.Device!.IsLoading = true;

        try
        {
            if (item.Platform == EmulatorPlatform.IOS)
            {
                await Task.Run(() => _simulatorService.ShutdownSimulator(deviceId));
            }
            else
            {
                await _deviceService.StopEmulatorAsync(deviceId);
            }
            await Task.Delay(1000);
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error stopping emulator: {ex.Message}";
            LogStore.Instance.LogError(ex.Message, deviceId);
        }
        finally
        {
            item.Device.IsLoading = false;
        }

        await RefreshDevicesAsync();
    }

    [RelayCommand]
    private async Task RunEmulatorAsync(string avdNameOrUdid)
    {
        try
        {
            var item = DisplayDevices.FirstOrDefault(d => !d.IsOnline && d.DeviceName == avdNameOrUdid);
            if (item?.Platform == EmulatorPlatform.IOS)
            {
                var udid = item.OfflineUdid ?? avdNameOrUdid;
                using var logContext = LogStore.Instance.PushContext($"Booting iOS simulator: {avdNameOrUdid}", LogSources.Global);
                await Task.Run(() => _simulatorService.BootSimulator(udid));
            }
            else
            {
                using var logContext = LogStore.Instance.PushContext($"Starting emulator: {avdNameOrUdid}", LogSources.Global);
                await Task.Run(() => _adbService.StartEmulator(avdNameOrUdid));
            }
            await Task.Delay(2000);
            await RefreshDevicesAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error starting emulator: {ex.Message}";
            LogStore.Instance.LogError(ex.Message, LogSources.Global);
        }
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private async Task ExecuteCommandAsync(DeviceCommandParameter parameter)
    {
        if (parameter.Command.Action == null || IsGlobalLoading || _refreshRequested) return;

        var item = DisplayDevices.FirstOrDefault(d =>
            d.IsOnline && d.Device!.DeviceId == parameter.DeviceId);
        if (item == null || item.Device!.IsLoading) return;
        if (parameter.Command.Platform != item.Platform)
            return;

        item.Device.IsLoading = true;

        try
        {
            using var logContext = LogStore.Instance.PushContext($"Executing '{parameter.Command.Name}' on {parameter.DeviceId}", parameter.DeviceId);
            await parameter.Command.Action!(parameter.DeviceId);

            if (parameter.Command.PostExecuteHint == PostExecuteHint.RefreshApkStatus)
                await _checksumLoop.RunOnceAsync();
            else if (parameter.Command.PostExecuteHint == PostExecuteHint.RefreshIosAppStatus)
                await _iosVersionLoop.RunOnceAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error executing command: {ex.Message}";
            LogStore.Instance.LogError(ex.Message, parameter.DeviceId);
        }
        finally
        {
            item.Device.IsLoading = false;
        }
    }

    [RelayCommand]
    private async Task ExecuteCommandOnAllAsync(TestCommand testCommand)
    {
        if (testCommand?.Action == null || IsGlobalLoading) return;

        using var logContext = LogStore.Instance.PushContext($"Executing '{testCommand.Name}' on all devices", LogSources.Global);

        var onlineItems = DisplayDevices
            .Where(d => d.IsOnline && d.Platform == testCommand.Platform)
            .ToList();
        await Task.WhenAll(onlineItems.Select(item =>
            ExecuteCommandAsync(new DeviceCommandParameter(testCommand, item.Device!.DeviceId))));

        LogStore.Instance.LogInfo($"Completed '{testCommand.Name}' on all devices", LogSources.Global);
    }

    [RelayCommand]
    private void SelectDevice(string? selectionKey)
    {
        if (string.IsNullOrEmpty(selectionKey)) return;
        if (DisplayDevices.Count == 1) return;
        SelectedDeviceId = selectionKey;
    }

    [RelayCommand]
    private Task CopyDeviceIdAsync(string? deviceId)
    {
        if (string.IsNullOrEmpty(deviceId))
            return Task.CompletedTask;
        return MainThread.InvokeOnMainThreadAsync(async () =>
        {
            try
            {
                await Clipboard.Default.SetTextAsync(deviceId);
                var toast = Toast.Make("Device ID copied", CommunityToolkit.Maui.Core.ToastDuration.Short, 14);
                await toast.Show();
            }
            catch (Exception ex)
            {
                LogStore.Instance.LogError($"Copy device ID failed: {ex.Message}");
            }
        });
    }

    public void SetMergeMode(bool enabled)
    {
        IsMergeMode = enabled;
    }

    public Action? GetHotkeyAction(string commandName) =>
        HotkeyResolver.Resolve(commandName, this, DisplayDevices);

    partial void OnIsMergeModeChanged(bool value) => RefreshVisibility();

    partial void OnShowOnlinePlusFavoritesChanged(bool value) => _ = RefreshDevicesAsync();

    private void OnDisplayDevicesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        => RefreshVisibility();

    private void ApplySelectionAfterRefresh()
    {
        if (DisplayDevices.Count == 0)
        {
            SelectedDeviceId = null;
            return;
        }
        if (DisplayDevices.Count == 1)
        {
            SelectedDeviceId = DisplayDevices[0].SelectionKey;
            return;
        }
        var keys = DisplayDevices.Select(d => d.SelectionKey).ToHashSet();
        if (keys.Contains(SelectedDeviceId ?? ""))
            return;
        var lastOnline = DisplayDevices.LastOrDefault(d => d.IsOnline);
        SelectedDeviceId = lastOnline != null ? lastOnline.SelectionKey : DisplayDevices[0].SelectionKey;
    }

    private const double DeviceColumnWidth = 220;
    private const double DeviceColumnSpacing = 16;

    private void RefreshVisibility()
    {
        var hasOnlineDevice = DisplayDevices.Any(d => d.IsOnline);
        ShowMergeableCommands = IsMergeMode && hasOnlineDevice;
        ShowPerDeviceColumns = !IsMergeMode && DisplayDevices.Count > 0;

        var onlineAndroidCount = DisplayDevices.Count(d => d.IsOnline && d.Platform == EmulatorPlatform.Android);
        var onlineIosCount = DisplayDevices.Count(d => d.IsOnline && d.Platform == EmulatorPlatform.IOS);
        var onlineCount = onlineAndroidCount + onlineIosCount;

        HasOnlineAndroidDevices = onlineAndroidCount > 0;
        HasOnlineIosDevices = onlineIosCount > 0;

        OnlineAndroidDevicesMergeRowWidth = onlineAndroidCount > 0
            ? onlineAndroidCount * DeviceColumnWidth + (onlineAndroidCount - 1) * DeviceColumnSpacing
            : 0;
        OnlineIosDevicesMergeRowWidth = onlineIosCount > 0
            ? onlineIosCount * DeviceColumnWidth + (onlineIosCount - 1) * DeviceColumnSpacing
            : 0;
        OnlineDevicesMergeRowWidth = onlineCount > 0
            ? onlineCount * DeviceColumnWidth + (onlineCount - 1) * DeviceColumnSpacing
            : 0;
    }

    // ── IDisposable ──────────────────────────────────────────────────

    public void Dispose()
    {
        _isDisposed = true;
        DisplayDevices.CollectionChanged -= OnDisplayDevicesCollectionChanged;
        _lifecycle.Sleeping -= OnSleeping;
        _lifecycle.Resuming -= OnResuming;

        _checksumLoop.Dispose();
        _iosVersionLoop.Dispose();
        try { _refreshLock.Dispose(); } catch (ObjectDisposedException) { }
    }
}
