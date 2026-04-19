using CommunityToolkit.Maui.Behaviors;
using CommunityToolkit.Maui.Markup;
using EmulatorManager.Models;
using EmulatorManager.ViewModels;
using Microsoft.Maui.Controls.Shapes;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace EmulatorManager.Views;

public class KeymapView : ContentView
{
    private KeymapViewModel? _vm;
    private readonly VerticalStackLayout _groupsLayout = new() { Spacing = 0 };

    // Edit panel controls wired up in WireEditPanelBindings
    private readonly Label _editingTitle = new() { FontSize = 14, FontAttributes = FontAttributes.Bold };
    private readonly Entry _pendingKeyEntry = new()
    {
        AutomationId = "Keymap_PendingKey",
        Placeholder = "e.g. R, F5, Space, Return, Escape",
        FontSize = 14,
        MaxLength = 20,
    };
    private readonly CheckBox _cmdCheck = new() { AutomationId = "Keymap_ModCmd" };
    private readonly CheckBox _shiftCheck = new() { AutomationId = "Keymap_ModShift" };
    private readonly CheckBox _ctrlCheck = new() { AutomationId = "Keymap_ModCtrl" };
    private readonly CheckBox _altCheck = new() { AutomationId = "Keymap_ModAlt" };
    private readonly Label _conflictLabel = new()
    {
        FontSize = 13,
        TextColor = Color.FromArgb("#FCA5A5"),
        IsVisible = false,
    };
    private readonly Border _editPanel;

    public KeymapView()
    {
        AutomationId = "Keymap_Root";
        this.DynamicResource(BackgroundColorProperty, "BackgroundDark");

        _editPanel = BuildEditPanel();

        Content = new ScrollView
        {
            Padding = 24,
            Content = new VerticalStackLayout
            {
                Spacing = 20,
                Children = { BuildHeader(), BuildSearchBar(), _editPanel, _groupsLayout }
            }
        };
    }

