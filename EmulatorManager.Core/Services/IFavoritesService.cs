namespace EmulatorManager.Services;

public interface IFavoritesService
{
    bool IsFavorite(string avdName);
    void SetFavorite(string avdName, bool value);
    IReadOnlySet<string> GetFavorites();

    bool IsSimulatorFavorite(string name, string versionNumber);
    void SetSimulatorFavorite(string name, string versionNumber, bool value);
    IReadOnlyDictionary<string, IReadOnlySet<string>> GetSimulatorFavorites();
}
