using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Text.Json;
using EmulatorManager.Models;

namespace EmulatorManager.Services.Hotkey;

/// <summary>
/// Persists hotkey configuration to hotkeys.json in AppDataDirectory.
/// Exposes an ObservableCollection that auto-saves whenever any binding changes.
/// Falls back to built-in defaults on any read/write failure.
/// </summary>
public class HotkeyConfigurationService : IHotkeyConfigurationService
{
    private static readonly string FilePath =
        Path.Combine(FileSystem.AppDataDirectory, "hotkeys.json");

    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    // Tracks which HotkeyBinding is currently subscribed per config to handle Binding replacement.
    private readonly Dictionary<HotkeyConfig, HotkeyBinding> _bindingSubscriptions = new();
    private CancellationTokenSource? _saveCts;

    private static List<HotkeyConfig> BuildDefaults() =>
    [
        new HotkeyConfig
        {
            CommandName = "Quit",
            Binding = new HotkeyBinding { Key = "Q", Modifiers = "Cmd" }
        },
        new HotkeyConfig
        {
            CommandName = "CloseWindow",
            Binding = new HotkeyBinding { Key = "W", Modifiers = "Cmd" }
        },
        new HotkeyConfig
        {
            CommandName = "RefreshDevices",
            Binding = new HotkeyBinding { Key = "R", Modifiers = "Cmd" }
        },
        new HotkeyConfig
        {
            CommandName = "ToggleMergeMode",
            Binding = new HotkeyBinding { Key = "Space", Modifiers = "Shift" }
        },
        new HotkeyConfig
        {
            CommandName = "ToggleFavoritesFilter",
            Binding = new HotkeyBinding { Key = "F", Modifiers = "Cmd" }
        },
        new HotkeyConfig { CommandName = "NavigateToMainPage", Binding = new HotkeyBinding { Key = "1", Modifiers = "Ctrl" } },
        new HotkeyConfig { CommandName = "NavigateToAllDevices", Binding = new HotkeyBinding { Key = "2", Modifiers = "Ctrl" } },
        new HotkeyConfig { CommandName = "NavigateToDebug", Binding = new HotkeyBinding { Key = "3", Modifiers = "Ctrl" } },
        new HotkeyConfig { CommandName = "NavigateToSettings", Binding = new HotkeyBinding { Key = "4", Modifiers = "Ctrl" } },
        new HotkeyConfig { CommandName = "TestCommand_1", Binding = new HotkeyBinding { Key = "1", Modifiers = "Cmd" } },
        new HotkeyConfig { CommandName = "TestCommand_2", Binding = new HotkeyBinding { Key = "2", Modifiers = "Cmd" } },
        new HotkeyConfig { CommandName = "TestCommand_3", Binding = new HotkeyBinding { Key = "3", Modifiers = "Cmd" } },
        new HotkeyConfig { CommandName = "TestCommand_4", Binding = new HotkeyBinding { Key = "4", Modifiers = "Cmd" } },
        new HotkeyConfig { CommandName = "TestCommand_5", Binding = new HotkeyBinding { Key = "5", Modifiers = "Cmd" } },
        new HotkeyConfig { CommandName = "TestCommand_6", Binding = new HotkeyBinding { Key = "6", Modifiers = "Cmd" } },
        new HotkeyConfig { CommandName = "TestCommand_7", Binding = new HotkeyBinding { Key = "7", Modifiers = "Cmd" } },
        new HotkeyConfig { CommandName = "TestCommand_8", Binding = new HotkeyBinding { Key = "8", Modifiers = "Cmd" } },
        new HotkeyConfig { CommandName = "TestCommand_9", Binding = new HotkeyBinding { Key = "9", Modifiers = "Cmd" } },
        new HotkeyConfig { CommandName = "StopSelectedDevice", Binding = new HotkeyBinding { Key = "Escape", Modifiers = "Ctrl" } },
        new HotkeyConfig { CommandName = "RunSelectedDevice", Binding = new HotkeyBinding { Key = "Return", Modifiers = "Cmd" } },
        new HotkeyConfig { CommandName = "SelectDevice_1", Binding = new HotkeyBinding { Key = "Q", Modifiers = "" } },
        new HotkeyConfig { CommandName = "SelectDevice_2", Binding = new HotkeyBinding { Key = "W", Modifiers = "" } },
        new HotkeyConfig { CommandName = "SelectDevice_3", Binding = new HotkeyBinding { Key = "E", Modifiers = "" } },
        new HotkeyConfig { CommandName = "SelectDevice_4", Binding = new HotkeyBinding { Key = "R", Modifiers = "" } },
        new HotkeyConfig { CommandName = "SelectDevice_5", Binding = new HotkeyBinding { Key = "T", Modifiers = "" } },
        new HotkeyConfig { CommandName = "SelectDevice_6", Binding = new HotkeyBinding { Key = "Y", Modifiers = "" } },
        new HotkeyConfig { CommandName = "SelectDevice_7", Binding = new HotkeyBinding { Key = "U", Modifiers = "" } },
        new HotkeyConfig { CommandName = "SelectDevice_8", Binding = new HotkeyBinding { Key = "I", Modifiers = "" } },
        new HotkeyConfig { CommandName = "SelectDevice_9", Binding = new HotkeyBinding { Key = "O", Modifiers = "" } },
        new HotkeyConfig { CommandName = "NavigateToKeymap", Binding = new HotkeyBinding { Key = "5", Modifiers = "Ctrl" } },
        new HotkeyConfig { CommandName = "LocationPickerClose", Binding = new HotkeyBinding { Key = "Escape", Modifiers = "" } },
        new HotkeyConfig { CommandName = "LocationPickerFocusCoord", Binding = new HotkeyBinding { Key = "E", Modifiers = "Cmd" } },
        new HotkeyConfig { CommandName = "TakeScreenshot", Binding = new HotkeyBinding { Key = "T", Modifiers = "Cmd" } },
        new HotkeyConfig { CommandName = "CollectLogs", Binding = new HotkeyBinding { Key = "L", Modifiers = "Cmd" } },
    ];

