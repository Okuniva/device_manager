using EmulatorManager.Models;

namespace EmulatorManager.Services.iOS;

public static class SimulatorFavoritesFilter
{
    public static List<SimulatorDeviceInfo> GetOfflineFavorites(
        IEnumerable<SimulatorDeviceInfo> allSimulators,
        IReadOnlyDictionary<string, IReadOnlySet<string>> favorites,
        IReadOnlySet<string> onlineUdids)
    {
        if (favorites.Count == 0) return [];

        return allSimulators
            .Where(s => s.State != EmulatorState.Running
                        && !onlineUdids.Contains(s.Udid)
                        && favorites.TryGetValue(s.RuntimeVersionNumber, out var names)
                        && names.Contains(s.Name))
            .ToList();
    }
}
