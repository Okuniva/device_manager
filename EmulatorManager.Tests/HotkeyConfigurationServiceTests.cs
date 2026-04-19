using FluentAssertions;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Text.Json;

namespace EmulatorManager.Tests;

/// <summary>
/// Unit tests for hotkey configuration service:
/// - Deserializes valid JSON correctly
/// - Creates the file with defaults when missing
/// - Falls back to defaults and logs on corrupted JSON
/// - Auto-saves on property and collection changes
/// </summary>
public class HotkeyConfigurationServiceTests : IDisposable
{
    private readonly string _testDir;
    private readonly string _filePath;
    private readonly List<string> _logErrors = [];

    public HotkeyConfigurationServiceTests()
    {
        _testDir = Path.Combine(Path.GetTempPath(), $"HotkeyTests_{Guid.NewGuid()}");
        Directory.CreateDirectory(_testDir);
        _filePath = Path.Combine(_testDir, "hotkeys.json");
    }

    private HotkeyConfigService CreateService() =>
        new HotkeyConfigService(_filePath, msg => _logErrors.Add(msg));

    // ── Load: file missing ────────────────────────────────────────────

    [Fact]
    public async Task LoadAsync_FileNotExist_PopulatesDefaultHotkey()
    {
        var svc = CreateService();
        await svc.LoadAsync();

        svc.Hotkeys.Should().HaveCount(1, "one default hotkey is expected");
        svc.Hotkeys[0].CommandName.Should().Be("RefreshDevices");
        svc.Hotkeys[0].Binding.Key.Should().Be("R");
        svc.Hotkeys[0].Binding.Modifiers.Should().Be("Cmd");
    }

    [Fact]
    public async Task LoadAsync_FileNotExist_CreatesFileOnDisk()
    {
        var svc = CreateService();
        await svc.LoadAsync();
        await Task.Delay(100); // allow fire-and-forget save to complete

        File.Exists(_filePath).Should().BeTrue("service should create the file with defaults");
    }

    [Fact]
    public async Task LoadAsync_FileNotExist_SavedFileDeserializesCorrectly()
    {
        var svc = CreateService();
        await svc.LoadAsync();
        await Task.Delay(100);

        var json = await File.ReadAllTextAsync(_filePath);
        var dtos = JsonSerializer.Deserialize<List<HotkeyDto>>(json);

        dtos.Should().NotBeNull();
        dtos!.Should().ContainSingle(d =>
            d.CommandName == "RefreshDevices" && d.Key == "R" && d.Modifiers == "Cmd");
    }

    // ── Load: valid file ──────────────────────────────────────────────

    [Fact]
    public async Task LoadAsync_ValidJson_DeserializesEntries()
    {
        var json = """
            [
              { "CommandName": "RefreshDevices", "Key": "R", "Modifiers": "Cmd" },
              { "CommandName": "OpenSettings",   "Key": "S", "Modifiers": "Cmd,Shift" }
            ]
            """;
        await File.WriteAllTextAsync(_filePath, json);

        var svc = CreateService();
        await svc.LoadAsync();

        svc.Hotkeys.Should().HaveCount(2);
        svc.Hotkeys[0].CommandName.Should().Be("RefreshDevices");
        svc.Hotkeys[0].Binding.Key.Should().Be("R");
        svc.Hotkeys[1].CommandName.Should().Be("OpenSettings");
        svc.Hotkeys[1].Binding.Modifiers.Should().Be("Cmd,Shift");
    }

    [Fact]
    public async Task LoadAsync_ValidJson_DoesNotLogErrors()
    {
        await File.WriteAllTextAsync(_filePath,
            """[{ "CommandName": "RefreshDevices", "Key": "R", "Modifiers": "Cmd" }]""");

        await CreateService().LoadAsync();

        _logErrors.Should().BeEmpty("valid JSON should produce no errors");
    }

    // ── Load: corrupted JSON ──────────────────────────────────────────

