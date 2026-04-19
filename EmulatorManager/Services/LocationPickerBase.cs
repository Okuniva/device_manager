using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EmulatorManager.Core.Helpers;
using EmulatorManager.Models;

namespace EmulatorManager.Services;

public abstract partial class LocationPickerBase : ObservableObject
{
    public const double AlmatyLat = 43.2220;
    public const double AlmatyLon = 76.8512;

    private readonly IUiDispatcher _ui;
    private readonly ICitySearchService _citySearch;
    private TaskCompletionSource<FavoriteLocation?>? _tcs;
    private readonly SemaphoreSlim _pickLock = new(1, 1);
    private CancellationTokenSource? _searchCts;
    protected const double Tolerance = 0.001;

    [ObservableProperty]
    private bool _isPickerVisible;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DraftCoordText))]
    private double _draftLatitude;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DraftCoordText))]
    private double _draftLongitude;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDraftLocation))]
    [NotifyPropertyChangedFor(nameof(DraftCoordText))]
    private bool _hasDraftPin;

    public string DraftCoordText => HasDraftPin
        ? CoordinateParser.Format(DraftLatitude, DraftLongitude)
        : string.Empty;

    [ObservableProperty]
    private string? _coordValidationError;

    [ObservableProperty]
    private string? _citySearchText;

    [ObservableProperty]
    private bool _hasCitySearchResults;

    public bool HasDraftLocation => HasDraftPin;

    public ObservableCollection<FavoriteLocation> PickerItems { get; } = new();
    public ObservableCollection<CityEntry> CitySearchResults { get; } = new();

    public event Action<double, double>? DraftLocationChanged;
    public event Action? FocusCoordRequested;
    public event Action? FocusCitySearchRequested;

    protected LocationPickerBase(IUiDispatcher ui, ICitySearchService citySearch)
    {
        _ui = ui;
        _citySearch = citySearch;
    }

    partial void OnCitySearchTextChanged(string? value)
    {
        LogStore.Instance.LogInfo($"[CitySearch] Text changed: '{value}'");
        _ = SearchCitiesAsync(value);
    }

    private async Task SearchCitiesAsync(string? query)
    {
        _searchCts?.Cancel();
        _searchCts = new CancellationTokenSource();
        var cts = _searchCts;

        try
        {
            await Task.Delay(250, cts.Token);

            if (string.IsNullOrWhiteSpace(query))
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    CitySearchResults.Clear();
                    HasCitySearchResults = false;
                });
                return;
            }

            LogStore.Instance.LogInfo($"[CitySearch] Searching for '{query}'");
            var results = await _citySearch.SearchAsync(query, cts.Token);
            LogStore.Instance.LogInfo($"[CitySearch] Got {results.Count} results for '{query}'");

            if (cts.IsCancellationRequested) return;

            MainThread.BeginInvokeOnMainThread(() =>
            {
                CitySearchResults.Clear();
                foreach (var r in results)
                    CitySearchResults.Add(r);
                HasCitySearchResults = CitySearchResults.Count > 0;
            });
        }
        catch (OperationCanceledException) { }
    }

    [RelayCommand]
    public void SelectCity(CityEntry? city)
    {
        if (city == null) return;

        DraftLatitude = city.Latitude;
        DraftLongitude = city.Longitude;
        CoordValidationError = null;
        HasDraftPin = true;
        CitySearchText = null;
        CitySearchResults.Clear();
        HasCitySearchResults = false;
        DraftLocationChanged?.Invoke(city.Latitude, city.Longitude);
    }

    public async Task SetLocationAsync(string deviceId)
    {
        var location = await PickAsync();
        if (location == null)
        {
            LogStore.Instance.LogInfo($"Set location cancelled on {Label(deviceId)}", deviceId);
            return;
        }

        if (!CoordinateParser.IsValidLatitude(location.Latitude) ||
            !CoordinateParser.IsValidLongitude(location.Longitude))
        {
            LogStore.Instance.LogError(
                $"Invalid coordinates: {location.Latitude}, {location.Longitude}", deviceId);
            return;
        }

        using var logContext = LogStore.Instance.PushContext($"Setting location on {Label(deviceId)}", deviceId);
        LogStore.Instance.LogInfo($"Location: {location.Name} ({location.Latitude:F6}, {location.Longitude:F6})", deviceId);

        await ApplyLocationAsync(deviceId, location.Latitude, location.Longitude);
    }

    protected abstract Task ApplyLocationAsync(string deviceId, double lat, double lon);

    public void OnMapClicked(double latitude, double longitude)
    {
        DraftLatitude = latitude;
        DraftLongitude = longitude;
        CoordValidationError = null;
        HasDraftPin = true;
        DraftLocationChanged?.Invoke(latitude, longitude);
    }

    public void UpdateDraftFromText(string? text = null)
    {
        text ??= string.Empty;
        LogStore.Instance.LogInfo($"[LocationPicker] UpdateDraftFromText: input='{text}'");

        var result = CoordinateParser.TryParseDetailed(text, out var lat, out var lon);
        LogStore.Instance.LogInfo($"[LocationPicker] Parse result: {result}, lat={lat}, lon={lon}");

        switch (result)
        {
            case CoordParseResult.Ok:
                DraftLatitude = lat;
                DraftLongitude = lon;
                CoordValidationError = null;
                HasDraftPin = true;
                DraftLocationChanged?.Invoke(lat, lon);
                break;
            case CoordParseResult.Empty:
                break;
            case CoordParseResult.OutOfRange:
                CoordValidationError = "Out of range. Latitude: -90..90, Longitude: -180..180";
                HasDraftPin = false;
                break;
            default:
                CoordValidationError = "Invalid format. Use: lat, lon (e.g. 43.2220, 76.8512)";
                HasDraftPin = false;
                break;
        }
    }

    [RelayCommand]
    public void SelectLocation(FavoriteLocation? location)
    {
        if (location == null) return;

        DraftLatitude = location.Latitude;
        DraftLongitude = location.Longitude;
        CoordValidationError = null;
        HasDraftPin = true;
        DraftLocationChanged?.Invoke(location.Latitude, location.Longitude);
    }

    [RelayCommand]
    public void ApplyDraft()
    {
        if (!HasDraftPin) return;

        var result = new FavoriteLocation
        {
            Name = "Custom",
            Latitude = DraftLatitude,
            Longitude = DraftLongitude,
        };

        IsPickerVisible = false;
        _tcs?.TrySetResult(result);
        _tcs = null;
        ResetDraft();
    }

    public void SaveFavorite(string name)
    {
        if (!HasDraftPin || string.IsNullOrWhiteSpace(name)) return;

        var loc = new FavoriteLocation
        {
            Name = name.Trim(),
            Latitude = DraftLatitude,
            Longitude = DraftLongitude,
        };

        var locations = SettingsService.Current.Settings.FavoriteLocations.ToList();
        locations.Add(loc);
        SaveMerged("favoriteLocations", locations);

        PickerItems.Add(loc);
        LogStore.Instance.LogInfo($"Saved favorite location: {loc.Name} ({loc.Latitude:F6}, {loc.Longitude:F6})");
    }

    [RelayCommand]
    public void ClosePicker()
    {
        IsPickerVisible = false;
        _tcs?.TrySetResult(null);
        _tcs = null;
        ResetDraft();
    }

    public void RequestCoordFocus() => FocusCoordRequested?.Invoke();
    public void RequestCitySearchFocus() => FocusCitySearchRequested?.Invoke();

    public (double Lat, double Lon) GetInitialCenter()
    {
        var favorites = SettingsService.Current.Settings.FavoriteLocations;
        if (favorites.Count > 0)
            return (favorites[0].Latitude, favorites[0].Longitude);
        return (AlmatyLat, AlmatyLon);
    }

    private async Task<FavoriteLocation?> PickAsync()
    {
        var existingTask = _tcs?.Task;
        if (existingTask != null)
            return await existingTask;

        await _pickLock.WaitAsync();
        try
        {
            if (_tcs == null)
            {
                _tcs = new TaskCompletionSource<FavoriteLocation?>();
                await _ui.RunAsync(() =>
                {
                    PickerItems.ReplaceIfChanged(
                        SettingsService.Current.Settings.FavoriteLocations,
                        (a, b) => a.Name == b.Name
                                  && Math.Abs(a.Latitude - b.Latitude) < Tolerance
                                  && Math.Abs(a.Longitude - b.Longitude) < Tolerance);
                    IsPickerVisible = true;
                });
            }

            return await _tcs.Task;
        }
        finally
        {
            _pickLock.Release();
        }
    }

    private void ResetDraft()
    {
        HasDraftPin = false;
        DraftLatitude = 0;
        DraftLongitude = 0;
        CoordValidationError = null;
    }

    private static void SaveMerged<T>(string key, T value)
    {
        var raw = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(SettingsService.Current.RawJson) ?? new();
        raw[key] = JsonSerializer.SerializeToElement(value);
        SettingsService.Current.SaveSettings(JsonSerializer.Serialize(raw, new JsonSerializerOptions { WriteIndented = true }));
    }

    protected static string Label(string deviceId)
    {
        var friendly = LogStore.Instance.GetDisplayName(deviceId);
        return friendly == deviceId ? deviceId : $"{friendly} ({deviceId})";
    }
}
