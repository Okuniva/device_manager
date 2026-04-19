using CommunityToolkit.Maui.Behaviors;
using CommunityToolkit.Maui.Markup;
using EmulatorManager.Controls;
using EmulatorManager.Services;
using EmulatorManager.Utils;
using EmulatorManager.ViewModels;
using Microsoft.Maui.Controls.Shapes;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace EmulatorManager.Views;

public class SettingsView : ContentView
{
    public SettingsView()
    {
        using var _ = LogStore.Instance.PushContext("[Perf] SettingsView ctor", LogSources.Global);
        AutomationId = "Settings_Root";
        this.DynamicResource(BackgroundColorProperty, "BackgroundDark");

        var reloadButton = new Button
        {
            Text = "Reload",
            AutomationId = "Settings_Reload",
            Padding = new Thickness(16, 8)
        }.DynamicResource(StyleProperty, "SecondaryButton")
         .Bind(Button.CommandProperty, static (SettingsViewModel vm) => vm.ReloadSettingsCommand)
         .Invoke(b => b.Behaviors.Add(MakeTouchBehavior()));

        var saveButton = new Button
        {
            Text = "Save",
            AutomationId = "Settings_Save",
            Padding = new Thickness(16, 8)
        }.DynamicResource(StyleProperty, "PrimaryButton")
         .Bind(Button.CommandProperty, static (SettingsViewModel vm) => vm.SaveSettingsCommand)
         .Bind(Button.IsEnabledProperty, static (SettingsViewModel vm) => vm.IsDirty)
         .Invoke(b => b.Behaviors.Add(MakeTouchBehavior()));

        var header = new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            Margin = new Thickness(0, 0, 0, 16),
            Children =
            {
                new Label { Text = "Settings" }.DynamicResource(StyleProperty, "HeaderLabel").Column(0),
                new HorizontalStackLayout { Spacing = 12, Children = { reloadButton, saveButton } }.Column(1),
            }
        };

        var leftPanel = BuildSettingsFormPanel();
        var rightPanel = BuildJsonEditorPanel();

        var mainGrid = new Grid
        {
            Padding = 24,
            ColumnDefinitions = Columns.Define(Star, Star),
            ColumnSpacing = 24,
            RowDefinitions = Rows.Define(Auto, Star),
            RowSpacing = 16,
            Children = { header, leftPanel, rightPanel }
        };
        Grid.SetRow(header, 0);
        Grid.SetColumnSpan(header, 2);
        Grid.SetRow(leftPanel, 1);
        Grid.SetColumn(leftPanel, 0);
        Grid.SetRow(rightPanel, 1);
        Grid.SetColumn(rightPanel, 1);

