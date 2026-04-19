using EmulatorManager.Models;
using EmulatorManager.Services.Android;
using EmulatorManager.Services.iOS;

namespace EmulatorManager.Services;

public record DeviceRefreshResult(
    IReadOnlyList<AndroidDevice> OnlineAndroidDevices,
    IReadOnlyList<IosSimulatorDevice> OnlineIosDevices,
    List<string> OfflineFavoriteAvds,
    List<SimulatorDeviceInfo> OfflineFavoriteSimulators,
    bool Unchanged);

public class DeviceRefreshOrchestrator
{
    private readonly IDeviceService _deviceService;
    private readonly IAdbService _adbService;
    private readonly ISimulatorService _simulatorService;
    private readonly IFavoritesService _favoritesService;

    public DeviceRefreshOrchestrator(
        IDeviceService deviceService,
        IAdbService adbService,
        ISimulatorService simulatorService,
        IFavoritesService favoritesService)
    {
        _deviceService = deviceService;
        _adbService = adbService;
        _simulatorService = simulatorService;
        _favoritesService = favoritesService;
    }

    public async Task<DeviceRefreshResult> FetchDevicesAsync(bool showFavorites)
    {
        IReadOnlyList<AndroidDevice> freshDevices;
        using (LogStore.Instance.PushContext("[Perf] RefreshDevices GetDevicesAsync", LogSources.Global))
        {
            try { freshDevices = await _deviceService.GetDevicesAsync(); }
            catch (Exception ex)
            {
                LogStore.Instance.LogError($"[ADB] Failed to fetch Android devices: {ex.Message}");
                freshDevices = [];
            }
        }

        List<SimulatorDeviceInfo> allSimulators;
        using (LogStore.Instance.PushContext("[Perf] RefreshDevices GetIosSimulators", LogSources.Global))
        {
            allSimulators = await Task.Run(() =>
            {
                try { return _simulatorService.GetDevices(); }
                catch { return []; }
            });
        }

        IReadOnlyList<IosSimulatorDevice> iosDevices = allSimulators
            .Where(s => s.State == EmulatorState.Running)
            .Select(s => new IosSimulatorDevice(s))
            .ToArray();

        List<string> favoriteOfflineAvds = [];
        List<SimulatorDeviceInfo> offlineFavoriteSimulators = [];
        if (showFavorites)
        {
            var favorites = _favoritesService.GetFavorites();
            var onlineAvdNames = freshDevices
                .Select(d => d.AdbDeviceInfo.AvdName ?? d.DeviceId)
                .ToHashSet();
            List<string> allAvds;
            using (LogStore.Instance.PushContext("[Perf] RefreshDevices GetAvailableAvds", LogSources.Global))
            {
                allAvds = await Task.Run(() => _adbService.GetAvailableAvds());
            }
            favoriteOfflineAvds = allAvds
                .Where(avd => !onlineAvdNames.Contains(avd) && favorites.Contains(avd))
                .ToList();

            var favoriteSimulators = _favoritesService.GetSimulatorFavorites();
            LogStore.Instance.LogInfo(
                $"[Favorites] iOS: {favoriteSimulators.Count} version(s) with favorites configured",
                LogSources.Global);
            var onlineSimUdids = iosDevices.Select(d => d.SimInfo.Udid).ToHashSet(StringComparer.OrdinalIgnoreCase);
            offlineFavoriteSimulators = SimulatorFavoritesFilter.GetOfflineFavorites(
                allSimulators, favoriteSimulators, onlineSimUdids);
            LogStore.Instance.LogInfo(
                $"[Favorites] iOS offline favorites: {offlineFavoriteSimulators.Count} — [{string.Join(", ", offlineFavoriteSimulators.Select(s => $"{s.Name} ({s.Udid})"))}]",
                LogSources.Global);
        }

        return new DeviceRefreshResult(freshDevices, iosDevices, favoriteOfflineAvds, offlineFavoriteSimulators, false);
    }

    public bool IsDeviceListUnchanged(
        IReadOnlyList<MainPageDeviceItem> displayDevices,
        DeviceRefreshResult result)
    {
        var existingOnline = displayDevices.Where(d => d.IsOnline).ToList();
        var existingOfflineAndroid = displayDevices.Where(d => !d.IsOnline && d.Platform == EmulatorPlatform.Android).ToList();
        var existingOfflineIos = displayDevices.Where(d => !d.IsOnline && d.Platform == EmulatorPlatform.IOS).ToList();

        var totalNewOnline = result.OnlineAndroidDevices.Count + result.OnlineIosDevices.Count;

        if (existingOnline.Count != totalNewOnline
            || existingOfflineAndroid.Count != result.OfflineFavoriteAvds.Count
            || existingOfflineIos.Count != result.OfflineFavoriteSimulators.Count)
            return false;

        // Compare Android devices
        var existingAndroid = existingOnline.Where(d => d.Platform == EmulatorPlatform.Android).ToList();
        if (existingAndroid.Count != result.OnlineAndroidDevices.Count)
            return false;
        for (var i = 0; i < result.OnlineAndroidDevices.Count; i++)
        {
            if (existingAndroid[i].AndroidDevice?.AdbDeviceInfo != result.OnlineAndroidDevices[i].AdbDeviceInfo)
                return false;
        }

        // Compare iOS devices
        var existingIos = existingOnline.Where(d => d.Platform == EmulatorPlatform.IOS).ToList();
        if (existingIos.Count != result.OnlineIosDevices.Count)
            return false;
        for (var i = 0; i < result.OnlineIosDevices.Count; i++)
        {
            if (existingIos[i].IosDevice?.SimInfo != result.OnlineIosDevices[i].SimInfo)
                return false;
        }

        for (var i = 0; i < result.OfflineFavoriteAvds.Count; i++)
        {
            if (existingOfflineAndroid[i].AvdName != result.OfflineFavoriteAvds[i])
                return false;
        }

        for (var i = 0; i < result.OfflineFavoriteSimulators.Count; i++)
        {
            if (existingOfflineIos[i].DeviceName != result.OfflineFavoriteSimulators[i].Name)
                return false;
        }

        return true;
    }

    public void SyncLogSources(IReadOnlyList<AndroidDevice> androidDevices, IReadOnlyList<IosSimulatorDevice> iosDevices)
    {
        var freshIds = androidDevices.Select(d => d.DeviceId)
            .Concat(iosDevices.Select(d => d.DeviceId))
            .ToHashSet();
        foreach (var gone in LogStore.Instance.SourceLogs.Keys
                     .Where(k => k != LogSources.Global && !freshIds.Contains(k)).ToList())
            LogStore.Instance.UnregisterSourceName(gone);
        foreach (var d in androidDevices)
            LogStore.Instance.RegisterSourceName(d.DeviceId, d.DisplayName);
        foreach (var d in iosDevices)
            LogStore.Instance.RegisterSourceName(d.DeviceId, d.DisplayName);
    }
}
