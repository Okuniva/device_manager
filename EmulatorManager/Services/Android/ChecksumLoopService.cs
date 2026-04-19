using EmulatorManager.Models;

namespace EmulatorManager.Services.Android;

public class ChecksumLoopService : IChecksumLoopService
{
    private readonly IApkStatusService _apkStatusService;
    private readonly IApkWatcherService _apkWatcherService;
    private readonly IUiDispatcher _ui;
    private readonly Func<IEnumerable<MainPageDeviceItem>> _getDisplayDevices;

    private readonly CancellationTokenSource _cts = new();
    private readonly SemaphoreSlim _checksumLock = new(1, 1);

    private volatile bool _isPaused;

    public ChecksumLoopService(
        IApkStatusService apkStatusService,
        IApkWatcherService apkWatcherService,
        IUiDispatcher ui,
        Func<IEnumerable<MainPageDeviceItem>> getDisplayDevices)
    {
        _apkStatusService = apkStatusService;
        _apkWatcherService = apkWatcherService;
        _ui = ui;
        _getDisplayDevices = getDisplayDevices;

        _apkWatcherService.ApkChanged += OnApkChanged;
    }

    public void Start()
    {
        _ = LoopAsync();
    }

    public void Pause() => _isPaused = true;
    public void Resume() => _isPaused = false;

    public async Task RunOnceAsync()
    {
        if (!_apkStatusService.IsEnabled) return;

        bool acquired;
        try { acquired = await _checksumLock.WaitAsync(0); }
        catch (ObjectDisposedException) { return; }
        if (!acquired) return;

        try
        {
            using (LogStore.Instance.PushContext("[Perf] RunChecksumCheck total", LogSources.Global))
            {
                List<AndroidDevice> snapshot;
                using (LogStore.Instance.PushContext("[Perf] RunChecksumCheck snapshot (RunAsync)", LogSources.Global))
                {
                    snapshot = await _ui.RunAsync(() =>
                        _getDisplayDevices()
                            .Where(d => d.IsOnline && d.AndroidDevice != null)
                            .Select(d => d.AndroidDevice!)
                            .ToList());
                }

                using (LogStore.Instance.PushContext("[Perf] RunChecksumCheck ApkStatusService.CheckAsync", LogSources.Global))
                {
                    await _apkStatusService.CheckAsync(snapshot, (deviceId, status, message, checksum) =>
                    {
                        _ui.Run(() =>
                        {
                            var item = _getDisplayDevices().FirstOrDefault(d =>
                                d.IsOnline && d.Device!.DeviceId == deviceId);
                            item?.AndroidDevice?.UpdateApkStatus(status, message, checksum);
                        });
                    });
                }
            }
        }
        finally
        {
            try { _checksumLock.Release(); } catch (ObjectDisposedException) { }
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

    private void OnApkChanged(object? sender, ApkChangedEventArgs e)
    {
        _ = RunOnceAsync();
    }

    public void Dispose()
    {
        _apkWatcherService.ApkChanged -= OnApkChanged;
        try { _cts.Cancel(); } catch (ObjectDisposedException) { }
        try { _cts.Dispose(); } catch (ObjectDisposedException) { }
        try { _checksumLock.Dispose(); } catch (ObjectDisposedException) { }
    }
}
