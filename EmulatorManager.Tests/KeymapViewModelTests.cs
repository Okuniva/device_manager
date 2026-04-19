using FluentAssertions;
using System.Collections.ObjectModel;
using System.ComponentModel;

namespace EmulatorManager.Tests;

/// <summary>
/// Unit tests for keymap page ViewModel logic:
/// - Filtering by command name and key
/// - Start / cancel / apply editing a binding
/// - Conflict detection: applying a duplicate binding clears the old owner
/// - Clear binding
/// - Reset to defaults
/// </summary>
public class KeymapViewModelTests
{
    // ── Helpers ───────────────────────────────────────────────────────────

    private static KmHotkeyConfig H(string command, string key, string modifiers = "Cmd") =>
        new KmHotkeyConfig { CommandName = command, Binding = new KmHotkeyBinding { Key = key, Modifiers = modifiers } };

    private static KeymapVmLogic BuildVm(
        IEnumerable<KmHotkeyConfig>? hotkeys = null,
        IEnumerable<KmHotkeyConfig>? defaults = null)
    {
        var hs = hotkeys?.ToList() ?? [H("RefreshDevices", "R"), H("ToggleMergeMode", "Space", "Shift"), H("Quit", "Q")];
        var ds = defaults?.ToList() ?? hs.Select(h => H(h.CommandName, h.Binding.Key, h.Binding.Modifiers)).ToList();
        return new KeymapVmLogic(hs, ds);
    }

    // ── FilteredHotkeys: initial state ───────────────────────────────────

    [Fact]
    public void InitialState_FilteredHotkeys_ContainsAll()
    {
        var vm = BuildVm();
        vm.FilteredHotkeys.Should().HaveCount(3);
    }

    [Fact]
    public void InitialState_IsEditing_IsFalse()
    {
        var vm = BuildVm();
        vm.IsEditing.Should().BeFalse();
    }

    [Fact]
    public void InitialState_EditingHotkey_IsNull()
    {
        var vm = BuildVm();
        vm.EditingHotkey.Should().BeNull();
    }

    [Fact]
    public void InitialState_ConflictMessage_IsNull()
    {
        var vm = BuildVm();
        vm.ConflictMessage.Should().BeNull();
    }

    // ── Search / filter ───────────────────────────────────────────────────

    [Fact]
    public void SearchText_FiltersByCommandName_CaseInsensitive()
    {
        var vm = BuildVm();
        vm.SearchText = "refresh";
        vm.FilteredHotkeys.Should().ContainSingle(h => h.CommandName == "RefreshDevices");
    }

    [Fact]
    public void SearchText_FiltersByKey_CaseInsensitive()
    {
        var vm = BuildVm();
        vm.SearchText = "space";
        vm.FilteredHotkeys.Should().ContainSingle(h => h.CommandName == "ToggleMergeMode");
    }

    [Fact]
    public void SearchText_Empty_ShowsAll()
    {
        var vm = BuildVm();
        vm.SearchText = "re";
        vm.SearchText = "";
        vm.FilteredHotkeys.Should().HaveCount(3);
    }

    [Fact]
    public void SearchText_NoMatch_ReturnsEmpty()
    {
        var vm = BuildVm();
        vm.SearchText = "zzzzz";
        vm.FilteredHotkeys.Should().BeEmpty();
    }

    [Fact]
    public void SearchText_FiltersByModifiers_CaseInsensitive()
    {
        var vm = BuildVm();
        vm.SearchText = "shift";
        vm.FilteredHotkeys.Should().ContainSingle(h => h.CommandName == "ToggleMergeMode");
    }

    // ── StartEditing ─────────────────────────────────────────────────────

    [Fact]
    public void StartEditing_SetsIsEditing_True()
    {
        var vm = BuildVm();
        vm.StartEditing(vm.FilteredHotkeys[0]);
        vm.IsEditing.Should().BeTrue();
    }

