using CommunityToolkit.Mvvm.ComponentModel;
using EmulatorManager.Services;
using EmulatorManager.Services.Hotkey;

namespace EmulatorManager.ViewModels;

/// <summary>
/// ViewModel for MainWindow (Master Layout)
/// Responsibilities: Global controls (refresh button, hotkeys)
/// </summary>
public partial class MainWindowViewModel : ViewModelBase
{
    private readonly IHotkeyConfigurationService _hotkeyService;

    public IHotkeyConfigurationService HotkeyService => _hotkeyService;

    public MainWindowViewModel(
        INavigationService navigationService,
        IHotkeyConfigurationService hotkeyService) : base(navigationService)
    {
        _hotkeyService = hotkeyService;
    }

    protected override async Task OnInitializeAsync()
    {
        await _hotkeyService.LoadAsync();
    }
}
