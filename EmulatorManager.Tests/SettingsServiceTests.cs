using FluentAssertions;
using Moq;
using System.Text.Json;

namespace EmulatorManager.Tests;

/// <summary>
/// Unit tests for JSON save functionality from text control.
/// Uses test-local AppSettings/SettingsService stubs (no MAUI dependency).
/// </summary>
public class SettingsServiceTests : IDisposable
{
    private readonly Mock<ILogStore> _mockLogStore;
    private readonly string _testDirectory;
    private readonly string _testSettingsPath;

    private const string TestJsonText = @"{
  ""packageName"": ""com.example.app"",
  ""screenshotPath"": ""/sdcard/screenshot.png"",
  ""defaultTimeout"": 30000,
  ""doNotAskConfirmQuitDialog"": false,
  ""qwe"": ""qwe""
}";

    public SettingsServiceTests()
    {
        _mockLogStore = new Mock<ILogStore>();
        _testDirectory = Path.Combine(Path.GetTempPath(), $"EmulatorManagerTests_{Guid.NewGuid()}");
        Directory.CreateDirectory(_testDirectory);
        _testSettingsPath = Path.Combine(_testDirectory, "appsettings.json");
    }

    [Fact]
    public void SaveSettings_WithValidJson_ShouldSaveToFile()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);

        service.SaveSettings(TestJsonText);

        File.Exists(_testSettingsPath).Should().BeTrue("the settings file should be created");
        var savedContent = File.ReadAllText(_testSettingsPath);
        savedContent.Should().NotBeNullOrEmpty("the file should contain content");

        var settings = JsonSerializer.Deserialize<AppSettings>(savedContent, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        settings.Should().NotBeNull("the saved JSON should be deserializable");
        settings!.PackageName.Should().Be("com.example.app");
        settings.ScreenshotPath.Should().Be("/sdcard/screenshot.png");
        settings.DefaultTimeout.Should().Be(30000);
        settings.DoNotAskConfirmQuitDialog.Should().BeFalse();
    }

    [Fact]
    public void SaveSettings_WithValidJson_ShouldLogSuccess()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);

        service.SaveSettings(TestJsonText);

        _mockLogStore.Verify(
            x => x.LogInfo(It.Is<string>(s => s.Contains("Settings saved"))),
            Times.AtLeastOnce(),
            "should log success message");
    }

    [Fact]
    public void SaveSettings_WithValidJson_ShouldReloadSettings()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);
        service.SaveSettings(TestJsonText);

        var settings = service.GetSettings();

        settings.Should().NotBeNull("settings should be reloaded after save");
        settings.PackageName.Should().Be("com.example.app");
        settings.ScreenshotPath.Should().Be("/sdcard/screenshot.png");
        settings.DefaultTimeout.Should().Be(30000);
        settings.DoNotAskConfirmQuitDialog.Should().BeFalse();
    }

    [Fact]
    public void SaveSettings_WithInvalidJson_ShouldThrowException()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);
        var invalidJson = "{ invalid json }";

        Action act = () => service.SaveSettings(invalidJson);

        act.Should().Throw<JsonException>("invalid JSON should throw an exception");
    }

    [Fact]
    public void SaveSettings_WithInvalidJson_ShouldLogError()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);
        var invalidJson = "{ invalid json }";

        try { service.SaveSettings(invalidJson); } catch { }

        _mockLogStore.Verify(
            x => x.LogError(It.Is<string>(s => s.Contains("Failed to save settings"))),
            Times.Once(),
            "should log error message");
    }

    [Fact]
    public void SaveSettings_WithMissingRequiredFields_ShouldThrowException()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);
        var incompleteJson = @"{
  ""defaultTimeout"": 30000,
  ""doNotAskConfirmQuitDialog"": false
}";

        var exception = Assert.Throws<InvalidOperationException>(() => service.SaveSettings(incompleteJson));
        exception.Message.Should().Contain("packageName is required",
            "missing required field should cause validation error");
    }

    [Fact]
    public void SaveSettings_WithExtraFields_ShouldSaveSuccessfully()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);
        var jsonWithExtra = @"{
  ""packageName"": ""com.example.app"",
  ""screenshotPath"": ""/sdcard/screenshot.png"",
  ""defaultTimeout"": 30000,
  ""doNotAskConfirmQuitDialog"": false,
  ""qwe"": ""qwe"",
  ""extraField"": ""extraValue""
}";

        service.SaveSettings(jsonWithExtra);

        File.Exists(_testSettingsPath).Should().BeTrue();
        var savedContent = File.ReadAllText(_testSettingsPath);
        savedContent.Should().Contain("extraField", "extra fields should be preserved");
    }

    [Fact]
    public void SaveSettings_WithDifferentNumberFormats_ShouldHandleCorrectly()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);
        var jsonWithNumbers = @"{
  ""packageName"": ""com.example.app"",
  ""screenshotPath"": ""/sdcard/screenshot.png"",
  ""defaultTimeout"": 45000,
  ""doNotAskConfirmQuitDialog"": true
}";

        service.SaveSettings(jsonWithNumbers);

        var settings = service.GetSettings();
        settings.DefaultTimeout.Should().Be(45000);
        settings.DoNotAskConfirmQuitDialog.Should().BeTrue();
    }

    [Fact]
    public void SaveSettings_WithBooleanValues_ShouldPreserveCase()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);
        var jsonWithBooleans = @"{
  ""packageName"": ""com.example.app"",
  ""screenshotPath"": ""/sdcard/screenshot.png"",
  ""defaultTimeout"": 30000,
  ""doNotAskConfirmQuitDialog"": false
}";

        service.SaveSettings(jsonWithBooleans);

        var savedContent = File.ReadAllText(_testSettingsPath);
        savedContent.Should().Contain("false", "boolean values should be lowercase");
    }

    [Fact]
    public void SaveSettings_WithStringValues_ShouldPreserveQuotes()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);

        service.SaveSettings(TestJsonText);

        var savedContent = File.ReadAllText(_testSettingsPath);
        savedContent.Should().Contain("\"com.example.app\"", "string values should have quotes");
    }

    [Fact]
    public void SaveSettings_MultipleTimes_ShouldOverwriteFile()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);
        service.SaveSettings(TestJsonText);

        var updatedJson = @"{
  ""packageName"": ""com.updated.app"",
  ""screenshotPath"": ""/sdcard/updated.png"",
  ""defaultTimeout"": 60000,
  ""doNotAskConfirmQuitDialog"": true
}";

        service.SaveSettings(updatedJson);

        var settings = service.GetSettings();
        settings.PackageName.Should().Be("com.updated.app", "settings should be updated");
        settings.DefaultTimeout.Should().Be(60000, "settings should be updated");
        settings.DoNotAskConfirmQuitDialog.Should().BeTrue("settings should be updated");
    }

    [Fact]
    public void SaveSettings_WithPropertyNameCasing_ShouldHandleCamelCase()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);
        var camelCaseJson = @"{
  ""packageName"": ""com.example.app"",
  ""screenshotPath"": ""/sdcard/screenshot.png"",
  ""defaultTimeout"": 30000,
  ""doNotAskConfirmQuitDialog"": false
}";

        service.SaveSettings(camelCaseJson);

        var settings = service.GetSettings();
        settings.PackageName.Should().Be("com.example.app",
            "camelCase properties should be deserialized correctly");
    }

    [Fact]
    public void SaveSettings_WithPropertyNameCasing_ShouldHandlePascalCase()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);
        var pascalCaseJson = @"{
  ""PackageName"": ""com.example.app"",
  ""ScreenshotPath"": ""/sdcard/screenshot.png"",
  ""DefaultTimeout"": 30000,
  ""DoNotAskConfirmQuitDialog"": false
}";

        service.SaveSettings(pascalCaseJson);

        var settings = service.GetSettings();
        settings.PackageName.Should().Be("com.example.app",
            "PascalCase properties should be deserialized correctly");
    }

    [Fact]
    public void SaveSettings_CreatesDirectoryIfNotExists()
    {
        var nestedDir = Path.Combine(_testDirectory, "nested", "path");
        var nestedSettingsPath = Path.Combine(nestedDir, "appsettings.json");
        var service = new SettingsService(_mockLogStore.Object, nestedSettingsPath);

        service.SaveSettings(TestJsonText);

        Directory.Exists(nestedDir).Should().BeTrue("directory should be created if it doesn't exist");
        File.Exists(nestedSettingsPath).Should().BeTrue("file should be created in the new directory");
    }

    [Fact]
    public void SaveSettings_WithEmptyString_ShouldThrowException()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);

        Action act = () => service.SaveSettings(string.Empty);

        act.Should().Throw<JsonException>("empty string is not valid JSON");
    }

    [Fact]
    public void SaveSettings_WithNull_ShouldThrowException()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);

        Action act = () => service.SaveSettings(null!);

        act.Should().Throw<ArgumentNullException>("null is not valid input");
    }

    [Fact]
    public void SaveSettings_WithCustomField_ShouldPreserveInJson()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);

        service.SaveSettings(TestJsonText);

        var savedContent = File.ReadAllText(_testSettingsPath);
        savedContent.Should().Contain("\"qwe\"", "custom field name should be preserved");
        savedContent.Should().Contain("\"qwe\": \"qwe\"", "custom field should be preserved exactly as in input");
    }

    [Fact]
    public void SaveSettings_WithSmartQuotes_ShouldThrowJsonException()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);
        var jsonWithSmartQuotes = "{\n" +
            "  \u201CpackageName\u201D: \u201Ccom.example.app\u201D,\n" +
            "  \u201CscreenshotPath\u201D: \u201D/sdcard/screenshot.png\u201D,\n" +
            "  \u201CdefaultTimeout\u201D: 30000,\n" +
            "  \u201CdoNotAskConfirmQuitDialog\u201D: false\n" +
            "}";

        Action act = () => service.SaveSettings(jsonWithSmartQuotes);

        act.Should().Throw<JsonException>("smart quotes are not valid JSON")
           .WithMessage("*invalid*", "error message should indicate invalid JSON");
    }

    [Fact]
    public void SaveSettings_WithNegativeTimeout_ShouldThrowValidationException()
    {
        var service = new SettingsService(_mockLogStore.Object, _testSettingsPath);
        var json = @"{
  ""packageName"": ""com.example.app"",
  ""screenshotPath"": ""/sdcard/screenshot.png"",
  ""defaultTimeout"": -1,
  ""doNotAskConfirmQuitDialog"": true
}";

        var exception = Assert.Throws<InvalidOperationException>(() => service.SaveSettings(json));
        exception.Message.Should().Contain("defaultTimeout");
    }

    public void Dispose()
    {
        if (Directory.Exists(_testDirectory))
        {
            try { Directory.Delete(_testDirectory, true); } catch { }
        }
    }
}

