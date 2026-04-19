using System.Collections.ObjectModel;
using EmulatorManager.Models;

namespace EmulatorManager.Services.Android;

public interface ILocationService
{
    bool IsPickerVisible { get; }
    ObservableCollection<FavoriteLocation> PickerItems { get; }

    double DraftLatitude { get; set; }
    double DraftLongitude { get; set; }
    string DraftCoordText { get; }
    bool HasDraftLocation { get; }
    string? CoordValidationError { get; }

    Task SetLocationAsync(string deviceId);
    void SelectLocation(FavoriteLocation? location);
    void ApplyDraft();
    void OnMapClicked(double latitude, double longitude);
    void UpdateDraftFromText(string? textOverride = null);
    void SaveFavorite(string name);
    void ClosePicker();
}