        Content = mainGrid;
    }

    private static Border BuildSettingsFormPanel()
    {
        var packageEntry = new Entry
        {
            Placeholder = "com.example.app",
            AutomationId = "Settings_PackageName"
        }.DynamicResource(Entry.TextColorProperty, "TextPrimary")
         .DynamicResource(Entry.BackgroundColorProperty, "SurfaceVariant")
         .DynamicResource(Entry.PlaceholderColorProperty, "TextSecondary")
         .Bind(Entry.TextProperty, static (SettingsViewModel vm) => vm.PackageName, static (SettingsViewModel vm, string? v) => vm.PackageName = v ?? string.Empty, mode: BindingMode.TwoWay);

        var screenshotEntry = new Entry
        {
            Placeholder = "/sdcard/screenshot.png"
        }.DynamicResource(Entry.TextColorProperty, "TextPrimary")
         .DynamicResource(Entry.BackgroundColorProperty, "SurfaceVariant")
         .DynamicResource(Entry.PlaceholderColorProperty, "TextSecondary")
         .Bind(Entry.TextProperty, static (SettingsViewModel vm) => vm.ScreenshotPath, static (SettingsViewModel vm, string? v) => vm.ScreenshotPath = v ?? string.Empty, mode: BindingMode.TwoWay);

        var apkEntry = new Entry
        {
            Placeholder = "~/Downloads (optional)"
        }.DynamicResource(Entry.TextColorProperty, "TextPrimary")
         .DynamicResource(Entry.BackgroundColorProperty, "SurfaceVariant")
         .DynamicResource(Entry.PlaceholderColorProperty, "TextSecondary")
         .Bind(Entry.TextProperty, static (SettingsViewModel vm) => vm.ApkDownloadPath, static (SettingsViewModel vm, string? v) => vm.ApkDownloadPath = v ?? string.Empty, mode: BindingMode.TwoWay);

        var timeoutEntry = new Entry
        {
            Placeholder = "30000",
            Keyboard = Keyboard.Numeric
        }.DynamicResource(Entry.TextColorProperty, "TextPrimary")
         .DynamicResource(Entry.BackgroundColorProperty, "SurfaceVariant")
         .DynamicResource(Entry.PlaceholderColorProperty, "TextSecondary")
         .Bind(Entry.TextProperty, static (SettingsViewModel vm) => vm.DefaultTimeout, static (SettingsViewModel vm, int v) => vm.DefaultTimeout = v, mode: BindingMode.TwoWay);

        var doNotAskConfirmQuitDialogSwitch = new Switch()
            .DynamicResource(Switch.OnColorProperty, "Primary")
            .Bind(Switch.IsToggledProperty, static (SettingsViewModel vm) => vm.DoNotAskConfirmQuitDialog, static (SettingsViewModel vm, bool v) => vm.DoNotAskConfirmQuitDialog = v, mode: BindingMode.TwoWay);

        var adbPathEntry = new Entry
        {
            Placeholder = "/Users/you/Library/Android/sdk/platform-tools/adb (optional)"
        }.DynamicResource(Entry.TextColorProperty, "TextPrimary")
         .DynamicResource(Entry.BackgroundColorProperty, "SurfaceVariant")
         .DynamicResource(Entry.PlaceholderColorProperty, "TextSecondary")
         .Bind(Entry.TextProperty, static (SettingsViewModel vm) => vm.AdbPath, static (SettingsViewModel vm, string? v) => vm.AdbPath = v ?? string.Empty, mode: BindingMode.TwoWay);

        var emulatorPathEntry = new Entry
        {
            Placeholder = "/Users/you/Library/Android/sdk/emulator/emulator (optional)"
        }.DynamicResource(Entry.TextColorProperty, "TextPrimary")
         .DynamicResource(Entry.BackgroundColorProperty, "SurfaceVariant")
         .DynamicResource(Entry.PlaceholderColorProperty, "TextSecondary")
         .Bind(Entry.TextProperty, static (SettingsViewModel vm) => vm.EmulatorPath, static (SettingsViewModel vm, string? v) => vm.EmulatorPath = v ?? string.Empty, mode: BindingMode.TwoWay);

        var appActivityEntry = new Entry
        {
            Placeholder = ".MainActivity (optional)"
        }.DynamicResource(Entry.TextColorProperty, "TextPrimary")
         .DynamicResource(Entry.BackgroundColorProperty, "SurfaceVariant")
         .DynamicResource(Entry.PlaceholderColorProperty, "TextSecondary")
         .Bind(Entry.TextProperty, static (SettingsViewModel vm) => vm.AppActivity, static (SettingsViewModel vm, string? v) => vm.AppActivity = v ?? string.Empty, mode: BindingMode.TwoWay);

        var iosBundleIdEntry = new Entry
        {
            Placeholder = "com.example.app (optional)"
        }.DynamicResource(Entry.TextColorProperty, "TextPrimary")
         .DynamicResource(Entry.BackgroundColorProperty, "SurfaceVariant")
         .DynamicResource(Entry.PlaceholderColorProperty, "TextSecondary")
         .Bind(Entry.TextProperty, static (SettingsViewModel vm) => vm.IosBundleId, static (SettingsViewModel vm, string? v) => vm.IosBundleId = v ?? string.Empty, mode: BindingMode.TwoWay);

        var iosAppDownloadPathEntry = new Entry
        {
            Placeholder = "~/Downloads/ios (optional)"
        }.DynamicResource(Entry.TextColorProperty, "TextPrimary")
         .DynamicResource(Entry.BackgroundColorProperty, "SurfaceVariant")
         .DynamicResource(Entry.PlaceholderColorProperty, "TextSecondary")
         .Bind(Entry.TextProperty, static (SettingsViewModel vm) => vm.IosAppDownloadPath, static (SettingsViewModel vm, string? v) => vm.IosAppDownloadPath = v ?? string.Empty, mode: BindingMode.TwoWay);

        var telemetryEnabledSwitch = new Switch()
            .DynamicResource(Switch.OnColorProperty, "Primary")
            .Bind(Switch.IsToggledProperty, static (SettingsViewModel vm) => vm.TelemetryEnabled, static (SettingsViewModel vm, bool v) => vm.TelemetryEnabled = v, mode: BindingMode.TwoWay);

        var telemetryLokiUrlEntry = new Entry
        {
            Placeholder = "http://localhost:3100"
        }.DynamicResource(Entry.TextColorProperty, "TextPrimary")
         .DynamicResource(Entry.BackgroundColorProperty, "SurfaceVariant")
         .DynamicResource(Entry.PlaceholderColorProperty, "TextSecondary")
         .Bind(Entry.TextProperty, static (SettingsViewModel vm) => vm.TelemetryLokiUrl, static (SettingsViewModel vm, string? v) => vm.TelemetryLokiUrl = v ?? string.Empty, mode: BindingMode.TwoWay);

        var validationLabel = new Label
        {
            TextColor = Color.FromArgb("#EF4444"),
            FontSize = 12,
            Margin = new Thickness(0, 12, 0, 0)
        }.Bind(Label.TextProperty, static (SettingsViewModel vm) => vm.ValidationErrors);
        validationLabel.Bind(
            IsVisibleProperty,
            static (SettingsViewModel vm) => vm.ValidationErrors,
            convert: static (string? v) => v is not null);

        var formScroll = new ScrollView
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Always,
            Content = new VerticalStackLayout
            {
                Spacing = 16,
                Children =
                {
                    FieldRow("packageName", packageEntry),
                    FieldRow("screenshotPath", screenshotEntry),
                    FieldRow("apkDownloadPath", apkEntry),
                    FieldRow("defaultTimeout", timeoutEntry),
                    new HorizontalStackLayout
                    {
                        Spacing = 12,
                        Children =
                        {
                            new Label { Text = "doNotAskConfirmQuitDialog", FontSize = 12, VerticalOptions = LayoutOptions.Center }.DynamicResource(StyleProperty, "CaptionLabel"),
                            doNotAskConfirmQuitDialogSwitch,
                        }
                    },
                    FieldRow("adbPath", adbPathEntry),
                    FieldRow("emulatorPath", emulatorPathEntry),
                    FieldRow("appActivity", appActivityEntry),
                    FieldRow("iosBundleId", iosBundleIdEntry),
                    FieldRow("iosAppDownloadPath", iosAppDownloadPathEntry),
                    new HorizontalStackLayout
                    {
                        Spacing = 12,
                        Children =
                        {
                            new Label { Text = "telemetry.enabled", FontSize = 12, VerticalOptions = LayoutOptions.Center }.DynamicResource(StyleProperty, "CaptionLabel"),
                            telemetryEnabledSwitch,
                        }
                    },
                    FieldRow("telemetry.lokiUrl", telemetryLokiUrlEntry),
                }
            }
        };

        var formGrid = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Star, Auto),
            Children =
            {
                new Label { Text = "Settings Fields", Margin = new Thickness(0, 0, 0, 16) }.DynamicResource(StyleProperty, "SubHeaderLabel").Row(0),
                formScroll.Row(1),
                validationLabel.Row(2),
            }
        };

        return new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            StrokeThickness = 1,
            Padding = 16,
            Content = formGrid
        }.DynamicResource(Border.BackgroundColorProperty, "SurfaceDark")
         .DynamicResource(Border.StrokeProperty, "Border");
    }

    private static VerticalStackLayout FieldRow(string label, View input)
    {
        return new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                new Label { Text = label, FontSize = 12 }.DynamicResource(StyleProperty, "CaptionLabel"),
                input,
            }
        };
    }

    private View BuildJsonEditorPanel()
    {
        var jsonEditor = new JsonEditor
        {
            FontFamily = "Courier",
            FontSize = 13,
            MinimumHeightRequest = 200,
            VerticalOptions = LayoutOptions.Start,
            AutoSize = EditorAutoSizeOption.TextChanges
        }.DynamicResource(Editor.TextColorProperty, "TextPrimary")
         .DynamicResource(Editor.BackgroundColorProperty, "Transparent");
        jsonEditor.Bind(
            Editor.TextProperty,
            static (SettingsViewModel vm) => vm.JsonText,
            static (SettingsViewModel vm, string? v) => vm.JsonText = v ?? string.Empty,
            mode: BindingMode.TwoWay);
        jsonEditor.TextChanged += OnJsonTextChanged;

        var lineNumbersLabel = new Label
        {
            FontFamily = "Courier",
            FontSize = 13,
            VerticalOptions = LayoutOptions.Start,
            Padding = new Thickness(0, 8, 12, 8)
        }.DynamicResource(Label.TextColorProperty, "TextSecondary")
         .Bind(Label.TextProperty, static (SettingsViewModel vm) => vm.LineNumbers);

        var jsonGrid = new Grid
        {
            ColumnDefinitions = Columns.Define(Auto, Star),
            ColumnSpacing = 0,
            Children = { lineNumbersLabel, jsonEditor }
        };
        Grid.SetColumn(lineNumbersLabel, 0);
        Grid.SetColumn(jsonEditor, 1);

        var jsonScroll = new ScrollView
        {
            Orientation = ScrollOrientation.Both,
            Content = jsonGrid
        };

        var panelGrid = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Star),
            Children =
            {
                new Label { Text = "JSON Editor", Margin = new Thickness(0, 0, 0, 16) }.DynamicResource(StyleProperty, "SubHeaderLabel").Row(0),
                jsonScroll.Row(1),
            }
        };

        return new Border
        {
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            StrokeThickness = 1,
            Padding = 16,
            Content = panelGrid
        }.DynamicResource(Border.BackgroundColorProperty, "SurfaceDark")
         .DynamicResource(Border.StrokeProperty, "Border");
    }

    private void OnJsonTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (BindingContext is SettingsViewModel vm)
            vm.OnJsonChanged();
    }
}