#region Test Helper Classes

public interface ILogStore
{
    void LogInfo(string message);
    void LogError(string message);
}

public class AppSettings
{
    public string PackageName { get; set; } = string.Empty;
    public string ScreenshotPath { get; set; } = "/sdcard/screenshot.png";
    public string? ApkDownloadPath { get; set; }
    public int DefaultTimeout { get; set; } = 30000;
    public bool DoNotAskConfirmQuitDialog { get; set; }

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(PackageName))
            errors.Add("packageName is required");
        if (string.IsNullOrWhiteSpace(ScreenshotPath))
            errors.Add("screenshotPath is required");
        if (DefaultTimeout <= 0)
            errors.Add("defaultTimeout must be a positive number");
        return errors;
    }
}

public class SettingsService
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    private readonly ILogStore _logStore;
    private readonly string _settingsFilePath;

    public SettingsService(ILogStore logStore, string settingsFilePath)
    {
        _logStore = logStore;
        _settingsFilePath = settingsFilePath;
    }

    public void SaveSettings(string json)
    {
        if (json == null)
            throw new ArgumentNullException(nameof(json));

        try
        {
            _logStore.LogInfo($"Saving settings to: {_settingsFilePath}");

            var parsed = JsonSerializer.Deserialize<AppSettings>(json, JsonOpts)
                ?? throw new InvalidOperationException("JSON does not deserialize to valid AppSettings");

            var errors = parsed.Validate();
            if (errors.Count > 0)
                throw new InvalidOperationException($"Settings validation failed: {string.Join("; ", errors)}");

            var directory = Path.GetDirectoryName(_settingsFilePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
                _logStore.LogInfo($"Created directory: {directory}");
            }

            File.WriteAllText(_settingsFilePath, json);
            _logStore.LogInfo("Settings saved successfully");
        }
        catch (Exception ex)
        {
            _logStore.LogError($"Failed to save settings: {ex.Message}");
            throw;
        }
    }

    public AppSettings GetSettings()
    {
        if (!File.Exists(_settingsFilePath))
            throw new InvalidOperationException("Settings file not found");

        var json = File.ReadAllText(_settingsFilePath);
        return JsonSerializer.Deserialize<AppSettings>(json, JsonOpts)
            ?? throw new InvalidOperationException("Failed to deserialize settings");
    }
}

#endregion
