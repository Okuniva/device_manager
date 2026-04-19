using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EmulatorManager.Models;
using EmulatorManager.Services;
using EmulatorManager.Services.Hotkey;

namespace EmulatorManager.ViewModels;

public partial class KeymapViewModel : ViewModelBase
{
    private static readonly string[] NavigationCommands =
        ["NavigateToMainPage", "NavigateToAllDevices", "NavigateToDebug", "NavigateToSettings", "NavigateToKeymap"];

    private static readonly string[] ApplicationCommands =
        ["Quit", "CloseWindow", "RefreshDevices", "ToggleFavoritesFilter"];

    private static readonly string[] MergeModeCommands =
        ["ToggleMergeMode"];

    private static readonly string[] LocationCommands =
        ["LocationPickerClose", "LocationPickerFocusCoord"];

    private readonly IHotkeyConfigurationService _hotkeyService;
    private (string Key, string Modifiers)? _snapshot;

    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private HotkeyConfig? _editingHotkey;
    [ObservableProperty] private bool _isEditing;
    [ObservableProperty] private string? _conflictMessage;

    // Edit panel fields
    [ObservableProperty] private string _pendingKey = string.Empty;
    [ObservableProperty] private bool _pendingCmd;
    [ObservableProperty] private bool _pendingShift;
    [ObservableProperty] private bool _pendingCtrl;
    [ObservableProperty] private bool _pendingAlt;

    public KeymapViewModel(INavigationService navigationService, IHotkeyConfigurationService hotkeyService)
        : base(navigationService)
    {
        _hotkeyService = hotkeyService;
    }

    public IReadOnlyList<HotkeyConfig> FilteredHotkeys
    {
        get
        {
            var all = _hotkeyService.Hotkeys;
            if (string.IsNullOrWhiteSpace(SearchText)) return all;
            return all.Where(h =>
                h.CommandName.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                h.Binding.Key.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
                h.Binding.Modifiers.Contains(SearchText, StringComparison.OrdinalIgnoreCase)).ToList();
        }
    }

    public IReadOnlyList<HotkeyGroup> Groups
    {
        get
        {
            var all = _hotkeyService.Hotkeys.ToList();
            var result = new List<HotkeyGroup>();

            void AddGroup(string name, IEnumerable<HotkeyConfig> items)
            {
                var list = items.ToList();
                if (list.Count > 0)
                    result.Add(new HotkeyGroup(name, list));
            }

            AddGroup("Navigation", all.Where(h => NavigationCommands.Contains(h.CommandName)));
            AddGroup("Application", all.Where(h => ApplicationCommands.Contains(h.CommandName)));
            AddGroup("Merge Mode", all.Where(h => MergeModeCommands.Contains(h.CommandName)));
            AddGroup("Location Picker", all.Where(h => LocationCommands.Contains(h.CommandName)));

            var knownNames = NavigationCommands
                .Concat(ApplicationCommands)
                .Concat(MergeModeCommands)
                .Concat(LocationCommands)
                .ToHashSet();

            AddGroup("Test Commands", all.Where(h =>
                !knownNames.Contains(h.CommandName) && h.CommandName.StartsWith("TestCommand_")));
            AddGroup("Device Selection", all.Where(h =>
                !knownNames.Contains(h.CommandName) && h.CommandName.StartsWith("SelectDevice_")));
            AddGroup("Devices", all.Where(h =>
                !knownNames.Contains(h.CommandName) &&
                !h.CommandName.StartsWith("TestCommand_") &&
                !h.CommandName.StartsWith("SelectDevice_")));

            return result;
        }
    }

    partial void OnSearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(FilteredHotkeys));
        OnPropertyChanged(nameof(Groups));
    }

    public void StartEditing(HotkeyConfig hotkey)
    {
        EditingHotkey = hotkey;
        IsEditing = true;
        _snapshot = (hotkey.Binding.Key, hotkey.Binding.Modifiers);
        PendingKey = hotkey.Binding.Key;
        var mods = ParseModifiers(hotkey.Binding.Modifiers);
        PendingCmd = mods.Contains("cmd");
        PendingShift = mods.Contains("shift");
        PendingCtrl = mods.Contains("ctrl");
        PendingAlt = mods.Contains("alt");
    }

    public void ApplyBinding()
    {
        if (EditingHotkey == null) return;
        ApplyBinding(PendingKey.Trim(), BuildModifiers());
    }

    public void ApplyBinding(string key, string modifiers)
    {
        if (EditingHotkey == null) return;

        var conflict = _hotkeyService.Hotkeys.FirstOrDefault(h =>
            h != EditingHotkey &&
            string.Equals(h.Binding.Key, key, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(h.Binding.Modifiers, modifiers, StringComparison.OrdinalIgnoreCase));

        if (conflict != null)
        {
            ConflictMessage = $"Conflicts with '{conflict.CommandName}' — its binding will be cleared.";
            conflict.Binding.Key = string.Empty;
            conflict.Binding.Modifiers = string.Empty;
        }
        else
        {
            ConflictMessage = null;
        }

        EditingHotkey.Binding.Key = key;
        EditingHotkey.Binding.Modifiers = modifiers;
        EditingHotkey = null;
        IsEditing = false;
        _snapshot = null;
    }

    public void CancelEdit()
    {
        if (EditingHotkey == null) return;
        if (_snapshot.HasValue)
        {
            EditingHotkey.Binding.Key = _snapshot.Value.Key;
            EditingHotkey.Binding.Modifiers = _snapshot.Value.Modifiers;
        }
        EditingHotkey = null;
        IsEditing = false;
        _snapshot = null;
    }

    [RelayCommand]
    public void ClearBinding(HotkeyConfig hotkey)
    {
        if (EditingHotkey == hotkey)
        {
            EditingHotkey = null;
            IsEditing = false;
            _snapshot = null;
        }
        hotkey.Binding.Key = string.Empty;
        hotkey.Binding.Modifiers = string.Empty;
    }

    [RelayCommand]
    public async Task ResetToDefaults()
    {
        CancelEdit();
        ConflictMessage = null;
        await _hotkeyService.ResetToDefaultsAsync();
    }

    private string BuildModifiers()
    {
        var parts = new List<string>();
        if (PendingCmd) parts.Add("Cmd");
        if (PendingShift) parts.Add("Shift");
        if (PendingCtrl) parts.Add("Ctrl");
        if (PendingAlt) parts.Add("Alt");
        return string.Join(",", parts);
    }

    private static HashSet<string> ParseModifiers(string modifiers) =>
        modifiers
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(m => m.ToLowerInvariant())
            .ToHashSet();
}