    [Fact]
    public void StartEditing_SetsEditingHotkey()
    {
        var vm = BuildVm();
        var hotkey = vm.FilteredHotkeys[0];
        vm.StartEditing(hotkey);
        vm.EditingHotkey.Should().BeSameAs(hotkey);
    }

    [Fact]
    public void StartEditing_SnapshotsOriginalBinding_SoCancel_Restores()
    {
        var vm = BuildVm();
        var hotkey = vm.FilteredHotkeys[0]; // RefreshDevices, R, Cmd

        vm.StartEditing(hotkey);
        hotkey.Binding.Key = "F5"; // mutate while editing
        vm.CancelEdit();

        hotkey.Binding.Key.Should().Be("R", "cancel should restore the original key");
        hotkey.Binding.Modifiers.Should().Be("Cmd", "cancel should restore the original modifiers");
    }

    // ── CancelEdit ────────────────────────────────────────────────────────

    [Fact]
    public void CancelEdit_ClearsIsEditing()
    {
        var vm = BuildVm();
        vm.StartEditing(vm.FilteredHotkeys[0]);
        vm.CancelEdit();
        vm.IsEditing.Should().BeFalse();
    }

    [Fact]
    public void CancelEdit_ClearsEditingHotkey()
    {
        var vm = BuildVm();
        vm.StartEditing(vm.FilteredHotkeys[0]);
        vm.CancelEdit();
        vm.EditingHotkey.Should().BeNull();
    }

    [Fact]
    public void CancelEdit_WhenNotEditing_IsNoOp()
    {
        var vm = BuildVm();
        var act = () => vm.CancelEdit();
        act.Should().NotThrow();
        vm.IsEditing.Should().BeFalse();
    }

    // ── ApplyBinding ──────────────────────────────────────────────────────

    [Fact]
    public void ApplyBinding_UpdatesKey()
    {
        var vm = BuildVm();
        var hotkey = vm.FilteredHotkeys[0];
        vm.StartEditing(hotkey);
        vm.ApplyBinding("F5", "Cmd");
        hotkey.Binding.Key.Should().Be("F5");
    }

    [Fact]
    public void ApplyBinding_UpdatesModifiers()
    {
        var vm = BuildVm();
        var hotkey = vm.FilteredHotkeys[0];
        vm.StartEditing(hotkey);
        vm.ApplyBinding("R", "Ctrl");
        hotkey.Binding.Modifiers.Should().Be("Ctrl");
    }

    [Fact]
    public void ApplyBinding_ClearsIsEditing()
    {
        var vm = BuildVm();
        vm.StartEditing(vm.FilteredHotkeys[0]);
        vm.ApplyBinding("F5", "Cmd");
        vm.IsEditing.Should().BeFalse();
    }

    [Fact]
    public void ApplyBinding_ClearsEditingHotkey()
    {
        var vm = BuildVm();
        vm.StartEditing(vm.FilteredHotkeys[0]);
        vm.ApplyBinding("F5", "Cmd");
        vm.EditingHotkey.Should().BeNull();
    }

    [Fact]
    public void ApplyBinding_WhenNotEditing_IsNoOp()
    {
        var vm = BuildVm();
        var act = () => vm.ApplyBinding("F5", "Cmd");
        act.Should().NotThrow();
    }

    // ── Conflict detection ────────────────────────────────────────────────

    [Fact]
    public void ApplyBinding_SetsConflictMessage_WhenDuplicateKeyModifiers()
    {
        var vm = BuildVm();
        var refresh = vm.FilteredHotkeys.First(h => h.CommandName == "RefreshDevices");
        var quit = vm.FilteredHotkeys.First(h => h.CommandName == "Quit");

        // Assign Quit's binding (Q, Cmd) to RefreshDevices
        vm.StartEditing(refresh);
        vm.ApplyBinding(quit.Binding.Key, quit.Binding.Modifiers);

        vm.ConflictMessage.Should().NotBeNullOrEmpty("duplicate binding should produce a conflict message");
        vm.ConflictMessage.Should().Contain("Quit");
    }

