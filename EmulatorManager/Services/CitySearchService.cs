using System.Diagnostics;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using EmulatorManager.Models;

namespace EmulatorManager.Services;

public class CitySearchService : ICitySearchService
{
    private static readonly HttpClient _httpClient = new()
    {
        DefaultRequestHeaders = { { "User-Agent", "EmulatorManager/1.0 (emulator testing tool)" } },
        Timeout = TimeSpan.FromSeconds(8),
    };

    private static readonly SemaphoreSlim _osmRateLock = new(1, 1);
    private static long _lastOsmRequestTicks = 0;
    private static readonly TimeSpan OsmMinInterval = TimeSpan.FromSeconds(1);

    private List<CityEntry> _cities = [];
    private readonly Task _loadTask;

    public bool IsLoaded { get; private set; }

    public CitySearchService()
    {
        _loadTask = LoadAsync();
    }

    private async Task LoadAsync()
    {
        try
        {
            using var stream = await FileSystem.OpenAppPackageFileAsync("cities5000_names_only.tsv");
            using var reader = new StreamReader(stream);

            var cities = new List<CityEntry>(70000);
            string? line;
            bool firstLine = true;

            while ((line = await reader.ReadLineAsync()) != null)
            {
                if (firstLine) { firstLine = false; continue; } // skip header

                var tab1 = line.IndexOf('\t');
                if (tab1 < 0) continue;
                var tab2 = line.IndexOf('\t', tab1 + 1);
                if (tab2 < 0) continue;
                var tab3 = line.IndexOf('\t', tab2 + 1);
                if (tab3 < 0) continue;
                var tab4 = line.IndexOf('\t', tab3 + 1);
                if (tab4 < 0) continue;

                var name = line[..tab1];
                var ascii = line[(tab1 + 1)..tab2];
                var latStr = line[(tab2 + 1)..tab3];
                var lonStr = line[(tab3 + 1)..tab4];
                var country = line[(tab4 + 1)..];

                if (!double.TryParse(latStr, NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)) continue;
                if (!double.TryParse(lonStr, NumberStyles.Float, CultureInfo.InvariantCulture, out var lon)) continue;

                cities.Add(new CityEntry(name, ascii, lat, lon, country));
            }

            _cities = cities;
            IsLoaded = true;
            LogStore.Instance.LogInfo($"[CitySearch] Loaded {_cities.Count} cities");
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"[CitySearch] Failed to load cities: {ex.Message}");
        }
    }

    public IReadOnlyList<CityEntry> Search(string query, int maxResults = 10)
    {
        if (string.IsNullOrWhiteSpace(query) || _cities.Count == 0)
            return [];

        var q = query.Trim();
        var results = new List<CityEntry>(maxResults);
        var seenIndices = new HashSet<int>();

        // Pass 1: prefix match (higher relevance)
        for (int i = 0; i < _cities.Count && results.Count < maxResults; i++)
        {
            var city = _cities[i];
            if (city.Name.StartsWith(q, StringComparison.OrdinalIgnoreCase) ||
                city.AsciiName.StartsWith(q, StringComparison.OrdinalIgnoreCase))
            {
                results.Add(city);
                seenIndices.Add(i);
            }
        }

        // Pass 2: contains match to fill remaining slots
        for (int i = 0; i < _cities.Count && results.Count < maxResults; i++)
        {
            if (seenIndices.Contains(i)) continue;
            var city = _cities[i];
            if (city.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                city.AsciiName.Contains(q, StringComparison.OrdinalIgnoreCase))
            {
                results.Add(city);
            }
        }

        return results;
    }

    public async Task<IReadOnlyList<CityEntry>> SearchAsync(string query, CancellationToken ct = default)
    {
        var localResults = await Task.Run(() => Search(query), ct);
        if (localResults.Count > 0)
            return localResults;

        LogStore.Instance.LogInfo($"[CitySearch] Local empty, falling back to OpenStreetMap for '{query}'");
        return await SearchOpenStreetMapAsync(query, ct);
    }

    private static async Task<IReadOnlyList<CityEntry>> SearchOpenStreetMapAsync(string query, CancellationToken ct)
    {
        using var logContext = LogStore.Instance.PushContext($"[CitySearch] OpenStreetMap: {query}", LogSources.Global);

        await _osmRateLock.WaitAsync(ct);
        try
        {
            var elapsed = TimeSpan.FromTicks(Stopwatch.GetTimestamp() - Interlocked.Read(ref _lastOsmRequestTicks));
            var remaining = OsmMinInterval - elapsed;
            if (remaining > TimeSpan.Zero)
                await Task.Delay(remaining, ct);

            Interlocked.Exchange(ref _lastOsmRequestTicks, Stopwatch.GetTimestamp());
        }
        finally
        {
            _osmRateLock.Release();
        }

        try
        {
            var encoded = Uri.EscapeDataString(query);
            var url = $"https://nominatim.openstreetmap.org/search?q={encoded}&format=json&limit=10&addressdetails=1";

            var json = await _httpClient.GetStringAsync(url, ct);
            var items = JsonSerializer.Deserialize<List<NominatimResult>>(json);
            if (items == null) return [];

            return items
                .Where(r => double.TryParse(r.Lat, NumberStyles.Float, CultureInfo.InvariantCulture, out _) &&
                            double.TryParse(r.Lon, NumberStyles.Float, CultureInfo.InvariantCulture, out _))
                .Select(r =>
                {
                    var lat = double.Parse(r.Lat!, NumberStyles.Float, CultureInfo.InvariantCulture);
                    var lon = double.Parse(r.Lon!, NumberStyles.Float, CultureInfo.InvariantCulture);
                    var name = r.Name ?? r.DisplayName ?? query;
                    var country = (r.Address?.CountryCode ?? "").ToUpperInvariant();
                    return new CityEntry(name, name, lat, lon, country);
                })
                .ToList();
        }
        catch (OperationCanceledException)
        {
            return [];
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"[CitySearch] OSM fallback failed: {ex.Message}");
            return [];
        }
    }

    private record NominatimResult
    {
        [JsonPropertyName("display_name")] public string? DisplayName { get; init; }
        [JsonPropertyName("name")] public string? Name { get; init; }
        [JsonPropertyName("lat")] public string? Lat { get; init; }
        [JsonPropertyName("lon")] public string? Lon { get; init; }
        [JsonPropertyName("address")] public NominatimAddress? Address { get; init; }
    }

    private record NominatimAddress
    {
        [JsonPropertyName("country_code")] public string? CountryCode { get; init; }
    }
}