    protected override void OnBindingContextChanged()
    {
        base.OnBindingContextChanged();
        if (BindingContext is not KeymapViewModel vm) return;
        _vm = vm;

        WireEditPanelBindings(vm);

        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(KeymapViewModel.SearchText) or nameof(KeymapViewModel.IsEditing))
                RebuildGroups();
        };

        RebuildGroups();
    }

    // ── Header ──────────────────────────────────────────────────────────────

    private View BuildHeader()
    {
        var resetBtn = new Button
        {
            AutomationId = "Keymap_ResetDefaults",
            Text = "Reset to Defaults",
            Padding = new Thickness(16, 8),
        }.DynamicResource(StyleProperty, "SecondaryButton")
         .Bind(Button.CommandProperty, static (KeymapViewModel vm) => vm.ResetToDefaultsCommand)
         .Invoke(b => b.Behaviors.Add(MakeTouchBehavior()));

        return new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            Children =
            {
                new Label { Text = "Hotkeys" }
                    .DynamicResource(StyleProperty, "HeaderLabel")
                    .Column(0),
                resetBtn.Column(1),
            }
        };
    }

    // ── Search bar ──────────────────────────────────────────────────────────

    private View BuildSearchBar() =>
        new Entry
        {
            AutomationId = "Keymap_Search",
            Placeholder = "Search commands, keys, modifiers…",
            FontSize = 14,
        }.DynamicResource(BackgroundColorProperty, "SurfaceDark")
         .DynamicResource(Entry.TextColorProperty, "TextPrimary")
         .Bind(Entry.TextProperty,
             static (KeymapViewModel vm) => vm.SearchText,
             static (KeymapViewModel vm, string? v) => vm.SearchText = v ?? string.Empty,
             BindingMode.TwoWay);

    // ── Edit panel ──────────────────────────────────────────────────────────

    private Border BuildEditPanel()
    {
        var applyBtn = new Button
        {
            AutomationId = "Keymap_Apply",
            Text = "Apply",
            Padding = new Thickness(16, 8),
        }.DynamicResource(StyleProperty, "PrimaryButton")
         .Invoke(b =>
         {
             b.Clicked += (_, _) => _vm?.ApplyBinding();
             b.Behaviors.Add(MakeTouchBehavior());
         });

        var cancelBtn = new Button
        {
            AutomationId = "Keymap_Cancel",
            Text = "Cancel",
            Padding = new Thickness(16, 8),
        }.DynamicResource(StyleProperty, "SecondaryButton")
         .Invoke(b =>
         {
             b.Clicked += (_, _) => _vm?.CancelEdit();
             b.Behaviors.Add(MakeTouchBehavior());
         });

        return new Border
        {
            AutomationId = "Keymap_EditPanel",
            Padding = new Thickness(20),
            StrokeThickness = 1,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(10) },
            Content = new VerticalStackLayout
            {
                Spacing = 12,
                Children =
                {
                    _editingTitle,
                    new Label { Text = "Key:", FontSize = 13 }.DynamicResource(Label.TextColorProperty, "TextSecondary"),
                    _pendingKeyEntry,
                    new Label { Text = "Modifiers:", FontSize = 13 }.DynamicResource(Label.TextColorProperty, "TextSecondary"),
                    new HorizontalStackLayout
                    {
                        Spacing = 16,
                        Children =
                        {
                            ModifierToggle("⌘ Cmd", _cmdCheck),
                            ModifierToggle("⇧ Shift", _shiftCheck),
                            ModifierToggle("^ Ctrl", _ctrlCheck),
                            ModifierToggle("⌥ Alt", _altCheck),
                        }
                    },
                    _conflictLabel,
                    new HorizontalStackLayout { Spacing = 12, Children = { applyBtn, cancelBtn } },
                }
            },
        }.DynamicResource(Border.BackgroundColorProperty, "SurfaceDark")
         .DynamicResource(Border.StrokeProperty, "Border")
         .Bind(IsVisibleProperty, static (KeymapViewModel vm) => vm.IsEditing);
    }

    private static View ModifierToggle(string label, CheckBox checkBox) =>
        new HorizontalStackLayout
        {
            Spacing = 6,
            VerticalOptions = LayoutOptions.Center,
            Children =
            {
                checkBox,
                new Label
                {
                    Text = label,
                    FontSize = 14,
                    VerticalOptions = LayoutOptions.Center,
                }.DynamicResource(Label.TextColorProperty, "TextPrimary"),
            }
        };

    private void WireEditPanelBindings(KeymapViewModel vm)
    {
        _editingTitle.DynamicResource(Label.TextColorProperty, "TextPrimary");
        _pendingKeyEntry.DynamicResource(Entry.BackgroundColorProperty, "SurfaceVariant");

        // Editing title — update via PropertyChanged (convert not needed at bind site)
        void UpdateEditingTitle() =>
            _editingTitle.Text = vm.EditingHotkey == null
                ? string.Empty
                : $"Editing: {FormatCommandName(vm.EditingHotkey.CommandName)}";

        vm.PropertyChanged += (_, e) =>
        {
            switch (e.PropertyName)
            {
                case nameof(KeymapViewModel.EditingHotkey):
                    UpdateEditingTitle();
                    break;
                case nameof(KeymapViewModel.ConflictMessage):
                    _conflictLabel.IsVisible = vm.ConflictMessage != null;
                    _conflictLabel.Text = vm.ConflictMessage;
                    break;
            }
        };

        _pendingKeyEntry.Bind(Entry.TextProperty,
            static (KeymapViewModel v) => v.PendingKey,
            static (KeymapViewModel v, string? val) => v.PendingKey = val ?? string.Empty,
            BindingMode.TwoWay);

        _cmdCheck.Bind(CheckBox.IsCheckedProperty,
            static (KeymapViewModel v) => v.PendingCmd,
            static (KeymapViewModel v, bool val) => v.PendingCmd = val,
            BindingMode.TwoWay);

        _shiftCheck.Bind(CheckBox.IsCheckedProperty,
            static (KeymapViewModel v) => v.PendingShift,
            static (KeymapViewModel v, bool val) => v.PendingShift = val,
            BindingMode.TwoWay);

        _ctrlCheck.Bind(CheckBox.IsCheckedProperty,
            static (KeymapViewModel v) => v.PendingCtrl,
            static (KeymapViewModel v, bool val) => v.PendingCtrl = val,
            BindingMode.TwoWay);

        _altCheck.Bind(CheckBox.IsCheckedProperty,
            static (KeymapViewModel v) => v.PendingAlt,
            static (KeymapViewModel v, bool val) => v.PendingAlt = val,
            BindingMode.TwoWay);
    }

    // ── Groups / flat list ──────────────────────────────────────────────────

    private void RebuildGroups()
    {
        if (_vm == null) return;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            _groupsLayout.Children.Clear();

            if (!string.IsNullOrWhiteSpace(_vm.SearchText))
            {
                foreach (var h in _vm.FilteredHotkeys)
                    _groupsLayout.Children.Add(HotkeyRow(h));
            }
            else
            {
                foreach (var group in _vm.Groups)
                {
                    _groupsLayout.Children.Add(GroupHeader(group.Name));
                    foreach (var h in group)
                        _groupsLayout.Children.Add(HotkeyRow(h));
                    _groupsLayout.Children.Add(new BoxView { HeightRequest = 8 });
                }
            }
        });
    }

    private static View GroupHeader(string name) =>
        new Label
        {
            Text = name.ToUpperInvariant(),
            FontSize = 11,
            FontAttributes = FontAttributes.Bold,
            Margin = new Thickness(0, 16, 0, 4),
        }.DynamicResource(Label.TextColorProperty, "TextSecondary");

    private View HotkeyRow(HotkeyConfig hotkey)
    {
        var nameLabel = new Label
        {
            Text = FormatCommandName(hotkey.CommandName),
            FontSize = 14,
            VerticalOptions = LayoutOptions.Center,
        }.DynamicResource(Label.TextColorProperty, "TextPrimary");

        var bindingLabel = new Label
        {
            Text = FormatBinding(hotkey),
            FontSize = 13,
            VerticalOptions = LayoutOptions.Center,
            Padding = new Thickness(10, 4),
            MinimumWidthRequest = 60,
        }.DynamicResource(Label.TextColorProperty, "TextSecondary")
         .DynamicResource(Label.BackgroundColorProperty, "SurfaceVariant");

        hotkey.Binding.PropertyChanged += (_, _) =>
            MainThread.BeginInvokeOnMainThread(() => bindingLabel.Text = FormatBinding(hotkey));

        var editBtn = new Button
        {
            Text = "Edit",
            FontSize = 12,
            Padding = new Thickness(10, 6),
        }.DynamicResource(StyleProperty, "SecondaryButton")
         .Invoke(b =>
         {
             b.Clicked += (_, _) => _vm?.StartEditing(hotkey);
             b.Behaviors.Add(MakeTouchBehavior());
         });

        var clearBtn = new Button
        {
            Text = "Clear",
            FontSize = 12,
            Padding = new Thickness(10, 6),
        }.DynamicResource(StyleProperty, "SecondaryButton")
         .Invoke(b =>
         {
             b.Clicked += (_, _) => _vm?.ClearBinding(hotkey);
             b.Behaviors.Add(MakeTouchBehavior());
         });

        var row = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto, Auto, Auto),
            ColumnSpacing = 8,
            Padding = new Thickness(0, 6),
            Children =
            {
                nameLabel.Column(0),
                bindingLabel.Column(1),
                editBtn.Column(2),
                clearBtn.Column(3),
            }
        };

        return new VerticalStackLayout
        {
            Children =
            {
                row,
                new BoxView
                {
                    HeightRequest = 1,
                    Opacity = 0.3,
                }.DynamicResource(BoxView.ColorProperty, "Border"),
            }
        };
    }

    // ── Helpers ─────────────────────────────────────────────────────────────

    private static string FormatBinding(HotkeyConfig h)
    {
        if (string.IsNullOrEmpty(h.Binding.Key)) return "—";

        var mods = h.Binding.Modifiers
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(static m => m.ToLowerInvariant() switch
            {
                "cmd"   => "⌘",
                "shift" => "⇧",
                "ctrl"  => "^",
                "alt"   => "⌥",
                _       => m,
            });

        return string.Concat(mods) + h.Binding.Key;
    }

    private static string FormatCommandName(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        var sb = new System.Text.StringBuilder();
        sb.Append(name[0]);
        for (var i = 1; i < name.Length; i++)
        {
            if (char.IsUpper(name[i]) && !char.IsUpper(name[i - 1]))
                sb.Append(' ');
            sb.Append(name[i]);
        }
        return sb.ToString();
    }
}
