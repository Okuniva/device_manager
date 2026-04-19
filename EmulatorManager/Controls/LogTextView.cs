namespace EmulatorManager.Controls;

/// <summary>
/// Read-only monospace text view for log output. On Mac Catalyst, backed by a selectable
/// UITextView so the user can select and copy arbitrary spans of text (like a terminal).
/// </summary>
public class LogTextView : Editor
{
    public LogTextView()
    {
        IsReadOnly = true;
        BackgroundColor = Colors.Transparent;
        FontFamily = "Courier New";
        FontSize = 14;
        AutoSize = EditorAutoSizeOption.Disabled;
    }
}
