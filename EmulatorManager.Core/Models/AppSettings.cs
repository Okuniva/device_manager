using System.Text.Json.Serialization;

namespace EmulatorManager.Models;

/// <summary>
/// Application settings for Android device actions.
/// JSON file is the single source of truth — use <see cref="Validate"/> to check for missing/invalid values.
/// </summary>
public class AppSettings
{
    public string PackageName { get; set; } = string.Empty;
    public string ScreenshotPath { get; set; } = "/sdcard/screenshot.png";
    public string? ApkDownloadPath { get; set; }

    [JsonIgnore]
    public bool HasApkDownloadPath => !string.IsNullOrWhiteSpace(ApkDownloadPath);

    public int DefaultTimeout { get; set; } = 30000;
    public bool DoNotAskConfirmQuitDialog { get; set; }

    /// <summary>AVD names that are marked as favorites.</summary>
    public List<string> FavoriteAvds { get; set; } = [];

    /// <summary>Favorite GPS locations for Android emulator geo fix (name + lat/lon).</summary>
    public List<FavoriteLocation> FavoriteLocations { get; set; } = [];

    /// <summary>Android activity to launch, e.g. ".ui.splash.SplashActivity". If null, monkey launcher intent is used.</summary>
    public string? AppActivity { get; set; }

    /// <summary>Full path to the adb binary. If null, standard SDK locations are searched automatically.</summary>
    public string? AdbPath { get; set; }

    /// <summary>Full path to the Android emulator binary. If null, standard SDK locations are searched automatically.</summary>
    public string? EmulatorPath { get; set; }

    /// <summary>iOS app bundle identifier.</summary>
    public string? IosBundleId { get; set; }

    /// <summary>Directory to watch for new .app bundles (e.g. from CI downloads).</summary>
    public string? IosAppDownloadPath { get; set; }

    [JsonIgnore]
    public bool HasIosAppDownloadPath => !string.IsNullOrWhiteSpace(IosAppDownloadPath);

    /// <summary>Simulator favorites grouped by iOS version number, e.g. {"18.5": ["iPhone 16 Pro"]}.</summary>
    public Dictionary<string, List<string>> FavoriteSimulators { get; set; } = new();

    /// <summary>Telemetry settings for Grafana Loki log shipping.</summary>
    public TelemetrySettings Telemetry { get; set; } = new();

    [JsonIgnore]
    public bool HasTelemetry => Telemetry.Enabled && !string.IsNullOrWhiteSpace(Telemetry.LokiUrl);

    /// <summary>
    /// Validates required fields. Returns an empty list when everything is valid.
    /// </summary>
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
