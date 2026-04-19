using EmulatorManager.Services;
using EmulatorManager.Services.Hotkey;
using Foundation;
using ObjCRuntime;
using UIKit;

namespace EmulatorManager.Platforms.MacCatalyst;

/// <summary>
/// Registers native UIKeyCommand shortcuts via AddKeyCommand on the root VC.
/// This avoids ObjC runtime swizzling and the mono interp_mark_stack crash
/// that occurred when a swizzled keyCommands getter was called during layout passes.
/// </summary>
public static class NativeHotkeyHandler
{
    private static Action<string>? _onHotkeyTriggered;
    private static readonly Dictionary<string, (string key, UIKeyModifierFlags mods)> _commands = new();

    // Commands currently added to the root VC via AddKeyCommand
    private static readonly List<UIKeyCommand> _activeVcCommands = new();
    private static UIViewController? _registeredRootVc;

    // Separate cache for BuildMenu (menu elements can't be shared with AddKeyCommand)
    private static UIKeyCommand[] _cachedMenuCommands = [];

    public static void Initialize(
        IHotkeyConfigurationService service,
        Action<string> onHotkeyTriggered,
        UIViewController rootVc)
    {
        _onHotkeyTriggered = onHotkeyTriggered;
        _registeredRootVc = rootVc;
        RebuildCommands(service);

        service.Hotkeys.CollectionChanged += (_, _) => RebuildCommands(service);
        foreach (var h in service.Hotkeys)
        {
            h.PropertyChanged += (_, _) => RebuildCommands(service);
            h.Binding.PropertyChanged += (_, _) => RebuildCommands(service);
        }
    }

    private static void RebuildCommands(IHotkeyConfigurationService service)
    {
        _commands.Clear();
        foreach (var config in service.Hotkeys)
        {
            if (string.IsNullOrEmpty(config.Binding.Key)) continue;
            _commands[config.CommandName] = (
                MapKey(config.Binding.Key),
                ParseModifierFlags(config.Binding.Modifiers));
        }
        RebuildMenuCommands();
        ApplyKeyCommandsToRootVc();
    }

    private static void RebuildMenuCommands()
    {
        var result = new UIKeyCommand[_commands.Count];
        var i = 0;
        foreach (var kvp in _commands)
        {
            var cmd = UIKeyCommand.Create(
                (NSString)kvp.Value.key,
                kvp.Value.mods,
                new Selector("handleHotkey:"));
            cmd.DiscoverabilityTitle = (NSString)kvp.Key;
            cmd.WantsPriorityOverSystemBehavior = kvp.Value.mods != 0;
            result[i++] = cmd;
        }
        _cachedMenuCommands = result;
    }

    private static void ApplyKeyCommandsToRootVc()
    {
        if (_registeredRootVc == null) return;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            // Remove old commands
            foreach (var cmd in _activeVcCommands)
                _registeredRootVc.RemoveKeyCommand(cmd);
            _activeVcCommands.Clear();

            // Add new commands (separate instances from menu commands)
            foreach (var kvp in _commands)
            {
                var cmd = UIKeyCommand.Create(
                    (NSString)kvp.Value.key,
                    kvp.Value.mods,
                    new Selector("handleHotkey:"));
                cmd.DiscoverabilityTitle = (NSString)kvp.Key;
                cmd.WantsPriorityOverSystemBehavior = kvp.Value.mods != 0;

                _registeredRootVc.AddKeyCommand(cmd);
                _activeVcCommands.Add(cmd);
            }
        });
    }

    /// <summary>
    /// Returns UIKeyCommand instances for use in AppDelegate.BuildMenu.
    /// These are separate instances from the ones added via AddKeyCommand.
    /// </summary>
    public static UIKeyCommand[] GetKeyCommands() => _cachedMenuCommands;

    private static string MapKey(string key) => key.ToLowerInvariant() switch
    {
        "space"            => " ",
        "return" or "enter"=> "\r",
        "escape" or "esc"  => "\u001B",
        "tab"              => "\t",
        "delete" or "backspace" => "\u007F",
        "up"               => UIKeyCommand.UpArrow,
        "down"             => UIKeyCommand.DownArrow,
        "left"             => UIKeyCommand.LeftArrow,
        "right"            => UIKeyCommand.RightArrow,
        _                  => key.ToLowerInvariant()
    };

    private static bool _handling;

    public static void HandleCommand(UIKeyCommand command)
    {
        var name = command.DiscoverabilityTitle;
        if (string.IsNullOrEmpty(name)) return;
        if (_handling) return;
        _handling = true;
        MainThread.BeginInvokeOnMainThread(() =>
        {
            try { _onHotkeyTriggered?.Invoke(name); }
            finally { _handling = false; }
        });
    }

    private static UIKeyModifierFlags ParseModifierFlags(string modifiers)
    {
        var result = (UIKeyModifierFlags)0;
        foreach (var part in modifiers.Split(',',
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            result |= part.ToLowerInvariant() switch
            {
                "cmd" or "command" or "meta" => UIKeyModifierFlags.Command,
                "shift"                      => UIKeyModifierFlags.Shift,
                "alt" or "option"            => UIKeyModifierFlags.Alternate,
                "ctrl" or "control"          => UIKeyModifierFlags.Control,
                _                            => 0
            };
        }
        return result;
    }
}
