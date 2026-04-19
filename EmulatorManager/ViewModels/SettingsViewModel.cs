using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EmulatorManager.Models;
using EmulatorManager.Services;
using System.Linq;
using System.Text.Json;
using CommunityToolkit.Maui.Alerts;

namespace EmulatorManager.ViewModels;

/// <summary>
/// ViewModel for SettingsView.
/// JSON file is the single source of truth. Typed form fields and JSON editor
/// are two views of the same data, kept in sync via serialize/deserialize.
/// </summary>
public partial class SettingsViewModel : ViewModelBase
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly JsonSerializerOptions DeserializeOptions = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Historical JSON keys dropped on load/save so old files shrink to the current schema.</summary>
    private static readonly string[] ObsoleteTopLevelJsonKeys =
    [
        "users", "nsName", "baseDomain", "devPlatformAuthToken"
    ];

    private bool _suppressSync;

    // ── Typed form fields ────────────────────────────────────────────────

    [ObservableProperty] private string _packageName = string.Empty;
    [ObservableProperty] private string _screenshotPath = string.Empty;
    [ObservableProperty] private string _apkDownloadPath = string.Empty;
    [ObservableProperty] private int _defaultTimeout = 30000;
    [ObservableProperty] private bool _doNotAskConfirmQuitDialog;
    [ObservableProperty] private string _adbPath = string.Empty;
    [ObservableProperty] private string _emulatorPath = string.Empty;
    [ObservableProperty] private string _appActivity = string.Empty;
    [ObservableProperty] private string _iosBundleId = string.Empty;
    [ObservableProperty] private string _iosAppDownloadPath = string.Empty;
    [ObservableProperty] private bool _telemetryEnabled;
    [ObservableProperty] private string _telemetryLokiUrl = string.Empty;

    // ── JSON editor + state ──────────────────────────────────────────────

    [ObservableProperty] private string _jsonText = string.Empty;
    [ObservableProperty] private string _lineNumbers = "1";
    [ObservableProperty] private bool _isDirty;
    [ObservableProperty] private string? _validationErrors;

    partial void OnJsonTextChanged(string value)
    {
        var count = 1 + value.Count(c => c == '\n');
        LineNumbers = string.Join('\n', Enumerable.Range(1, count));
    }

    public SettingsViewModel(INavigationService navigationService)
        : base(navigationService)
    {
        using var _ = LogStore.Instance.PushContext("[Perf] SettingsViewModel ctor", LogSources.Global);
    }

    protected override Task OnInitializeAsync()
    {
        LoadSettings();
        return Task.CompletedTask;
    }

    // ── Load from file ───────────────────────────────────────────────────

    private void LoadSettings()
    {
        try
        {
            var appSettings = SettingsService.Current.Settings;

            _suppressSync = true;
            PackageName = appSettings.PackageName;
            ScreenshotPath = appSettings.ScreenshotPath;
            ApkDownloadPath = appSettings.ApkDownloadPath ?? string.Empty;
            DefaultTimeout = appSettings.DefaultTimeout;
            DoNotAskConfirmQuitDialog = appSettings.DoNotAskConfirmQuitDialog;
            AdbPath = appSettings.AdbPath ?? string.Empty;
            EmulatorPath = appSettings.EmulatorPath ?? string.Empty;
            AppActivity = appSettings.AppActivity ?? string.Empty;
            IosBundleId = appSettings.IosBundleId ?? string.Empty;
            IosAppDownloadPath = appSettings.IosAppDownloadPath ?? string.Empty;
            TelemetryEnabled = appSettings.Telemetry.Enabled;
            TelemetryLokiUrl = appSettings.Telemetry.LokiUrl;

            JsonText = FormatJson(StripObsoleteKeysFromJson(SettingsService.Current.RawJson));
            _suppressSync = false;

            ValidationErrors = null;
            IsDirty = false;
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Failed to load settings: {ex.Message}");
        }
    }

    private static string StripObsoleteKeysFromJson(string raw)
    {
        try
        {
            var dict = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(raw) ?? new();
            foreach (var key in ObsoleteTopLevelJsonKeys)
                dict.Remove(key);
            return JsonSerializer.Serialize(dict, JsonOptions);
        }
        catch
        {
            return raw;
        }
    }

    // ── Form field → JSON sync ───────────────────────────────────────────

    partial void OnPackageNameChanged(string value) => OnFormFieldChanged();
    partial void OnScreenshotPathChanged(string value) => OnFormFieldChanged();
    partial void OnApkDownloadPathChanged(string value) => OnFormFieldChanged();
    partial void OnDefaultTimeoutChanged(int value) => OnFormFieldChanged();
    partial void OnDoNotAskConfirmQuitDialogChanged(bool value) => OnFormFieldChanged();
    partial void OnAdbPathChanged(string value) => OnFormFieldChanged();
    partial void OnEmulatorPathChanged(string value) => OnFormFieldChanged();
    partial void OnAppActivityChanged(string value) => OnFormFieldChanged();
    partial void OnIosBundleIdChanged(string value) => OnFormFieldChanged();
    partial void OnIosAppDownloadPathChanged(string value) => OnFormFieldChanged();
    partial void OnTelemetryEnabledChanged(bool value) => OnFormFieldChanged();
    partial void OnTelemetryLokiUrlChanged(string value) => OnFormFieldChanged();

    private void OnFormFieldChanged()
    {
        if (_suppressSync) return;
        IsDirty = true;
        SyncJsonFromForm();
    }

    private void SyncJsonFromForm()
    {
        _suppressSync = true;
        try
        {
            var dict = ParseCurrentJson();

            foreach (var key in ObsoleteTopLevelJsonKeys)
                dict.Remove(key);

            dict["packageName"] = JsonSerializer.SerializeToElement(PackageName);
            dict["screenshotPath"] = JsonSerializer.SerializeToElement(ScreenshotPath);
            if (!string.IsNullOrWhiteSpace(ApkDownloadPath))
                dict["apkDownloadPath"] = JsonSerializer.SerializeToElement(ApkDownloadPath);
            else
                dict.Remove("apkDownloadPath");
            dict["defaultTimeout"] = JsonSerializer.SerializeToElement(DefaultTimeout);
            dict["doNotAskConfirmQuitDialog"] = JsonSerializer.SerializeToElement(DoNotAskConfirmQuitDialog);
            if (!string.IsNullOrWhiteSpace(AdbPath))
                dict["adbPath"] = JsonSerializer.SerializeToElement(AdbPath);
            else
                dict.Remove("adbPath");
            if (!string.IsNullOrWhiteSpace(EmulatorPath))
                dict["emulatorPath"] = JsonSerializer.SerializeToElement(EmulatorPath);
            else
                dict.Remove("emulatorPath");
            if (!string.IsNullOrWhiteSpace(AppActivity))
                dict["appActivity"] = JsonSerializer.SerializeToElement(AppActivity);
            else
                dict.Remove("appActivity");
            if (!string.IsNullOrWhiteSpace(IosBundleId))
                dict["iosBundleId"] = JsonSerializer.SerializeToElement(IosBundleId);
            else
                dict.Remove("iosBundleId");
            if (!string.IsNullOrWhiteSpace(IosAppDownloadPath))
                dict["iosAppDownloadPath"] = JsonSerializer.SerializeToElement(IosAppDownloadPath);
            else
                dict.Remove("iosAppDownloadPath");

            // nested telemetry object — preserve existing keys (e.g. labels)
            var telDict = dict.TryGetValue("telemetry", out var telElem)
                ? JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(telElem.GetRawText()) ?? new()
                : new Dictionary<string, JsonElement>();
            telDict["enabled"] = JsonSerializer.SerializeToElement(TelemetryEnabled);
            telDict["lokiUrl"] = JsonSerializer.SerializeToElement(TelemetryLokiUrl);
            dict["telemetry"] = JsonSerializer.SerializeToElement(telDict);

            JsonText = JsonSerializer.Serialize(dict, JsonOptions);
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"[Settings] SyncJsonFromForm: {ex.Message}");
        }
        finally { _suppressSync = false; }
    }

    // ── JSON editor → form sync ──────────────────────────────────────────

    public void OnJsonChanged()
    {
        if (_suppressSync) return;
        IsDirty = true;
        SyncFormFromJson();
    }

    private void SyncFormFromJson()
    {
        if (string.IsNullOrWhiteSpace(JsonText)) return;

        _suppressSync = true;
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(JsonText, DeserializeOptions);
            if (settings == null) return;

            PackageName = settings.PackageName;
            ScreenshotPath = settings.ScreenshotPath;
            ApkDownloadPath = settings.ApkDownloadPath ?? string.Empty;
            DefaultTimeout = settings.DefaultTimeout;
            DoNotAskConfirmQuitDialog = settings.DoNotAskConfirmQuitDialog;
            AdbPath = settings.AdbPath ?? string.Empty;
            EmulatorPath = settings.EmulatorPath ?? string.Empty;
            AppActivity = settings.AppActivity ?? string.Empty;
            IosBundleId = settings.IosBundleId ?? string.Empty;
            IosAppDownloadPath = settings.IosAppDownloadPath ?? string.Empty;
            TelemetryEnabled = settings.Telemetry.Enabled;
            TelemetryLokiUrl = settings.Telemetry.LokiUrl;

            ValidationErrors = null;
        }
        catch (JsonException)
        {
            ValidationErrors = "Invalid JSON format";
        }
        finally { _suppressSync = false; }
    }

    // ── Save ─────────────────────────────────────────────────────────────

    [RelayCommand]
    private void SaveSettings()
    {
        try
        {
            var normalized = StripObsoleteKeysFromJson(JsonText);
            var settings = JsonSerializer.Deserialize<AppSettings>(normalized, DeserializeOptions);
            if (settings == null)
            {
                ValidationErrors = "Cannot parse JSON";
                return;
            }

            var errors = settings.Validate();
            if (errors.Count > 0)
            {
                ValidationErrors = string.Join("\n", errors);
                ShowToast($"✗ Validation failed: {errors[0]}");
                return;
            }

            SettingsService.Current.SaveSettings(normalized);
            JsonText = FormatJson(normalized);
            ValidationErrors = null;
            IsDirty = false;
            ShowToast("✓ Settings saved");
        }
        catch (JsonException jsonEx)
        {
            ValidationErrors = $"Invalid JSON: {jsonEx.Message}";
            ShowToast($"✗ {ValidationErrors}");
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Failed to save settings: {ex.Message}");
            ShowToast($"✗ Failed to save: {ex.Message}");
        }
    }

    [RelayCommand]
    private void ReloadSettings() => LoadSettings();

    // ── Helpers ──────────────────────────────────────────────────────────

    private Dictionary<string, JsonElement> ParseCurrentJson()
    {
        if (!string.IsNullOrWhiteSpace(JsonText))
        {
            try { return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(JsonText) ?? new(); }
            catch { /* fall through */ }
        }
        return new();
    }

    private static string FormatJson(string raw)
    {
        try
        {
            var doc = JsonDocument.Parse(raw);
            return JsonSerializer.Serialize(doc.RootElement, JsonOptions);
        }
        catch { return raw; }
    }

    private static void ShowToast(string message)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            try
            {
                var toast = Toast.Make(message, CommunityToolkit.Maui.Core.ToastDuration.Short, 14);
                await toast.Show();
            }
            catch (Exception ex)
            {
                LogStore.Instance.LogError($"Failed to show toast: {ex.Message}");
            }
        });
    }
}
