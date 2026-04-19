using System.Collections.ObjectModel;
using EmulatorManager.Models;

namespace EmulatorManager.Services.Hotkey;

public interface IHotkeyConfigurationService
{
    ObservableCollection<HotkeyConfig> Hotkeys { get; }
    Task LoadAsync();
    Task ResetToDefaultsAsync();
}
