using EmulatorManager.Models;

namespace EmulatorManager.Services.iOS;

public class IosVersionLoopService : IDisposable
{
    private readonly IIosAppStatusService _iosAppStatusService;
    private readonly IIosAppWatcherService _iosAppWatcher;
    private readonly IUiDispatcher _ui;
    private readonly Func<IEnumerable<MainPageDeviceItem>> _getDisplayDevices;

    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _versionLock = new(1, 1);

    private volatile bool _isPaused;

    public IosVersionLoopService(
        IIosAppStatusService iosAppStatusService,
        IIosAppWatcherService iosAppWatcher,
        IUiDispatcher ui,
        Func<IEnumerable<MainPageDeviceItem>> getDisplayDevices)
    {
        _iosAppStatusService = iosAppStatusService;
        _iosAppWatcher = iosAppWatcher;
        _ui = ui;
        _getDisplayDevices = getDisplayDevices;

        _iosAppWatcher.AppChanged += OnAppChanged;
    }

    public void Start()
    {
        _ = LoopAsync();
    }

    public void Pause() => _isPaused = true;
    public void Resume() => _isPaused = false;

    public async Task RunOnceAsync()
    {
        if (!_iosAppStatusService.IsEnabled) return;

        bool acquired;
        try { acquired = await _versionLock.WaitAsync(0); }
        catch (ObjectDisposedException) { return; }
        if (!acquired) return;

        try
        {
            var snapshot = await _ui.RunAsync(() =>
                _getDisplayDevices()
                    .Where(d => d.IsOnline && d.IosDevice != null)
                    .Select(d => d.IosDevice!)
                    .ToList());

            await _iosAppStatusService.CheckAsync(snapshot, (deviceId, status, message, version) =>
            {
                _ui.Run(() =>
                {
                    var item = _getDisplayDevices().FirstOrDefault(d =>
                        d.IsOnline && d.Device!.DeviceId == deviceId);
                    item?.IosDevice?.UpdateAppVersionStatus(status, message, version);
                });
            });
        }
        finally
        {
            try { _versionLock.Release(); } catch (ObjectDisposedException) { }
        }
    }

    private async Task LoopAsync()
    {
        try
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(30));

            while (await timer.WaitForNextTickAsync(_cts.Token))
            {
                if (_isPaused) continue;
                await RunOnceAsync();
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void OnAppChanged(object? sender, IosAppChangedEventArgs e)
    {
        _ = RunOnceAsync();
    }

    public void Dispose()
    {
        _iosAppWatcher.AppChanged -= OnAppChanged;
        try { _cts.Cancel(); } catch (ObjectDisposedException) { }
        try { _cts.Dispose(); } catch (ObjectDisposedException) { }
        try { _versionLock.Dispose(); } catch (ObjectDisposedException) { }
    }
}
