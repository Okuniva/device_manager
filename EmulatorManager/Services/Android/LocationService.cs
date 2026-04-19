using EmulatorManager.Models;

namespace EmulatorManager.Services.Android;

public class LocationService : LocationPickerBase, ILocationService
{
    private readonly IAdbService _adbService;

    public LocationService(IAdbService adbService, IUiDispatcher ui, ICitySearchService citySearch) : base(ui, citySearch)
    {
        _adbService = adbService;
    }

    protected override async Task ApplyLocationAsync(string deviceId, double lat, double lon)
    {
        if (!_adbService.SetEmuGeoFix(deviceId, lat, lon))
        {
            LogStore.Instance.LogError(
                $"✗ {deviceId}: Failed to set GPS location — device may not be an emulator", deviceId);
            return;
        }

        LogStore.Instance.LogInfo("GPS fix sent, verifying…", deviceId);
        await Task.Delay(1500);

        var current = _adbService.GetCurrentLocation(deviceId);
        if (current == null)
        {
            LogStore.Instance.LogWarning(
                $"⚠ {deviceId}: Could not read location from dumpsys — fix may still have applied", deviceId);
            return;
        }

        if (Math.Abs(current.Value.Lat - lat) < Tolerance &&
            Math.Abs(current.Value.Lon - lon) < Tolerance)
            LogStore.Instance.LogInfo(
                $"✓ {deviceId}: Location verified — {current.Value.Lat:F6}, {current.Value.Lon:F6}", deviceId);
        else
            LogStore.Instance.LogWarning(
                $"⚠ {deviceId}: Device reports {current.Value.Lat:F6}, {current.Value.Lon:F6} — expected {lat:F6}, {lon:F6}", deviceId);
    }
}