    [Fact]
    public void ApplyBinding_ClearsConflictMessage_WhenNoDuplicate()
    {
        var vm = BuildVm();
        var refresh = vm.FilteredHotkeys.First(h => h.CommandName == "RefreshDevices");

        vm.StartEditing(refresh);
        vm.ApplyBinding("F9", "Cmd");

        vm.ConflictMessage.Should().BeNull();
    }

    [Fact]
    public void ApplyBinding_DoesNotConflict_WithItself()
    {
        var vm = BuildVm();
        var refresh = vm.FilteredHotkeys.First(h => h.CommandName == "RefreshDevices");

        // Apply the same binding it already has
        vm.StartEditing(refresh);
        vm.ApplyBinding("R", "Cmd");

        vm.ConflictMessage.Should().BeNull("same hotkey re-applying its own binding is not a conflict");
    }

    [Fact]
    public void ApplyBinding_ClearsConflictingHotkey_Binding()
    {
        var vm = BuildVm();
        var refresh = vm.FilteredHotkeys.First(h => h.CommandName == "RefreshDevices");
        var quit = vm.FilteredHotkeys.First(h => h.CommandName == "Quit");

        // Steal Quit's binding for RefreshDevices
        vm.StartEditing(refresh);
        vm.ApplyBinding("Q", "Cmd");

        quit.Binding.Key.Should().BeEmpty("conflicting hotkey's key should be cleared");
        quit.Binding.Modifiers.Should().BeEmpty("conflicting hotkey's modifiers should be cleared");
    }

    // ── ClearBinding ──────────────────────────────────────────────────────

    [Fact]
    public void ClearBinding_SetsKeyToEmpty()
    {
        var vm = BuildVm();
        var hotkey = vm.FilteredHotkeys[0];
        vm.ClearBinding(hotkey);
        hotkey.Binding.Key.Should().BeEmpty();
    }

    [Fact]
    public void ClearBinding_SetsModifiersToEmpty()
    {
        var vm = BuildVm();
        var hotkey = vm.FilteredHotkeys[0];
        vm.ClearBinding(hotkey);
        hotkey.Binding.Modifiers.Should().BeEmpty();
    }

    [Fact]
    public void ClearBinding_ClearsAnyCurrentEditState()
    {
        var vm = BuildVm();
        var hotkey = vm.FilteredHotkeys[0];
        vm.StartEditing(hotkey);
        vm.ClearBinding(hotkey);
        vm.IsEditing.Should().BeFalse();
        vm.EditingHotkey.Should().BeNull();
    }

    // ── ResetToDefaults ───────────────────────────────────────────────────

    [Fact]
    public void ResetToDefaults_RestoresAllBindings()
    {
        var vm = BuildVm();
        // Mess up all bindings
        foreach (var h in vm.FilteredHotkeys)
        {
            h.Binding.Key = "X";
            h.Binding.Modifiers = "Alt";
        }

        vm.ResetToDefaults();

        var refresh = vm.FilteredHotkeys.First(h => h.CommandName == "RefreshDevices");
        refresh.Binding.Key.Should().Be("R");
        refresh.Binding.Modifiers.Should().Be("Cmd");

        var toggle = vm.FilteredHotkeys.First(h => h.CommandName == "ToggleMergeMode");
        toggle.Binding.Key.Should().Be("Space");
        toggle.Binding.Modifiers.Should().Be("Shift");
    }

    [Fact]
    public void ResetToDefaults_ClearsEditingState()
    {
        var vm = BuildVm();
        vm.StartEditing(vm.FilteredHotkeys[0]);
        vm.ResetToDefaults();
        vm.IsEditing.Should().BeFalse();
        vm.EditingHotkey.Should().BeNull();
    }

    [Fact]
    public void ResetToDefaults_ClearsConflictMessage()
    {
        var vm = BuildVm();
        // Trigger a conflict first
        var refresh = vm.FilteredHotkeys.First(h => h.CommandName == "RefreshDevices");
        vm.StartEditing(refresh);
        vm.ApplyBinding("Q", "Cmd"); // steals Quit's binding → conflict message set

        vm.ResetToDefaults();
        vm.ConflictMessage.Should().BeNull();
    }

