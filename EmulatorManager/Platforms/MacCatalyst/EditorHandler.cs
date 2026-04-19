using Microsoft.Maui.Handlers;
using UIKit;

namespace EmulatorManager.Platforms.MacCatalyst;

/// <summary>
/// Custom handler for Editor to disable smart quotes on macOS
/// </summary>
public static class EditorHandlerExtensions
{
    public static void DisableSmartQuotes()
    {
        EditorHandler.Mapper.AppendToMapping("DisableSmartQuotes", (handler, view) =>
        {
            if (handler.PlatformView is UITextView textView)
            {
                // Disable smart quotes
                textView.SmartQuotesType = UITextSmartQuotesType.No;
                
                // Also disable smart dashes for good measure
                textView.SmartDashesType = UITextSmartDashesType.No;
                
                // Disable smart insert/delete
                textView.SmartInsertDeleteType = UITextSmartInsertDeleteType.No;
            }
        });
    }
}
