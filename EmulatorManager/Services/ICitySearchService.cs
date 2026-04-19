using EmulatorManager.Models;

namespace EmulatorManager.Services;

public interface ICitySearchService
{
    bool IsLoaded { get; }
    IReadOnlyList<CityEntry> Search(string query, int maxResults = 10);
    Task<IReadOnlyList<CityEntry>> SearchAsync(string query, CancellationToken ct = default);
}