    // ── Grouping ──────────────────────────────────────────────────────────

    [Fact]
    public void Groups_AreNonEmpty_WhenHotkeysProvided()
    {
        var hotkeys = new List<KmHotkeyConfig>
        {
            H("NavigateToMainPage", "1", "Ctrl"),
            H("RefreshDevices", "R"),
            H("TestCommand_1", "1"),
            H("SelectDevice_1", "Q", ""),
        };
        var vm = BuildVm(hotkeys, hotkeys.Select(h => H(h.CommandName, h.Binding.Key, h.Binding.Modifiers)));

        vm.Groups.Should().NotBeEmpty();
    }

    [Fact]
    public void Groups_NavigationGroup_ContainsNavigationCommands()
    {
        var hotkeys = new List<KmHotkeyConfig>
        {
            H("NavigateToMainPage", "1", "Ctrl"),
            H("NavigateToAllDevices", "2", "Ctrl"),
            H("RefreshDevices", "R"),
        };
        var vm = BuildVm(hotkeys, hotkeys.Select(h => H(h.CommandName, h.Binding.Key, h.Binding.Modifiers)));

        var navGroup = vm.Groups.FirstOrDefault(g => g.Name == "Navigation");
        navGroup.Should().NotBeNull();
        navGroup!.Hotkeys.Should().Contain(h => h.CommandName == "NavigateToMainPage");
        navGroup.Hotkeys.Should().Contain(h => h.CommandName == "NavigateToAllDevices");
    }

    [Fact]
    public void Groups_AppGroup_ContainsQuit()
    {
        var hotkeys = new List<KmHotkeyConfig> { H("Quit", "Q"), H("RefreshDevices", "R") };
        var vm = BuildVm(hotkeys, hotkeys.Select(h => H(h.CommandName, h.Binding.Key, h.Binding.Modifiers)));

        var appGroup = vm.Groups.FirstOrDefault(g => g.Name == "Application");
        appGroup.Should().NotBeNull();
        appGroup!.Hotkeys.Should().Contain(h => h.CommandName == "Quit");
    }

    [Fact]
    public void Groups_EachHotkey_AppearsInExactlyOneGroup()
    {
        var hotkeys = new List<KmHotkeyConfig>
        {
            H("Quit", "Q"),
            H("RefreshDevices", "R"),
            H("NavigateToMainPage", "1", "Ctrl"),
            H("TestCommand_1", "1"),
            H("SelectDevice_1", "Q", ""),
            H("ToggleMergeMode", "Space", "Shift"),
        };
        var vm = BuildVm(hotkeys, hotkeys.Select(h => H(h.CommandName, h.Binding.Key, h.Binding.Modifiers)));

        var allInGroups = vm.Groups.SelectMany(g => g.Hotkeys).ToList();
        allInGroups.Should().HaveSameCount(hotkeys, "every hotkey should appear in exactly one group");
    }
}

// ══════════════════════════════════════════════════════════════════════════════
// Test doubles — platform-agnostic stubs
// ══════════════════════════════════════════════════════════════════════════════

internal class KmHotkeyBinding : INotifyPropertyChanged
{
    private string _key = string.Empty;
    private string _modifiers = "Cmd";

    public string Key
    {
        get => _key;
        set { _key = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Key))); }
    }

    public string Modifiers
    {
        get => _modifiers;
        set { _modifiers = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Modifiers))); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

internal class KmHotkeyConfig
{
    public string CommandName { get; set; } = string.Empty;
    public KmHotkeyBinding Binding { get; set; } = new();
}

internal class KeymapGroup
{
    public string Name { get; set; } = string.Empty;
    public List<KmHotkeyConfig> Hotkeys { get; set; } = [];
}

/// <summary>
/// Platform-agnostic logic replica of KeymapViewModel for unit testing.
/// </summary>
internal class KeymapVmLogic
{
    private static readonly string[] NavigationCommands =
        ["NavigateToMainPage", "NavigateToAllDevices", "NavigateToDebug", "NavigateToSettings", "NavigateToKeymap"];