    public ObservableCollection<HotkeyConfig> Hotkeys { get; } = new();

    public async Task LoadAsync()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = await File.ReadAllTextAsync(FilePath);
                var dtos = JsonSerializer.Deserialize<List<HotkeyConfigDto>>(json);
                if (dtos != null)
                {
                    foreach (var dto in dtos)
                        Hotkeys.Add(new HotkeyConfig
                        {
                            CommandName = dto.CommandName,
                            Binding = new HotkeyBinding { Key = dto.Key, Modifiers = dto.Modifiers }
                        });
                }
            }
            else
            {
                foreach (var h in BuildDefaults())
                    Hotkeys.Add(h);

                await SaveAsync();
            }
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"[Hotkeys] Failed to load '{FilePath}': {ex.Message}");
            Hotkeys.Clear();
            foreach (var h in BuildDefaults())
                Hotkeys.Add(h);
        }

        // Merge in any defaults that are missing from the loaded file (e.g. newly added hotkeys).
        var existing = Hotkeys.Select(h => h.CommandName).ToHashSet();
        var missing = BuildDefaults().Where(d => !existing.Contains(d.CommandName)).ToList();
        if (missing.Count > 0)
        {
            foreach (var h in missing)
                Hotkeys.Add(h);
            await SaveAsync();
        }

        // Subscribe after population so initial load doesn't trigger extra saves.
        Hotkeys.CollectionChanged += OnCollectionChanged;
        foreach (var h in Hotkeys)
            SubscribeToConfig(h);
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.NewItems != null)
            foreach (HotkeyConfig h in e.NewItems)
                SubscribeToConfig(h);

        if (e.OldItems != null)
            foreach (HotkeyConfig h in e.OldItems)
                UnsubscribeFromConfig(h);

        ScheduleSave();
    }

    private void SubscribeToConfig(HotkeyConfig config)
    {
        config.PropertyChanged += OnConfigPropertyChanged;
        _bindingSubscriptions[config] = config.Binding;
        config.Binding.PropertyChanged += OnBindingPropertyChanged;
    }

    private void UnsubscribeFromConfig(HotkeyConfig config)
    {
        config.PropertyChanged -= OnConfigPropertyChanged;
        if (_bindingSubscriptions.TryGetValue(config, out var binding))
        {
            binding.PropertyChanged -= OnBindingPropertyChanged;
            _bindingSubscriptions.Remove(config);
        }
    }

    private void OnConfigPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // When the Binding object itself is replaced, unsubscribe from the old one
        // and subscribe to the new one to avoid orphaned event handlers (memory leak).
        if (sender is HotkeyConfig config && e.PropertyName == nameof(HotkeyConfig.Binding))
        {
            if (_bindingSubscriptions.TryGetValue(config, out var oldBinding))
                oldBinding.PropertyChanged -= OnBindingPropertyChanged;

            _bindingSubscriptions[config] = config.Binding;
            config.Binding.PropertyChanged += OnBindingPropertyChanged;
        }
        ScheduleSave();
    }

    private void OnBindingPropertyChanged(object? sender, PropertyChangedEventArgs e) => ScheduleSave();

    // Debounce saves so a rapid batch of property changes (e.g. loading a new config)
    // only writes the file once instead of once per property.
    private void ScheduleSave()
    {
        _saveCts?.Cancel();
        _saveCts = new CancellationTokenSource();
        var token = _saveCts.Token;
        Task.Delay(200, token).ContinueWith(
            _ => SaveAsync(),
            token,
            TaskContinuationOptions.OnlyOnRanToCompletion,
            TaskScheduler.Default);
    }

    private async Task SaveAsync()
    {
        try
        {
            var dtos = Hotkeys.Select(h => new HotkeyConfigDto
            {
                CommandName = h.CommandName,
                Key = h.Binding.Key,
                Modifiers = h.Binding.Modifiers
            }).ToList();

            var json = JsonSerializer.Serialize(dtos, JsonOpts);
            await File.WriteAllTextAsync(FilePath, json);
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"[Hotkeys] Failed to save: {ex.Message}");
        }
    }

    public Task ResetToDefaultsAsync()
    {
        var defaults = BuildDefaults();
        foreach (var hotkey in Hotkeys)
        {
            var def = defaults.FirstOrDefault(d => d.CommandName == hotkey.CommandName);
            if (def != null)
            {
                hotkey.Binding.Key = def.Binding.Key;
                hotkey.Binding.Modifiers = def.Binding.Modifiers;
            }
        }
        return Task.CompletedTask;
    }

    private record HotkeyConfigDto
    {
        public string CommandName { get; init; } = string.Empty;
        public string Key { get; init; } = string.Empty;
        public string Modifiers { get; init; } = "Cmd";
    }
}
