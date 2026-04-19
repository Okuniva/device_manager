namespace EmulatorManager.Models;

public enum PostExecuteHint { None, RefreshApkStatus, RefreshIosAppStatus }

public record DeviceCommandParameter(TestCommand Command, string DeviceId);

/// <summary>
/// Represents a test command that can be executed on devices
/// </summary>
public class TestCommand
{
    public string Name { get; set; } = string.Empty;
    public Func<string, Task>? Action { get; set; }
    public string Icon { get; set; } = "◆";
    public EmulatorPlatform Platform { get; set; } = EmulatorPlatform.Android;
    public PostExecuteHint PostExecuteHint { get; set; } = PostExecuteHint.None;

    /// <summary>
    /// When true the command is shown only in the per-device column and
    /// never appears in the shared merge-mode command list.
    /// </summary>
    public bool IgnoreMerge { get; set; }

    /// <summary>
    /// Stable ID for E2E automation (e.g. MainPage_InstallAPK).
    /// </summary>
    public string AutomationId { get; set; } = string.Empty;

    public int ShortcutIndex { get; set; }
    public string ShortcutPrefix => ShortcutIndex > 0 ? $"{ShortcutIndex} " : string.Empty;

    public string? Tooltip { get; set; }

    public event EventHandler<string?>? FlashRequested;
    public void Flash(string? deviceId = null) => FlashRequested?.Invoke(this, deviceId);
}
