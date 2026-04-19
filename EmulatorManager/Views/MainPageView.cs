using CommunityToolkit.Maui.Behaviors;
using CommunityToolkit.Maui.Markup;
using EmulatorManager.Models;
using EmulatorManager.Services;
using EmulatorManager.Services.Android;
using EmulatorManager.Services.iOS;
using EmulatorManager.ViewModels;
using EmulatorManager.Utils;
using EmulatorManager.Views.Android;
using Microsoft.Maui.Controls.Shapes;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace EmulatorManager.Views;

public class MainPageView : ContentView
{
    private static readonly double DeviceColumnWidth = 220;
    private static readonly IsNotNullConverter IsNotNullConverter = new();
    private static readonly InvertedBoolConverter InvertedBoolConverter = new();
    private static readonly ApkStatusToColorConverter ApkStatusToColorConverter = new();
    private static readonly SelectionKeyToStrokeConverter SelectionKeyToStrokeConverter = new();

    private readonly LocationService _locationService;
    private readonly IosLocationService _iosLocationService;
    private ScrollView _mainScroll = null!;

    public MainPageView(LocationService locationService, IosLocationService iosLocationService)
    {
        using var _ = LogStore.Instance.PushContext("[Perf] MainPageView ctor", LogSources.Global);
        _locationService = locationService;
        _iosLocationService = iosLocationService;
        AutomationId = "MainPage_Root";
        this.DynamicResource(BackgroundColorProperty, "BackgroundDark");

        var mainScroll = new ScrollView
        {
            Orientation = ScrollOrientation.Vertical,
            VerticalScrollBarVisibility = ScrollBarVisibility.Default,
            Content = new Grid
            {
                Padding = 24,
                RowDefinitions = Rows.Define(Auto, Auto, Auto),
                ColumnDefinitions = Columns.Define(Star),
                Children =
                {
                    BuildHeader().Row(0),
                    BuildErrorBorder().Row(1),
                    BuildDevicesSection().Row(2),
                }
            }
        };

        _mainScroll = mainScroll;
        Content = new Grid
        {
            Children = { mainScroll, BuildLocationPickerOverlay(_locationService), BuildLocationPickerOverlay(_iosLocationService) }
        };

        void UpdateScrollEnabled() => _mainScroll.IsEnabled = !_locationService.IsPickerVisible && !_iosLocationService.IsPickerVisible;

        _locationService.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LocationPickerBase.IsPickerVisible))
                UpdateScrollEnabled();
        };
        _iosLocationService.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(LocationPickerBase.IsPickerVisible))
                UpdateScrollEnabled();
        };
    }

    private View BuildLocationPickerOverlay(LocationPickerBase service)
    {
        var picker = new LocationPicker(service);

        var panel = new Border
        {
            WidthRequest = 1080,
            MaximumHeightRequest = 1200,
            Padding = new Thickness(20),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            StrokeThickness = 1,
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Center,
            Content = picker,
        }
        .DynamicResource(Border.BackgroundColorProperty, "SurfaceDark")
        .DynamicResource(Border.StrokeProperty, "Border");

        var backdrop = new BoxView
        {
            Color = Color.FromArgb("#99000000"),
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Fill,
        };

        var overlay = new Grid { Children = { backdrop, panel } };
        overlay.BindingContext = service;
        overlay.Bind(IsVisibleProperty, static (LocationPickerBase s) => s.IsPickerVisible);
        return overlay;
    }

    private Grid BuildHeader()
    {
        var activityIndicator = new ActivityIndicator
        {
            WidthRequest = 24,
            HeightRequest = 24,
            VerticalOptions = LayoutOptions.Center,
        }
        .DynamicResource(ActivityIndicator.ColorProperty, "Primary")
        .Bind(ActivityIndicator.IsRunningProperty, static (MainPageViewModel vm) => vm.IsGlobalLoading)
        .Bind(ActivityIndicator.IsVisibleProperty, static (MainPageViewModel vm) => vm.IsGlobalLoading);

        var headerLabel = new Label()
            .DynamicResource(StyleProperty, "HeaderLabel")
            .Bind(Label.TextProperty, static (MainPageViewModel vm) => vm.ShowOnlinePlusFavorites,
                convert: v => v ? "Running & Favorite Devices" : "Running Devices");

        var filterToggleBorder = BuildToggleBorder("MainPage_FavoritesToggle", "★", "☆", 16,
            nameof(MainPageViewModel.ShowOnlinePlusFavorites), vm => vm.ShowOnlinePlusFavorites = !vm.ShowOnlinePlusFavorites);
        ToolTipProperties.SetText(filterToggleBorder, "Show favorite devices from all devices page");

        var autoRefreshToggleBorder = BuildToggleBorder("MainPage_AutoRefresh", "⟳", "○", 14,
            nameof(MainPageViewModel.IsAutoRefreshEnabled), vm => vm.ToggleAutoRefreshCommand.Execute(null));
        ToolTipProperties.SetText(autoRefreshToggleBorder, "Auto-refresh devices on load and resume");

        var refreshBorder = new Border
        {
            AutomationId = "MainPage_Refresh",
            Padding = new Thickness(10),
            Content = new Label { Text = "↻", FontSize = 14, VerticalOptions = LayoutOptions.Center },
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(8) },
        }
        .DynamicResource(Border.BackgroundColorProperty, "SurfaceVariant")
        .DynamicResource(Border.StrokeProperty, "Border");
        refreshBorder.StrokeThickness = 1;
        refreshBorder.Behaviors.Add(MakeTouchBehavior());
        var refreshTap = new TapGestureRecognizer();
        refreshTap.SetBinding(TapGestureRecognizer.CommandProperty, nameof(MainPageViewModel.RefreshDevicesCommand));
        refreshBorder.GestureRecognizers.Add(refreshTap);
        ToolTipProperties.SetText(refreshBorder, "Refresh devices");

        var mergeToggleBorder = BuildToggleBorder("MainPage_MergeToggle", "[ ] [ ]", "[     ]", 14,
            nameof(MainPageViewModel.IsMergeMode), vm => vm.SetMergeMode(!vm.IsMergeMode), useMonospace: true);
        ToolTipProperties.SetText(mergeToggleBorder, "Merge mode: run commands on all devices");

        return new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Auto),
            Margin = new Thickness(0, 0, 0, 16),
            Children =
            {
                new HorizontalStackLayout
                {
                    Spacing = 12,
                    VerticalOptions = LayoutOptions.Center,
                    Children = { headerLabel, activityIndicator },
                }.Column(0),
                new HorizontalStackLayout
                {
                    Spacing = 8,
                    Children = { filterToggleBorder, autoRefreshToggleBorder, refreshBorder, mergeToggleBorder },
                }.Column(1),
            }
        };
    }

    private static Border BuildToggleBorder(string automationId, string labelWhenTrue, string labelWhenFalse,
        int fontSize, string bindingPath, Action<MainPageViewModel> onTapped, bool useMonospace = false)
    {
        var labelTrue = new Label { Text = labelWhenTrue, FontSize = fontSize, VerticalOptions = LayoutOptions.Center };
        if (useMonospace) labelTrue.FontFamily = "Menlo";
        labelTrue.SetBinding(IsVisibleProperty, new Binding(bindingPath));

        var labelFalse = new Label { Text = labelWhenFalse, FontSize = fontSize, VerticalOptions = LayoutOptions.Center };
        if (useMonospace) labelFalse.FontFamily = "Menlo";
        labelFalse.SetBinding(IsVisibleProperty, new Binding(bindingPath) { Converter = InvertedBoolConverter });

        var content = new HorizontalStackLayout { Spacing = 8, Children = { labelFalse, labelTrue } };

        var border = new Border
        {
            AutomationId = automationId,
            Padding = new Thickness(12, 8),
            Content = content,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(8) },
        }
        .DynamicResource(Border.BackgroundColorProperty, "SurfaceVariant")
        .DynamicResource(Border.StrokeProperty, "Border");
        border.StrokeThickness = 1;
        border.Behaviors.Add(MakeTouchBehavior());

        var tap = new TapGestureRecognizer();
        tap.Tapped += (s, _) =>
        {
            if (s is not BindableObject bo) return;
            var vm = GetRootViewModel(bo);
            if (vm != null) onTapped(vm);
        };
        border.GestureRecognizers.Add(tap);
        return border;
    }

    private static MainPageViewModel? GetRootViewModel(BindableObject element)
    {
        var current = element as Element;
        while (current != null)
        {
            if (current.BindingContext is MainPageViewModel vm)
                return vm;
            current = current.Parent;
        }
        return null;
    }

    private static MainPageDeviceItem? GetDeviceItemFromAncestor(Element element)
    {
        var current = element;
        while (current != null)
        {
            if (current.BindingContext is MainPageDeviceItem item)
                return item;
            current = current.Parent;
        }
        return null;
    }

    private static TapGestureRecognizer CreateSelectDeviceTap()
    {
        var tap = new TapGestureRecognizer();
        tap.Tapped += (s, _) =>
        {
            if (s is not Element element) return;
            var item = GetDeviceItemFromAncestor(element);
            if (item == null) return;
            var vm = GetRootViewModel(element);
            vm?.SelectDeviceCommand.Execute(item.SelectionKey);
        };
        return tap;
    }

    private static Border BuildErrorBorder()
    {
        var errorText = new Label
        {
            TextColor = Color.FromArgb("#FCA5A5"),
            FontSize = 14,
            VerticalOptions = LayoutOptions.Center,
            LineBreakMode = LineBreakMode.WordWrap,
        }.Bind(Label.TextProperty, static (MainPageViewModel vm) => vm.ErrorMessage);

        return new Border
        {
            BackgroundColor = Color.FromArgb("#3D1515"),
            Stroke = new SolidColorBrush(Color.FromArgb("#7F1D1D")),
            StrokeThickness = 1,
            Padding = new Thickness(20),
            Margin = new Thickness(0, 0, 0, 16),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            Content = new HorizontalStackLayout
            {
                Spacing = 12,
                Children =
                {
                    new Label { Text = "⚠️", FontSize = 24, VerticalOptions = LayoutOptions.Center },
                    errorText,
                }
            }
        }.Bind(IsVisibleProperty, nameof(MainPageViewModel.ErrorMessage), converter: IsNotNullConverter);
    }

    // ── Devices section ──────────────────────────────────────────────
    // Layout (2 BindableLayout iterations on DisplayDevices, down from 4):
    //
    //   ScrollView (horizontal)
    //     VerticalStackLayout
    //       Row 1: device columns  (card + normal-mode all commands)
    //       Row 2: [merge] one mergeable-command stack per platform
    //       Row 3: [merge] per-device separated commands + offline placeholders

    private View BuildDevicesSection()
    {
        // Row 1: device columns — single BindableLayout iteration
        var deviceColumns = new HorizontalStackLayout { Spacing = 16 };
        deviceColumns.SetBinding(BindableLayout.ItemsSourceProperty,
            new Binding(nameof(MainPageViewModel.DisplayDevices)));
        BindableLayout.SetItemTemplate(deviceColumns, DeviceColumnTemplate());

        // Row 2 (merge mode): one mergeable-command stack per platform
        var androidMergeStack = new VerticalStackLayout { Spacing = 12, VerticalOptions = LayoutOptions.Start };
        androidMergeStack.SetBinding(BindableLayout.ItemsSourceProperty,
            new Binding(nameof(MainPageViewModel.AndroidMergeableCommands)));
        BindableLayout.SetItemTemplate(androidMergeStack, MergeModeCommandTemplate());
        androidMergeStack.SetBinding(WidthRequestProperty,
            new Binding(nameof(MainPageViewModel.OnlineAndroidDevicesMergeRowWidth)));
        androidMergeStack.Bind(IsVisibleProperty,
            static (MainPageViewModel vm) => vm.HasOnlineAndroidDevices);

        var iosMergeStack = new VerticalStackLayout { Spacing = 12, VerticalOptions = LayoutOptions.Start };
        iosMergeStack.SetBinding(BindableLayout.ItemsSourceProperty,
            new Binding(nameof(MainPageViewModel.IosMergeableCommands)));
        BindableLayout.SetItemTemplate(iosMergeStack, MergeModeCommandTemplate());
        iosMergeStack.SetBinding(WidthRequestProperty,
            new Binding(nameof(MainPageViewModel.OnlineIosDevicesMergeRowWidth)));
        iosMergeStack.Bind(IsVisibleProperty,
            static (MainPageViewModel vm) => vm.HasOnlineIosDevices);

        var mergeRow = new HorizontalStackLayout { Spacing = 16 };
        mergeRow.Children.Add(androidMergeStack);
        mergeRow.Children.Add(iosMergeStack);
        mergeRow.Bind(IsVisibleProperty, static (MainPageViewModel vm) => vm.ShowMergeableCommands);

        // Row 3 (merge mode): per-device separated commands — second BindableLayout iteration
        var separatedColumns = new HorizontalStackLayout { Spacing = 16 };
        separatedColumns.SetBinding(BindableLayout.ItemsSourceProperty,
            new Binding(nameof(MainPageViewModel.DisplayDevices)));
        BindableLayout.SetItemTemplate(separatedColumns, MergeSeparatedColumnTemplate());
        separatedColumns.Bind(IsVisibleProperty, static (MainPageViewModel vm) => vm.ShowMergeableCommands);

        var content = new VerticalStackLayout
        {
            Spacing = 12,
            HorizontalOptions = LayoutOptions.Start,
            Children = { deviceColumns, mergeRow, separatedColumns },
        };

        return new ScrollView
        {
            Orientation = ScrollOrientation.Horizontal,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Always,
            HorizontalOptions = LayoutOptions.Start,
            Content = content,
        };
    }

    // ── Device column (card + normal-mode all commands) ──────────────

    private DataTemplate DeviceColumnTemplate() => new(() =>
    {
        var column = new VerticalStackLayout { WidthRequest = DeviceColumnWidth, Spacing = 12 };

        column.Children.Add(BuildDeviceCard());

        // Normal-mode: single flat list of all commands for the device's platform
        var commandsStack = new VerticalStackLayout { Spacing = 12 };
        BindableLayout.SetItemTemplate(commandsStack, PerDeviceCommandTemplate());
        commandsStack.SetBinding(IsVisibleProperty,
            new Binding("BindingContext.ShowPerDeviceColumns", source: this));
        // IsEnabled cascades to all child command buttons — replaces fragile ancestor lookup
        commandsStack.SetBinding(IsEnabledProperty,
            new Binding("IsLoading", converter: InvertedBoolConverter));

        column.Children.Add(commandsStack);

        void UpdateCommandSource()
        {
            if (column.BindingContext is not MainPageDeviceItem item) return;
            var vm = GetRootViewModel(column);
            if (vm == null) return;
            BindableLayout.SetItemsSource(commandsStack,
                item.IsOnline
                    ? (item.Platform == EmulatorPlatform.IOS ? vm.IosAllCommands : vm.AndroidAllCommands)
                    : null);
        }

        column.BindingContextChanged += (_, _) => UpdateCommandSource();
        column.ParentChanged += (_, _) =>
        {
            if (column.Parent == null)
                BindableLayout.SetItemsSource(commandsStack, null);
            else
                UpdateCommandSource();
        };

        return column;
    });

    // ── Flattened device card (online / offline / loading in one Grid) ──

    private Border BuildDeviceCard()
    {
        // ── Online content ───────────────────────────────────────────
        var apkLabel = new Label { FontSize = 14, VerticalOptions = LayoutOptions.Center }
            .Bind(Label.TextProperty, "AndroidDevice.ApkStatusIcon");
        var apkBorder = new Border
        {
            BackgroundColor = Colors.Transparent,
            Padding = new Thickness(2),
            Content = apkLabel,
        };
        apkBorder.SetBinding(ToolTipProperties.TextProperty,
            new Binding("AndroidDevice.ApkStatusTooltip"));
        apkBorder.SetBinding(IsVisibleProperty,
            new Binding("AndroidDevice", converter: IsNotNullConverter));

        var iosStatusLabel = new Label { FontSize = 14, VerticalOptions = LayoutOptions.Center }
            .Bind(Label.TextProperty, "IosDevice.AppVersionStatusIcon");
        var iosStatusBorder = new Border
        {
            BackgroundColor = Colors.Transparent,
            Padding = new Thickness(2),
            Content = iosStatusLabel,
        };
        iosStatusBorder.SetBinding(ToolTipProperties.TextProperty,
            new Binding("IosDevice.AppVersionStatusTooltip"));
        iosStatusBorder.SetBinding(IsVisibleProperty,
            new Binding("IosDevice", converter: IsNotNullConverter));

        var deviceIdLabel = new Label()
            .DynamicResource(StyleProperty, "SubHeaderLabel")
            .Bind(Label.TextProperty, "Device.DisplayName");

        var headerRow = new HorizontalStackLayout
        {
            HorizontalOptions = LayoutOptions.Center,
            Spacing = 6,
            Children = { deviceIdLabel, apkBorder, iosStatusBorder },
        };

        var avdLabel = new Label()
            .DynamicResource(StyleProperty, "CaptionLabel")
            .Bind(Label.TextProperty, "Device.DeviceId");
        avdLabel.HorizontalOptions = LayoutOptions.Center;

        var avdIdTapHost = new Border
        {
            BackgroundColor = Colors.Transparent,
            Padding = new Thickness(4, 2),
            HorizontalOptions = LayoutOptions.Center,
            Content = avdLabel,
        };
        avdIdTapHost.Behaviors.Add(MakeTouchBehavior());
        ToolTipProperties.SetText(avdIdTapHost, "Copy device ID");
        var copyDeviceIdTap = new TapGestureRecognizer();
        copyDeviceIdTap.SetBinding(TapGestureRecognizer.CommandProperty,
            new Binding("BindingContext.CopyDeviceIdCommand", source: this));
        copyDeviceIdTap.SetBinding(TapGestureRecognizer.CommandParameterProperty,
            new Binding("Device.DeviceId"));
        avdIdTapHost.GestureRecognizers.Add(copyDeviceIdTap);

        var runtimeLabel = new Label { FontSize = 11, HorizontalOptions = LayoutOptions.Center }
            .DynamicResource(StyleProperty, "CaptionLabel")
            .Bind(Label.TextProperty, "IosDevice.RuntimeVersion",
                stringFormat: "iOS {0}")
            .Bind(IsVisibleProperty, "IosDevice", converter: IsNotNullConverter);

        var apkStatusLabel = new Label()
            .DynamicResource(StyleProperty, "CaptionLabel")
            .Bind(Label.TextProperty, "AndroidDevice.ApkStatusTooltip")
            .Bind(Label.TextColorProperty, "AndroidDevice.ApkStatus", converter: ApkStatusToColorConverter)
            .Bind(IsVisibleProperty, "AndroidDevice.ShowApkStatusMessage");
        apkStatusLabel.HorizontalOptions = LayoutOptions.Center;
        apkStatusLabel.MaxLines = 2;
        apkStatusLabel.LineBreakMode = LineBreakMode.TailTruncation;

        var iosAppStatusLabel = new Label()
            .DynamicResource(StyleProperty, "CaptionLabel")
            .Bind(Label.TextProperty, "IosDevice.AppVersionStatusTooltip")
            .Bind(Label.TextColorProperty, "IosDevice.AppVersionStatus", converter: ApkStatusToColorConverter)
            .Bind(IsVisibleProperty, "IosDevice.ShowAppVersionStatusMessage");
        iosAppStatusLabel.HorizontalOptions = LayoutOptions.Center;
        iosAppStatusLabel.MaxLines = 2;
        iosAppStatusLabel.LineBreakMode = LineBreakMode.TailTruncation;

        var onlineHeader = new VerticalStackLayout { Spacing = 4 };
        onlineHeader.Children.Add(headerRow);
        onlineHeader.Children.Add(avdIdTapHost);
        onlineHeader.Children.Add(runtimeLabel);
        onlineHeader.Children.Add(apkStatusLabel);
        onlineHeader.Children.Add(iosAppStatusLabel);

        var stopButton = new Button
        {
            Text = "Stop",
            FontSize = 12,
            Padding = new Thickness(8, 4),
            Margin = new Thickness(0, 4, 0, 0),
        }
        .DynamicResource(StyleProperty, "SecondaryButton")
        .Bind(Button.CommandProperty, "BindingContext.StopEmulatorCommand", source: this)
        .Bind(Button.CommandParameterProperty, "Device.DeviceId")
        .Bind(Button.IsEnabledProperty, "Device.IsPending", converter: InvertedBoolConverter);
        stopButton.Behaviors.Add(MakeTouchBehavior());

        var onlineView = new Grid
        {
            RowDefinitions = Rows.Define(Auto, Auto),
            RowSpacing = 8,
            Children =
            {
                onlineHeader.Row(0),
                stopButton.Row(1),
            }
        }.Bind(IsVisibleProperty, static (MainPageDeviceItem item) => item.IsOnline);

        // ── Offline content ──────────────────────────────────────────
        var offlineNameLabel = new Label { HorizontalOptions = LayoutOptions.Center }
            .DynamicResource(StyleProperty, "SubHeaderLabel")
            .Bind(Label.TextProperty, static (MainPageDeviceItem item) => item.AvdName);

        var runButton = new Button
        {
            Text = "Run",
            FontSize = 12,
            Padding = new Thickness(8, 4),
            Margin = new Thickness(0, 4, 0, 0),
            HorizontalOptions = LayoutOptions.Center,
        }
        .DynamicResource(StyleProperty, "SecondaryButton");
        runButton.SetBinding(Button.CommandProperty,
            new Binding("BindingContext.RunEmulatorCommand", source: this));
        runButton.Bind(Button.CommandParameterProperty, static (MainPageDeviceItem item) => item.AvdName);
        runButton.Behaviors.Add(MakeTouchBehavior());

        var offlineView = new Grid
        {
            RowDefinitions = Rows.Define(Star, Auto),
            RowSpacing = 8,
            Children =
            {
                new ContentView { Content = offlineNameLabel }.Row(0),
                runButton.Row(1),
            }
        }.Bind(IsVisibleProperty, static (MainPageDeviceItem item) => item.IsOnline, convert: v => !v);

        // ── Loading overlay ──────────────────────────────────────────
        var loadingOverlay = new Grid
        {
            BackgroundColor = Color.FromArgb("#BB101018"),
            Children =
            {
                new ActivityIndicator
                {
                    WidthRequest = 36,
                    HeightRequest = 36,
                    HorizontalOptions = LayoutOptions.Center,
                    VerticalOptions = LayoutOptions.Center,
                }
                .DynamicResource(ActivityIndicator.ColorProperty, "Primary")
                .Bind(ActivityIndicator.IsRunningProperty, nameof(MainPageDeviceItem.IsLoading)),
            }
        }.Bind(IsVisibleProperty, nameof(MainPageDeviceItem.IsLoading));

        // ── Card border (single flat Grid: online + offline + loading) ──
        var border = new Border
        {
            Padding = new Thickness(16),
            HeightRequest = 190,
            WidthRequest = DeviceColumnWidth,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            Content = new Grid { Children = { onlineView, offlineView, loadingOverlay } },
        };
        border.DynamicResource(StyleProperty, "CardRounded");
        border.GestureRecognizers.Add(CreateSelectDeviceTap());

        var strokeBinding = new MultiBinding { Converter = SelectionKeyToStrokeConverter };
        strokeBinding.Bindings.Add(
            new Binding("BindingContext.SelectedDeviceId", source: this));
        strokeBinding.Bindings.Add(new Binding("SelectionKey"));
        border.SetBinding(Border.StrokeProperty, strokeBinding);

        return border;
    }

    // ── Shared command button content (number prefix + name) ─────────

    private static View BuildCommandButtonContent()
    {
        var numberLabel = new Label
        {
            FontSize = 16,
            FontAttributes = FontAttributes.None,
            LineBreakMode = LineBreakMode.TailTruncation,
        }
        .DynamicResource(Label.TextColorProperty, "TextSecondary")
        .Bind(Label.TextProperty, static (TestCommand c) => c.ShortcutPrefix)
        .Bind(IsVisibleProperty, static (TestCommand c) => c.ShortcutPrefix, convert: (string? s) => !string.IsNullOrEmpty(s));

        var nameLabel = new Label
        {
            FontSize = 16,
            FontAttributes = FontAttributes.Bold,
            LineBreakMode = LineBreakMode.TailTruncation,
            MaxLines = 1,
        }
        .Bind(Label.TextProperty, static (TestCommand c) => c.Name);

        var grid = new Grid
        {
            ColumnDefinitions = [new ColumnDefinition { Width = GridLength.Auto }, new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) }],
            ColumnSpacing = 4,
            HorizontalOptions = LayoutOptions.Fill,
            VerticalOptions = LayoutOptions.Center,
        };
        grid.Add(numberLabel, 0, 0);
        grid.Add(nameLabel, 1, 0);
        return grid;
    }

    // ── Per-device command button template ────────────────────────────
    // Used in both normal mode (DeviceColumnTemplate) and merge-mode
    // separated (MergeSeparatedColumnTemplate).
    // IsEnabled cascades from parent VerticalStackLayout — no ancestor lookup.

    private DataTemplate PerDeviceCommandTemplate() => new(() =>
    {
        var border = new Border
        {
            HeightRequest = 50,
            Content = BuildCommandButtonContent(),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
        }
        .DynamicResource(StyleProperty, "TouchableCardRounded")
        .Bind(ToolTipProperties.TextProperty, static (TestCommand c) => c.Tooltip);
        border.Behaviors.Add(MakeTouchBehavior());

        var tap = new TapGestureRecognizer();
        tap.Tapped += (s, _) =>
        {
            var view = s as Element;
            if (view?.BindingContext is not TestCommand cmd) return;
            var item = GetDeviceItemFromAncestor(view);
            if (item?.IsOnline != true) return;
            var vm = GetRootViewModel(view);
            vm?.ExecuteCommandCommand.Execute(new DeviceCommandParameter(cmd, item.Device!.DeviceId));
        };
        border.GestureRecognizers.Add(tap);

        TestCommand? lastTc = null;
        EventHandler<string?>? lastHandler = null;

        void Unsubscribe()
        {
            if (lastTc == null || lastHandler == null) return;
            lastTc.FlashRequested -= lastHandler;
            lastTc = null;
            lastHandler = null;
        }

        border.BindingContextChanged += (_, _) =>
        {
            Unsubscribe();
            if (border.BindingContext is not TestCommand tc) return;
            if (string.IsNullOrEmpty(border.AutomationId))
                border.AutomationId = tc.AutomationId;
            lastHandler = async (_, deviceId) =>
            {
                var item = GetDeviceItemFromAncestor(border);
                if (deviceId == null || item?.SelectionKey == deviceId)
                    await FlashBorderAsync(border);
            };
            lastTc = tc;
            tc.FlashRequested += lastHandler;
        };

        border.ParentChanged += (_, _) => { if (border.Parent == null) Unsubscribe(); };
        return border;
    });

    // ── Merge-mode command button template ───────────────────────────

    private DataTemplate MergeModeCommandTemplate() => new(() =>
    {
        var border = new Border
        {
            HeightRequest = 50,
            HorizontalOptions = LayoutOptions.Fill,
            Content = BuildCommandButtonContent(),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
        }
        .DynamicResource(StyleProperty, "TouchableCardRounded")
        .Bind(ToolTipProperties.TextProperty, static (TestCommand c) => c.Tooltip);
        border.Behaviors.Add(MakeTouchBehavior());

        var tap = new TapGestureRecognizer();
        tap.SetBinding(TapGestureRecognizer.CommandProperty,
            new Binding("BindingContext.ExecuteCommandOnAllCommand", source: this));
        tap.SetBinding(TapGestureRecognizer.CommandParameterProperty,
            new Binding("BindingContext", source: border));
        border.GestureRecognizers.Add(tap);

        TestCommand? mergeLastTc = null;
        EventHandler<string?>? mergeLastHandler = null;

        void UnsubscribeMerge()
        {
            if (mergeLastTc == null || mergeLastHandler == null) return;
            mergeLastTc.FlashRequested -= mergeLastHandler;
            mergeLastTc = null;
            mergeLastHandler = null;
        }

        border.BindingContextChanged += (_, _) =>
        {
            UnsubscribeMerge();
            if (border.BindingContext is not TestCommand tc) return;
            if (string.IsNullOrEmpty(border.AutomationId))
                border.AutomationId = tc.AutomationId;
            mergeLastHandler = async (_, _) => await FlashBorderAsync(border);
            mergeLastTc = tc;
            tc.FlashRequested += mergeLastHandler;
        };
        border.ParentChanged += (_, _) => { if (border.Parent == null) UnsubscribeMerge(); };

        return border;
    });

    // ── Merge-mode per-device separated column ───────────────────────

    private DataTemplate MergeSeparatedColumnTemplate() => new(() =>
    {
        var column = new VerticalStackLayout { WidthRequest = DeviceColumnWidth, Spacing = 12 };

        var commandsStack = new VerticalStackLayout { Spacing = 12 };
        BindableLayout.SetItemTemplate(commandsStack, PerDeviceCommandTemplate());
        commandsStack.Bind(IsVisibleProperty, static (MainPageDeviceItem item) => item.IsOnline);
        commandsStack.SetBinding(IsEnabledProperty,
            new Binding("IsLoading", converter: InvertedBoolConverter));

        var placeholder = new BoxView
        {
            HeightRequest = 50,
            Color = Colors.Transparent,
        };
        placeholder.Bind(IsVisibleProperty, static (MainPageDeviceItem item) => item.IsOnline, convert: v => !v);

        column.Children.Add(commandsStack);
        column.Children.Add(placeholder);

        void UpdateSeparatedSource()
        {
            if (column.BindingContext is not MainPageDeviceItem item) return;
            var vm = GetRootViewModel(column);
            if (vm == null) return;
            BindableLayout.SetItemsSource(commandsStack,
                item.Platform == EmulatorPlatform.IOS ? vm.IosSeparatedCommands : vm.AndroidSeparatedCommands);
        }

        column.BindingContextChanged += (_, _) => UpdateSeparatedSource();
        column.ParentChanged += (_, _) =>
        {
            if (column.Parent == null)
                BindableLayout.SetItemsSource(commandsStack, null);
            else
                UpdateSeparatedSource();
        };

        return column;
    });

    private static async Task FlashBorderAsync(View view)
    {
        await view.ScaleToAsync(0.95, 80, Easing.CubicOut);
        await view.ScaleToAsync(1.0, 80, Easing.CubicIn);
    }
}
