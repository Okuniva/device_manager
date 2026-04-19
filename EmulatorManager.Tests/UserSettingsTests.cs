using System.Text.Json;
using EmulatorManager.Models;
using FluentAssertions;

namespace EmulatorManager.Tests;

/// <summary>
/// Tests for <see cref="AppSettings"/> JSON deserialization (core model only).
/// </summary>
public class UserSettingsTests
{
    private static readonly JsonSerializerOptions DeserializeOpts = new()
    {
        PropertyNameCaseInsensitive = true
    };

    [Fact]
    public void Deserialize_MinimalJson_LoadsPackageAndScreenshot()
    {
        const string json = """
            {
              "packageName": "com.example.app",
              "screenshotPath": "/sdcard/screenshot.png",
              "defaultTimeout": 30000
            }
            """;

        var settings = JsonSerializer.Deserialize<AppSettings>(json, DeserializeOpts)!;

        settings.PackageName.Should().Be("com.example.app");
        settings.ScreenshotPath.Should().Be("/sdcard/screenshot.png");
        settings.DefaultTimeout.Should().Be(30000);
    }

    [Fact]
    public void Deserialize_IgnoresUnknownJsonProperties()
    {
        const string json = """
            {
              "packageName": "com.example.app",
              "screenshotPath": "/sdcard/screenshot.png",
              "defaultTimeout": 30000,
              "deprecatedFeature": { "nested": true },
              "unusedToken": "x"
            }
            """;

        var settings = JsonSerializer.Deserialize<AppSettings>(json, DeserializeOpts)!;

        settings.PackageName.Should().Be("com.example.app");
    }

    [Fact]
    public void Validate_MissingPackageName_ReturnsError()
    {
        var settings = new AppSettings { PackageName = "", ScreenshotPath = "/s", DefaultTimeout = 1 };
        settings.Validate().Should().Contain(e => e.Contains("packageName"));
    }
}
