using System.Runtime.CompilerServices;
using Foundation;
using Microsoft.Maui.Handlers;
using UIKit;
using EmulatorManager.Controls;

namespace EmulatorManager.Platforms.MacCatalyst;

/// <summary>
/// Mac Catalyst handler extension for LogTextView.
/// Applies per-line color coding via NSAttributedString and auto-scrolls to the bottom.
/// Incremental: only recolors from where the previous flush left off, unless text shrank
/// (filter change / clear), in which case it recolors from the start.
/// </summary>
public static class LogTextViewHandler
{
    private static readonly ConditionalWeakTable<UITextView, ColorState> _state = new();

    private static readonly UIColor ErrorColor   = UIColor.FromRGB(0xf8 / 255f, 0x71 / 255f, 0x71 / 255f);
    private static readonly UIColor WarningColor = UIColor.FromRGB(0xfb / 255f, 0xbf / 255f, 0x24 / 255f);
    private static readonly UIColor DefaultColor = UIColor.FromRGB(0xd1 / 255f, 0xd5 / 255f, 0xdb / 255f);

    public static void Setup()
    {
        EditorHandler.Mapper.AppendToMapping("Text", (handler, view) =>
        {
            if (view is not LogTextView) return;
            if (handler.PlatformView is not UITextView textView) return;

            // Disable distracting text-input behaviours on first contact
            textView.AutocorrectionType = UITextAutocorrectionType.No;
            textView.SpellCheckingType  = UITextSpellCheckingType.No;
            textView.DataDetectorTypes  = UIDataDetectorType.None;

            var text = textView.Text ?? string.Empty;
            var state = _state.GetOrCreateValue(textView);

            // If text shrank the content changed entirely (filter reset / clear) → full recolor
            int fromIndex = state.LastColoredLength > text.Length ? 0 : state.LastColoredLength;

            ApplyColoring(textView, text, fromIndex);
            state.LastColoredLength = text.Length;

            if (text.Length > 0)
                textView.ScrollRangeToVisible(new NSRange(text.Length - 1, 1));
        });
    }

    private static void ApplyColoring(UITextView textView, string text, int fromIndex)
    {
        if (fromIndex >= text.Length) return;

        var storage = textView.TextStorage;
        if (storage == null) return;

        // Snap back to the start of the current line so we never color a partial line
        while (fromIndex > 0 && text[fromIndex - 1] != '\n')
            fromIndex--;

        storage.BeginEditing();
        try
        {
            int pos = fromIndex;
            while (pos < text.Length)
            {
                int lineEnd = text.IndexOf('\n', pos);
                int end     = lineEnd < 0 ? text.Length : lineEnd;
                int nextPos = lineEnd < 0 ? text.Length : lineEnd + 1;

                if (end > pos)
                {
                    var color = GetLineColor(text, pos, end);
                    storage.AddAttribute(
                        UIStringAttributeKey.ForegroundColor, color,
                        new NSRange(pos, end - pos));
                }

                pos = nextPos;
            }
        }
        finally
        {
            storage.EndEditing();
        }
    }

    private static UIColor GetLineColor(string text, int start, int end)
    {
        int length = end - start;
        if (text.IndexOf("ERROR:",   start, length, StringComparison.Ordinal) >= 0) return ErrorColor;
        if (text.IndexOf("WARNING:", start, length, StringComparison.Ordinal) >= 0) return WarningColor;
        return DefaultColor;
    }

    private sealed class ColorState
    {
        public int LastColoredLength;
    }
}
