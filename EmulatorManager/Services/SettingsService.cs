using System.Text.Json;
using EmulatorManager.Models;

namespace EmulatorManager.Services;

/// <summary>
/// Service for loading and managing application settings
/// </summary>
public class SettingsService
{
    public static SettingsService Current { get; private set; } = null!;

    private AppSettings? _settings;
    private string? _rawJson;
    private const string SettingsFileName = "appsettings.json";

    // Always read/write the file that lives inside the project — single source of truth.
    private static readonly string SettingsFilePath = Path.Combine(
        AppContext.BaseDirectory,                      // …/EmulatorManager.app/Contents/MacOS/
        "..", "Resources", SettingsFileName            // …/EmulatorManager.app/Contents/Resources/appsettings.json
    );

    /// <summary>The raw JSON string exactly as read from the file — use this as the settings editor source of truth.</summary>
    public string RawJson => _rawJson ?? "{}";

    public SettingsService()
    {
        Current = this;
    }

    /// <summary>
    /// Get application settings (loads from JSON file on first access)
    /// </summary>
    public AppSettings Settings
    {
        get
        {
            if (_settings == null)
            {
                LoadSettings();
            }
            return _settings ?? throw new InvalidOperationException("Settings could not be loaded");
        }
    }

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsFilePath))
                throw new FileNotFoundException($"Settings file not found: {SettingsFilePath}");

            var json = File.ReadAllText(SettingsFilePath);
            _rawJson = json;

            _settings = JsonSerializer.Deserialize<AppSettings>(json, JsonOpts)
                ?? throw new InvalidOperationException("Failed to deserialize appsettings.json");

            if (json.Contains("quitConfirmDontAskAgain") && !json.Contains("doNotAskConfirmQuitDialog") && !json.Contains("quitDialogAsk"))
            {
                var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("quitConfirmDontAskAgain", out var elem))
                    _settings.DoNotAskConfirmQuitDialog = elem.GetBoolean();
            }
            else if (json.Contains("quitDialogAsk") && !json.Contains("doNotAskConfirmQuitDialog"))
            {
                var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("quitDialogAsk", out var elem))
                    _settings.DoNotAskConfirmQuitDialog = !elem.GetBoolean();
            }

            LogStore.Instance.LogInfo($"Settings loaded from {SettingsFilePath}");
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Failed to load settings: {ex.Message}");
            throw new InvalidOperationException($"Failed to load settings: {ex.Message}", ex);
        }
    }

    /// <summary>
    /// Validates JSON, writes to file, and reloads the in-memory settings.
    /// Throws on invalid JSON or failed validation.
    /// </summary>
    public void SaveSettings(string json)
    {
        try
        {
            var parsed = JsonSerializer.Deserialize<AppSettings>(json, JsonOpts)
                ?? throw new InvalidOperationException("JSON does not deserialize to valid AppSettings");

            var errors = parsed.Validate();
            if (errors.Count > 0)
                throw new InvalidOperationException($"Settings validation failed: {string.Join("; ", errors)}");

            File.WriteAllText(SettingsFilePath, json);
            LogStore.Instance.LogInfo($"Settings saved to {SettingsFilePath}");

            _settings = null;
            LoadSettings();
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Failed to save settings: {ex.Message}");
            throw;
        }
    }

    /// <summary>
    /// Reload settings from file
    /// </summary>
    public void ReloadSettings()
    {
        _settings = null;
        LoadSettings();
    }

    public void SetDoNotAskConfirmQuitDialog(bool value)
    {
        var dict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(RawJson) ?? new();
        dict.Remove("quitDialogAsk");
        dict["doNotAskConfirmQuitDialog"] = JsonSerializer.SerializeToElement(value);
        SaveSettings(JsonSerializer.Serialize(dict, new JsonSerializerOptions { WriteIndented = true }));
    }
}