    private static readonly string[] ApplicationCommands =
        ["Quit", "CloseWindow", "RefreshDevices", "ToggleFavoritesFilter"];

    private static readonly string[] MergeModeCommands =
        ["ToggleMergeMode"];

    private static readonly string[] LocationCommands =
        ["LocationPickerClose", "LocationPickerFocusCoord"];

    private readonly List<KmHotkeyConfig> _all;
    private readonly List<KmHotkeyConfig> _defaults;
    private (string Key, string Modifiers)? _snapshot;
    private string _searchText = string.Empty;

    public KeymapVmLogic(IEnumerable<KmHotkeyConfig> hotkeys, IEnumerable<KmHotkeyConfig> defaults)
    {
        _all = hotkeys.ToList();
        _defaults = defaults.ToList();
    }

    public string SearchText
    {
        get => _searchText;
        set => _searchText = value;
    }

    public IReadOnlyList<KmHotkeyConfig> FilteredHotkeys
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_searchText)) return _all;
            var s = _searchText;
            return _all.Where(h =>
                h.CommandName.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                h.Binding.Key.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                h.Binding.Modifiers.Contains(s, StringComparison.OrdinalIgnoreCase)).ToList();
        }
    }

    public IReadOnlyList<KeymapGroup> Groups
    {
        get
        {
            var result = new List<KeymapGroup>();

            void AddGroup(string name, IEnumerable<KmHotkeyConfig> items)
            {
                var list = items.ToList();
                if (list.Count > 0)
                    result.Add(new KeymapGroup { Name = name, Hotkeys = list });
            }

            AddGroup("Navigation", _all.Where(h => NavigationCommands.Contains(h.CommandName)));
            AddGroup("Application", _all.Where(h => ApplicationCommands.Contains(h.CommandName)));
            AddGroup("Merge Mode", _all.Where(h => MergeModeCommands.Contains(h.CommandName)));
            AddGroup("Location Picker", _all.Where(h => LocationCommands.Contains(h.CommandName)));

            var knownNames = NavigationCommands
                .Concat(ApplicationCommands)
                .Concat(MergeModeCommands)
                .Concat(LocationCommands)
                .ToHashSet();

            AddGroup("Test Commands", _all.Where(h =>
                !knownNames.Contains(h.CommandName) && h.CommandName.StartsWith("TestCommand_")));
            AddGroup("Device Selection", _all.Where(h =>
                !knownNames.Contains(h.CommandName) && h.CommandName.StartsWith("SelectDevice_")));
            AddGroup("Devices", _all.Where(h =>
                !knownNames.Contains(h.CommandName) &&
                !h.CommandName.StartsWith("TestCommand_") &&
                !h.CommandName.StartsWith("SelectDevice_")));

            return result;
        }
    }

    public KmHotkeyConfig? EditingHotkey { get; private set; }
    public bool IsEditing { get; private set; }
    public string? ConflictMessage { get; private set; }

    public void StartEditing(KmHotkeyConfig hotkey)
    {
        EditingHotkey = hotkey;
        IsEditing = true;
        _snapshot = (hotkey.Binding.Key, hotkey.Binding.Modifiers);
    }

    public void ApplyBinding(string key, string modifiers)
    {
        if (EditingHotkey == null) return;

        // Conflict detection: find another hotkey with the same binding
        var conflict = _all.FirstOrDefault(h =>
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

    public void ClearBinding(KmHotkeyConfig hotkey)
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

    public void ResetToDefaults()
    {
        EditingHotkey = null;
        IsEditing = false;
        _snapshot = null;
        ConflictMessage = null;

        foreach (var hotkey in _all)
        {
            var def = _defaults.FirstOrDefault(d => d.CommandName == hotkey.CommandName);
            if (def != null)
            {
                hotkey.Binding.Key = def.Binding.Key;
                hotkey.Binding.Modifiers = def.Binding.Modifiers;
            }
        }
    }
}
