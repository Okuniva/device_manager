using System.Text.Json;

namespace EmulatorManager.Services;

public class FavoritesService : IFavoritesService
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    public bool IsFavorite(string avdName) =>
        SettingsService.Current.Settings.FavoriteAvds.Contains(avdName, StringComparer.Ordinal);

    public IReadOnlySet<string> GetFavorites() =>
        SettingsService.Current.Settings.FavoriteAvds.ToHashSet(StringComparer.Ordinal);

    public void SetFavorite(string avdName, bool value)
    {
        var avds = SettingsService.Current.Settings.FavoriteAvds.ToList();

        if (value && !avds.Contains(avdName, StringComparer.Ordinal))
            avds.Add(avdName);
        else if (!value)
            avds.RemoveAll(f => StringComparer.Ordinal.Equals(f, avdName));

        SaveMerged("favoriteAvds", avds);
    }

    public bool IsSimulatorFavorite(string name, string versionNumber)
    {
        var favorites = SettingsService.Current.Settings.FavoriteSimulators;
        var key = favorites.Keys.FirstOrDefault(k => string.Equals(k, versionNumber, StringComparison.OrdinalIgnoreCase));
        return key != null && favorites[key].Contains(name, StringComparer.OrdinalIgnoreCase);
    }

    public void SetSimulatorFavorite(string name, string versionNumber, bool value)
    {
        var favorites = SettingsService.Current.Settings.FavoriteSimulators
            .ToDictionary(kv => kv.Key, kv => kv.Value.ToList());

        var existingKey = favorites.Keys.FirstOrDefault(k => string.Equals(k, versionNumber, StringComparison.OrdinalIgnoreCase))
                          ?? versionNumber;

        favorites.TryGetValue(existingKey, out var names);
        names ??= [];

        if (value && !names.Contains(name, StringComparer.OrdinalIgnoreCase))
            names.Add(name);
        else if (!value)
            names.RemoveAll(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));

        if (names.Count == 0)
            favorites.Remove(existingKey);
        else
            favorites[existingKey] = names;

        SaveMerged("favoriteSimulators", favorites);
    }

    public IReadOnlyDictionary<string, IReadOnlySet<string>> GetSimulatorFavorites() =>
        SettingsService.Current.Settings.FavoriteSimulators
            .ToDictionary(
                kv => kv.Key,
                kv => (IReadOnlySet<string>)kv.Value.ToHashSet(StringComparer.OrdinalIgnoreCase));

    private static void SaveMerged<T>(string key, T value)
    {
        var raw = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(SettingsService.Current.RawJson) ?? new();
        raw[key] = JsonSerializer.SerializeToElement(value);
        SettingsService.Current.SaveSettings(JsonSerializer.Serialize(raw, JsonOpts));
    }
}
