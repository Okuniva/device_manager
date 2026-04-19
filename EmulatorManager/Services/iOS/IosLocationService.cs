
namespace EmulatorManager.Services.iOS;

public class IosLocationService : LocationPickerBase, IIosLocationService
{
    private readonly ISimulatorService _simulatorService;

    public IosLocationService(ISimulatorService simulatorService, IUiDispatcher ui, ICitySearchService citySearch) : base(ui, citySearch)
    {
        _simulatorService = simulatorService;
    }

    protected override Task ApplyLocationAsync(string udid, double lat, double lon)
    {
        if (_simulatorService.SetLocation(udid, lat, lon))
            LogStore.Instance.LogInfo($"✓ {udid}: Location set to {lat:F6}, {lon:F6}", udid);
        else
            LogStore.Instance.LogError($"✗ {udid}: Failed to set location", udid);

        return Task.CompletedTask;
    }
}