    [Fact]
    public async Task LoadAsync_CorruptedJson_LogsError()
    {
        await File.WriteAllTextAsync(_filePath, "{ this is not valid json }}}");

        var svc = CreateService();
        await svc.LoadAsync();

        _logErrors.Should().ContainSingle(e => e.Contains("[Hotkeys]"),
            "corrupted JSON should be logged as an error");
    }

    [Fact]
    public async Task LoadAsync_CorruptedJson_FallsBackToDefaults()
    {
        await File.WriteAllTextAsync(_filePath, "not json at all");

        var svc = CreateService();
        await svc.LoadAsync();

        svc.Hotkeys.Should().ContainSingle(h => h.CommandName == "RefreshDevices",
            "service should load default hotkeys when JSON is corrupted");
    }

    [Fact]
    public async Task LoadAsync_EmptyJsonArray_LoadsEmptyCollection()
    {
        await File.WriteAllTextAsync(_filePath, "[]");

        var svc = CreateService();
        await svc.LoadAsync();

        // Empty array is valid JSON — no error, no defaults added
        svc.Hotkeys.Should().BeEmpty();
        _logErrors.Should().BeEmpty();
    }

    // ── Auto-save: property changes ───────────────────────────────────

    [Fact]
    public async Task BindingKeyChange_TriggersAutoSave()
    {
        var svc = CreateService();
        await svc.LoadAsync();

        svc.Hotkeys[0].Binding.Key = "F5";
        await Task.Delay(200);

        var json = await File.ReadAllTextAsync(_filePath);
        json.Should().Contain("\"F5\"", "changed key should be persisted");
    }

    [Fact]
    public async Task BindingModifiersChange_TriggersAutoSave()
    {
        var svc = CreateService();
        await svc.LoadAsync();

        svc.Hotkeys[0].Binding.Modifiers = "Ctrl";
        await Task.Delay(200);

        var json = await File.ReadAllTextAsync(_filePath);
        json.Should().Contain("\"Ctrl\"", "changed modifiers should be persisted");
    }

    [Fact]
    public async Task CommandNameChange_TriggersAutoSave()
    {
        var svc = CreateService();
        await svc.LoadAsync();

        svc.Hotkeys[0].CommandName = "OpenSettings";
        await Task.Delay(200);

        var json = await File.ReadAllTextAsync(_filePath);
        json.Should().Contain("\"OpenSettings\"", "changed command name should be persisted");
    }

    // ── Auto-save: collection changes ────────────────────────────────

    [Fact]
    public async Task AddHotkey_TriggersAutoSave()
    {
        var svc = CreateService();
        await svc.LoadAsync();
        await Task.Delay(100);

        svc.Hotkeys.Add(new HotkeyConfig
        {
            CommandName = "NewCommand",
            Binding = new HotkeyBinding { Key = "N", Modifiers = "Cmd" }
        });
        await Task.Delay(200);

        var json = await File.ReadAllTextAsync(_filePath);
        json.Should().Contain("\"NewCommand\"");
    }

    [Fact]
    public async Task RemoveHotkey_TriggersAutoSave()
    {
        await File.WriteAllTextAsync(_filePath,
            """[{ "CommandName": "RefreshDevices", "Key": "R", "Modifiers": "Cmd" },{ "CommandName": "TempCmd", "Key": "T", "Modifiers": "Cmd" }]""");

        var svc = CreateService();
        await svc.LoadAsync();
        var toRemove = svc.Hotkeys.First(h => h.CommandName == "TempCmd");
        svc.Hotkeys.Remove(toRemove);
        await Task.Delay(200);

        var json = await File.ReadAllTextAsync(_filePath);
        json.Should().NotContain("\"TempCmd\"");
    }

