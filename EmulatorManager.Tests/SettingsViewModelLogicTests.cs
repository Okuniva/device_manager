using FluentAssertions;
using System.Text.Json;

namespace EmulatorManager.Tests;

/// <summary>
/// Tests for settings VM logic without MAUI — mirrors typed fields + JSON sync.
/// </summary>
public class SettingsViewModelLogicTests
{
    private const string FullJson = """
        {
          "packageName": "com.example.app",
          "screenshotPath": "/sdcard/screenshot.png",
          "apkDownloadPath": "~/Downloads",
          "defaultTimeout": 30001
        }
        """;

    private static SettingsVmLogic Build(string rawJson = FullJson)
    {
        var vm = new SettingsVmLogic();
        vm.LoadSettings(rawJson);
        return vm;
    }

    [Fact]
    public void LoadSettings_PopulatesPackageName()
    {
        var vm = Build();
        vm.PackageName.Should().Be("com.example.app");
    }

    [Fact]
    public void FormEdit_Timeout_ReflectedInJson()
    {
        var vm = Build();
        vm.DefaultTimeout = 99999;
        vm.SyncJsonFromForm();

        var doc = JsonDocument.Parse(vm.JsonText);
        doc.RootElement.GetProperty("defaultTimeout").GetInt32().Should().Be(99999);
    }

    [Fact]
    public void FormEdit_EmptyApkDownloadPath_RemovedFromJson()
    {
        var vm = Build();
        vm.ApkDownloadPath = "";
        vm.SyncJsonFromForm();

        var doc = JsonDocument.Parse(vm.JsonText);
        doc.RootElement.TryGetProperty("apkDownloadPath", out _).Should().BeFalse();
    }

    [Fact]
    public void JsonEdit_UpdatesTimeout()
    {
        var vm = Build();
        vm.JsonText = vm.JsonText.Replace("30001", "55555");
        vm.SyncFormFromJson();

        vm.DefaultTimeout.Should().Be(55555);
    }

    [Fact]
    public void Validate_ValidSettings_NoErrors()
    {
        var vm = Build();
        vm.Validate().Should().BeEmpty();
    }
}

public class SettingsVmLogic
{
    private static readonly JsonSerializerOptions JsonOpts = new() { WriteIndented = true };
    private static readonly JsonSerializerOptions DeserializeOpts = new() { PropertyNameCaseInsensitive = true };

    public string PackageName { get; set; } = string.Empty;
    public string ScreenshotPath { get; set; } = string.Empty;
    public string ApkDownloadPath { get; set; } = string.Empty;
    public int DefaultTimeout { get; set; } = 30000;

    public string JsonText { get; set; } = string.Empty;
    public bool IsDirty { get; set; }
    public string? ValidationErrors { get; set; }

    public void LoadSettings(string rawJson)
    {
        var s = JsonSerializer.Deserialize<VmAppSettings>(rawJson, DeserializeOpts)!;

        PackageName = s.PackageName;
        ScreenshotPath = s.ScreenshotPath;
        ApkDownloadPath = s.ApkDownloadPath ?? string.Empty;
        DefaultTimeout = s.DefaultTimeout;

        var doc = JsonDocument.Parse(rawJson);
        JsonText = JsonSerializer.Serialize(doc.RootElement, JsonOpts);
        IsDirty = false;
    }

    public void SyncJsonFromForm()
    {
        var dict = !string.IsNullOrWhiteSpace(JsonText)
            ? JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonText) ?? new()
            : new Dictionary<string, JsonElement>();

        dict["packageName"] = JsonSerializer.SerializeToElement(PackageName);
        dict["screenshotPath"] = JsonSerializer.SerializeToElement(ScreenshotPath);
        if (!string.IsNullOrWhiteSpace(ApkDownloadPath))
            dict["apkDownloadPath"] = JsonSerializer.SerializeToElement(ApkDownloadPath);
        else
            dict.Remove("apkDownloadPath");
        dict["defaultTimeout"] = JsonSerializer.SerializeToElement(DefaultTimeout);

        JsonText = JsonSerializer.Serialize(dict, JsonOpts);
    }

    public void SyncFormFromJson()
    {
        if (string.IsNullOrWhiteSpace(JsonText)) return;

        try
        {
            var s = JsonSerializer.Deserialize<VmAppSettings>(JsonText, DeserializeOpts);
            if (s == null) return;

            PackageName = s.PackageName;
            ScreenshotPath = s.ScreenshotPath;
            ApkDownloadPath = s.ApkDownloadPath ?? string.Empty;
            DefaultTimeout = s.DefaultTimeout;
            ValidationErrors = null;
        }
        catch (JsonException)
        {
            ValidationErrors = "Invalid JSON format";
        }
    }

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

public class VmAppSettings
{
    public string PackageName { get; set; } = string.Empty;
    public string ScreenshotPath { get; set; } = "/sdcard/screenshot.png";
    public string? ApkDownloadPath { get; set; }
    public int DefaultTimeout { get; set; } = 30000;
}
