using CommunityToolkit.Mvvm.ComponentModel;

namespace EmulatorManager.Models;

/// <summary>
/// A key + modifier combination (e.g. Cmd+R).
/// Modifiers is a comma-separated list of KeyboardAcceleratorModifiers names: Cmd, Shift, Ctrl, Alt.
/// </summary>
public partial class HotkeyBinding : ObservableObject
{
    [ObservableProperty] private string _key = string.Empty;
    [ObservableProperty] private string _modifiers = "Cmd";
}

/// <summary>
/// Maps a named command to a keyboard shortcut.
/// </summary>
public partial class HotkeyConfig : ObservableObject
{
    [ObservableProperty] private string _commandName = string.Empty;
    [ObservableProperty] private HotkeyBinding _binding = new();
}
