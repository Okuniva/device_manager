using System.Runtime.CompilerServices;
using Foundation;
using Microsoft.Maui.Handlers;
using UIKit;
using EmulatorManager.Controls;
using EmulatorManager.Services;
using EmulatorManager.Utils;

namespace EmulatorManager.Platforms.MacCatalyst;

/// <summary>
/// Mac Catalyst setup for JsonEditor syntax coloring. Uses EditorHandler.Mapper
/// (no custom handler override needed). Applies colors to UITextView.TextStorage in-place.
/// </summary>
public static class JsonEditorHandler
{
    private static readonly ConditionalWeakTable<JsonEditor, ObserverState> _stateByView = new();

    public static void Setup()
    {
        // Tie to "Text" property so we run when text is set (initial load, binding, user typing).
        // Custom keys like "JsonEditorColoring" are never invoked by MAUI's mapper.
        EditorHandler.Mapper.AppendToMapping("Text", (handler, view) =>
        {
            if (view is not JsonEditor jsonEditor)
                return;
            if (handler.PlatformView is not UITextView textView)
                return;

            var state = _stateByView.GetOrCreateValue(jsonEditor);
            if (state.Observer == null)
            {
                state.Observer = NSNotificationCenter.DefaultCenter.AddObserver(
                    UITextView.TextDidChangeNotification,
                    _ => OnTextChanged(state, textView),
                    textView);
                jsonEditor.HandlerChanging += OnHandlerChanging;
            }

            // Re-apply colors after MAUI has updated the native text (which overwrites our attributes)
            ApplyColoring(textView);
        });
    }

    private static void OnHandlerChanging(object? sender, HandlerChangingEventArgs e)
    {
        if (sender is not JsonEditor jsonEditor || e.NewHandler != null)
            return;
        if (!_stateByView.TryGetValue(jsonEditor, out var state) || state.Observer == null)
            return;

        jsonEditor.HandlerChanging -= OnHandlerChanging;
        NSNotificationCenter.DefaultCenter.RemoveObserver(state.Observer);
        state.Observer = null;
    }

    private static void OnTextChanged(ObserverState state, UITextView textView)
    {
        if (state.IsColoring) return;
        state.IsColoring = true;
        try
        {
            ApplyColoring(textView);
        }
        finally
        {
            state.IsColoring = false;
        }
    }

    private static void ApplyColoring(UITextView textView)
    {
        var storage = textView.TextStorage;
        var text = textView.Text ?? string.Empty;
        if (string.IsNullOrEmpty(text)) return;

        var tokens = JsonTokenizer.Tokenize(text);
        storage!.BeginEditing();
        try
        {
            var fullRange = new NSRange((nint)0, (nint)text.Length);
            storage.AddAttribute(UIStringAttributeKey.ForegroundColor, Colors.Default, fullRange);
            foreach (var token in tokens)
            {
                var range = new NSRange((nint)token.Start, (nint)token.Length);
                var color = TokenColor(token.Type);
                storage.AddAttribute(UIStringAttributeKey.ForegroundColor, color, range);
            }
        }
        finally
        {
            storage.EndEditing();
        }
    }

    private static UIColor TokenColor(JsonTokenType type) => type switch
    {
        JsonTokenType.Key => Colors.Key,
        JsonTokenType.String => Colors.String,
        JsonTokenType.Number => Colors.Number,
        JsonTokenType.Boolean => Colors.Boolean,
        JsonTokenType.Null => Colors.Null,
        JsonTokenType.Bracket => Colors.Bracket,
        JsonTokenType.Punctuation => Colors.Punctuation,
        JsonTokenType.Comment => Colors.Comment,
        _ => Colors.Default
    };

    private class ObserverState
    {
        public NSObject? Observer;
        public bool IsColoring;
    }

    private static class Colors
    {
        public static readonly UIColor Key = FromHex(0x89, 0xb4, 0xfa);
        public static readonly UIColor String = FromHex(0xa6, 0xe3, 0xa1);
        public static readonly UIColor Number = FromHex(0xfa, 0xb3, 0x87);
        public static readonly UIColor Boolean = FromHex(0xcb, 0xa6, 0xf7);
        public static readonly UIColor Null = FromHex(0xcb, 0xa6, 0xf7);
        public static readonly UIColor Bracket = FromHex(0x89, 0xdc, 0xeb);
        public static readonly UIColor Punctuation = FromHex(0x6c, 0x70, 0x86);
        public static readonly UIColor Comment = FromHex(0x6c, 0x70, 0x86);
        public static readonly UIColor Default = FromHex(0xcd, 0xd6, 0xf4);

        private static UIColor FromHex(int r, int g, int b) =>
            UIColor.FromRGB(r / 255f, g / 255f, b / 255f);
    }
}