    [Fact]
    public async Task NewlyAddedHotkey_SubscribesToPropertyChanges()
    {
        var svc = CreateService();
        await svc.LoadAsync();
        await Task.Delay(100);

        var newHotkey = new HotkeyConfig
        {
            CommandName = "Another",
            Binding = new HotkeyBinding { Key = "A", Modifiers = "Cmd" }
        };
        svc.Hotkeys.Add(newHotkey);
        await Task.Delay(100);

        // Mutate after add — should still trigger save
        newHotkey.Binding.Key = "Z";
        await Task.Delay(200);

        var json = await File.ReadAllTextAsync(_filePath);
        json.Should().Contain("\"Z\"", "newly added hotkey's changes should trigger auto-save");
    }

    public void Dispose()
    {
        if (Directory.Exists(_testDir))
            try { Directory.Delete(_testDir, true); } catch { }
    }
}

#region Test stub — platform-agnostic HotkeyConfigurationService

/// <summary>
/// Platform-agnostic test double for the MAUI HotkeyConfigurationService.
/// Accepts an injectable file path and error-logging delegate instead of
/// using FileSystem.AppDataDirectory / LogStore.Instance.
/// </summary>
internal class HotkeyConfigService
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };

    private readonly string _filePath;
    private readonly Action<string> _logError;

    public ObservableCollection<HotkeyConfig> Hotkeys { get; } = new();

    public HotkeyConfigService(string filePath, Action<string> logError)
    {
        _filePath = filePath;
        _logError = logError;
    }

    public async Task LoadAsync()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                var json = await File.ReadAllTextAsync(_filePath);
                var dtos = JsonSerializer.Deserialize<List<HotkeyDto>>(json);
                if (dtos != null)
                    foreach (var dto in dtos)
                        Hotkeys.Add(new HotkeyConfig
                        {
                            CommandName = dto.CommandName,
                            Binding = new HotkeyBinding { Key = dto.Key, Modifiers = dto.Modifiers }
                        });
            }
            else
            {
                Hotkeys.Add(new HotkeyConfig
                {
                    CommandName = "RefreshDevices",
                    Binding = new HotkeyBinding { Key = "R", Modifiers = "Cmd" }
                });
                await SaveAsync();
            }
        }
        catch (Exception ex)
        {
            _logError($"[Hotkeys] Failed to load '{_filePath}': {ex.Message}");
            Hotkeys.Clear();
            Hotkeys.Add(new HotkeyConfig
            {
                CommandName = "RefreshDevices",
                Binding = new HotkeyBinding { Key = "R", Modifiers = "Cmd" }
            });
        }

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

        _ = SaveAsync();
    }

    private void SubscribeToConfig(HotkeyConfig config)
    {
        config.PropertyChanged += OnPropertyChanged;
        config.Binding.PropertyChanged += OnPropertyChanged;
    }

    private void UnsubscribeFromConfig(HotkeyConfig config)
    {
        config.PropertyChanged -= OnPropertyChanged;
        config.Binding.PropertyChanged -= OnPropertyChanged;
    }

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e) => _ = SaveAsync();

    private async Task SaveAsync()
    {
        try
        {
            var dtos = Hotkeys.Select(h => new HotkeyDto
            {
                CommandName = h.CommandName,
                Key = h.Binding.Key,
                Modifiers = h.Binding.Modifiers
            }).ToList();
            var json = JsonSerializer.Serialize(dtos, JsonOpts);
            await File.WriteAllTextAsync(_filePath, json);
        }
        catch (Exception ex)
        {
            _logError($"[Hotkeys] Failed to save: {ex.Message}");
        }
    }
}

internal record HotkeyDto
{
    public string CommandName { get; init; } = string.Empty;
    public string Key { get; init; } = string.Empty;
    public string Modifiers { get; init; } = "Cmd";
}

internal class HotkeyBinding : INotifyPropertyChanged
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

internal class HotkeyConfig : INotifyPropertyChanged
{
    private string _commandName = string.Empty;
    private HotkeyBinding _binding = new();

    public string CommandName
    {
        get => _commandName;
        set { _commandName = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CommandName))); }
    }

    public HotkeyBinding Binding
    {
        get => _binding;
        set { _binding = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Binding))); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

#endregion
