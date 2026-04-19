using CommunityToolkit.Maui.Behaviors;
using CommunityToolkit.Maui.Markup;
using EmulatorManager.Models;
using EmulatorManager.Services;
using EmulatorManager.ViewModels;
using Microsoft.Maui.Controls.Shapes;
using static CommunityToolkit.Maui.Markup.GridRowsColumns;

namespace EmulatorManager.Views;

public class AllDevicesView : ContentView
{
    // Inlined colors avoid needing Application.Current at typed-binding evaluation time
    private static readonly Color StatusOnlineColor = Color.FromArgb("#3FB950");
    private static readonly Color StatusOfflineColor = Color.FromArgb("#8B949E");

    public AllDevicesView()
    {
        using var _ = LogStore.Instance.PushContext("[Perf] AllDevicesView ctor", LogSources.Global);
        AutomationId = "AllDevices_Root";
        this.DynamicResource(BackgroundColorProperty, "BackgroundDark");

        Content = new ScrollView
        {
            Padding = 24,
            Content = new VerticalStackLayout
            {
                Spacing = 24,
                Children =
                {
                    TitleLabel(),
                    ErrorBorder(),
                    StatsGrid(),
                    CreateSection(),
                    AvdsSectionLabel(),
                    AvdsCollection(),
                }
            }
        };
    }

    // ── Section builders (outer context: AllDevicesViewModel) ────────────────

    private static Label TitleLabel() =>
        new Label { Text = "All Devices" }
            .DynamicResource(StyleProperty, "HeaderLabel");

    private static Border ErrorBorder()
    {
        var errorText = new Label
        {
            TextColor = Color.FromArgb("#FCA5A5"),
            FontSize = 14,
            VerticalOptions = LayoutOptions.Center,
        }.Bind(Label.TextProperty, static (AllDevicesViewModel vm) => vm.ErrorMessage);

        return new Border
        {
            BackgroundColor = Color.FromArgb("#3D1515"),
            Stroke = new SolidColorBrush(Color.FromArgb("#7F1D1D")),
            StrokeThickness = 1,
            Padding = new Thickness(20),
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
        }.Bind(IsVisibleProperty, static (AllDevicesViewModel vm) => vm.HasError);
    }

    private static Grid StatsGrid() =>
        new Grid
        {
            ColumnDefinitions = Columns.Define(Star, Star),
            ColumnSpacing = 16,
            Children =
            {
                StatCard("Running",   "Success", "Devices.Count" ).Column(0),
                StatCard("Available", "Primary",  "AllAvds.Count").Column(1),
            }
        };

    // Count bindings use string path — typed bindings don't track CollectionChanged
    private static Border StatCard(string caption, string colorKey, string countPath)
    {
        var countLabel = new Label { FontSize = 32, FontAttributes = FontAttributes.Bold }
            .DynamicResource(Label.TextColorProperty, colorKey)
            .Bind(Label.TextProperty, countPath);

        return new Border
        {
            Padding = new Thickness(20),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            Content = new VerticalStackLayout
            {
                Spacing = 8,
                Children =
                {
                    new Label { Text = caption }.DynamicResource(StyleProperty, "CaptionLabel"),
                    countLabel,
                }
            }
        }.DynamicResource(StyleProperty, "CardRounded");
    }

    private Grid CreateSection()
    {
        var button = new Button { Text = "Create & Init Android 33", AutomationId = "AllDevices_CreateInit33" }
            .DynamicResource(StyleProperty, "PrimaryButton")
            .Bind(Button.CommandProperty,   static (AllDevicesViewModel vm) => vm.CreateAndInitAndroid33Command)
            .Bind(Button.IsEnabledProperty, static (AllDevicesViewModel vm) => vm.IsNotCreating)
            .Invoke(b => b.Behaviors.Add(MakeTouchBehavior()));

        var spinner = new ActivityIndicator
        {
            WidthRequest = 36,
            HeightRequest = 36,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center,
        }
        .DynamicResource(ActivityIndicator.ColorProperty, "Primary")
        .Bind(ActivityIndicator.IsRunningProperty, static (AllDevicesViewModel vm) => vm.IsCreating);

        var overlay = new Grid
        {
            BackgroundColor = Color.FromArgb("#BB101018"),
            Padding = new Thickness(16),
            Children = { spinner },
        }
        .Bind(IsVisibleProperty, static (AllDevicesViewModel vm) => vm.IsCreating);

        return new Grid
        {
            HorizontalOptions = LayoutOptions.Start,
            Children = { button, overlay },
        };
    }

    private static Label AvdsSectionLabel() =>
        new Label { Text = "All Virtual Devices", Margin = new Thickness(0, 12, 0, 0) }
            .DynamicResource(StyleProperty, "SubHeaderLabel");

    private CollectionView AvdsCollection() =>
        new CollectionView
        {
            SelectionMode = SelectionMode.None,
            IsGrouped = true,
            GroupHeaderTemplate = GroupHeaderTemplate(),
            ItemTemplate = AvdDataTemplate(),
            EmptyView = AvdsEmptyView(),
        }
        .Bind(ItemsView.ItemsSourceProperty, static (AllDevicesViewModel vm) => vm.GroupedAvds);

    // ── Group header (inner context: DeviceGroup) ─────────────────────────────

    private static DataTemplate GroupHeaderTemplate() => new DataTemplate(() =>
    {
        var label = new Label
        {
            FontSize = 13,
            FontAttributes = FontAttributes.Bold,
            Margin = new Thickness(0, 16, 0, 6),
        }
        .DynamicResource(Label.TextColorProperty, "OnSurfaceVariant")
        .Bind(Label.TextProperty, static (DeviceGroup g) => g.GroupName);

        return new VerticalStackLayout
        {
            Children =
            {
                label,
                new BoxView { HeightRequest = 1 }
                    .DynamicResource(BoxView.ColorProperty, "SurfaceVariant"),
            }
        };
    });

    // ── DataTemplate (inner context: AvdDevice) ──────────────────────────────

    private DataTemplate AvdDataTemplate() => new DataTemplate(() =>
    {
        var platformIcon = new Label { FontSize = 14, VerticalOptions = LayoutOptions.Center }
            .Bind(Label.TextProperty, static (AvdDevice avd) => avd.PlatformIcon);

        var nameLabel = new Label { VerticalOptions = LayoutOptions.Center }
            .DynamicResource(StyleProperty, "SubHeaderLabel")
            .Bind(Label.TextProperty, static (AvdDevice avd) => avd.NameDisplay);

        var nameRow = new HorizontalStackLayout
        {
            Spacing = 6,
            Children = { platformIcon, nameLabel }
        };

        var statusLabel = new Label { TextColor = Colors.White, FontSize = 12, FontAttributes = FontAttributes.Bold }
            .Bind(Label.TextProperty, static (AvdDevice avd) => avd.StatusText);

        var statusBadge = new Border
        {
            Padding = new Thickness(8, 4),
            VerticalOptions = LayoutOptions.Start,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            Content = statusLabel,
        }
        .Bind<Border, AvdDevice, bool, Color?>(BackgroundColorProperty,
            static (AvdDevice avd) => avd.IsRunning,
            convert: static running => running ? StatusOnlineColor : StatusOfflineColor);

        var deviceIdLabel = new Label { Margin = new Thickness(0, 4, 0, 0) }
            .DynamicResource(StyleProperty, "CaptionLabel")
            .Bind(Label.TextProperty, static (AvdDevice avd) => avd.DeviceIdDisplay);

        // Commands live on the outer VM — bind via "BindingContext.Xxx" with source: this (AllDevicesView)
        var runButton = new Button { Text = "▶ Run", HorizontalOptions = LayoutOptions.Start }
            .DynamicResource(StyleProperty, "PrimaryButton")
            .Bind(Button.CommandProperty,        "BindingContext.RunEmulatorCommand", source: this)
            .Bind(Button.CommandParameterProperty, static (AvdDevice avd) => avd.AvdName)
            .Bind(IsVisibleProperty, static (AvdDevice avd) => avd.IsNotRunning)
            .Invoke(b =>
            {
                b.Behaviors.Add(MakeTouchBehavior());
                b.BindingContextChanged += (_, _) =>
                {
                    if (string.IsNullOrEmpty(b.AutomationId) && b.BindingContext is AvdDevice avd)
                        b.AutomationId = $"AllDevices_Run_{avd.AvdName}";
                };
            });

        var stopButton = new Button { Text = "Stop Emulator", HorizontalOptions = LayoutOptions.Start }
            .DynamicResource(StyleProperty, "SecondaryButton")
            .Bind(Button.CommandProperty,        "BindingContext.StopEmulatorCommand", source: this)
            .Bind(Button.CommandParameterProperty, static (AvdDevice avd) => avd.DeviceId)
            .Bind(IsVisibleProperty, static (AvdDevice avd) => avd.IsRunning)
            .Invoke(b =>
            {
                b.Behaviors.Add(MakeTouchBehavior());
                b.BindingContextChanged += (_, _) =>
                {
                    if (string.IsNullOrEmpty(b.AutomationId) && b.BindingContext is AvdDevice avd)
                        b.AutomationId = $"AllDevices_Stop_{avd.DeviceId}";
                };
            });

        var favoriteButton = new Button
            {
                FontSize = 18,
                BackgroundColor = Colors.Transparent,
                Padding = new Thickness(4),
                VerticalOptions = LayoutOptions.Center,
            }
            .Bind(Button.TextProperty, static (AvdDevice avd) => avd.IsFavorite,
                convert: (bool fav) => fav ? "★" : "☆")
            .Bind(Button.TextColorProperty, static (AvdDevice avd) => avd.IsFavorite,
                convert: (bool fav) => fav ? Color.FromArgb("#F5C518") : Color.FromArgb("#8B949E"))
            .Bind(Button.CommandProperty, "BindingContext.ToggleFavoriteCommand", source: this)
            .Bind(Button.CommandParameterProperty, static (AvdDevice avd) => avd.AvdName)
            .Invoke(b =>
            {
                b.BindingContextChanged += (_, _) =>
                {
                    if (string.IsNullOrEmpty(b.AutomationId) && b.BindingContext is AvdDevice avd)
                        b.AutomationId = $"AllDevices_Favorite_{avd.AvdName}";
                };
            });

        return new Border
        {
            Margin = new Thickness(0, 0, 0, 12),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(12) },
            Content = new Grid
            {
                RowDefinitions = Rows.Define(Auto, Auto, Auto),
                ColumnDefinitions = Columns.Define(Star, Auto, Auto),
                Padding = new Thickness(16),
                Children =
                {
                    nameRow      .Row(0).Column(0),
                    favoriteButton.Row(0).Column(1),
                    statusBadge  .Row(0).Column(2),
                    deviceIdLabel.Row(1).Column(0).ColumnSpan(3),
                    new HorizontalStackLayout
                    {
                        Spacing = 12,
                        Margin = new Thickness(0, 12, 0, 0),
                        Children = { runButton, stopButton },
                    }.Row(2).Column(0).ColumnSpan(3),
                }
            }
        }.DynamicResource(StyleProperty, "CardRounded");
    });

    private static VerticalStackLayout AvdsEmptyView() => new VerticalStackLayout
    {
        Padding = new Thickness(40),
        Spacing = 12,
        HorizontalOptions = LayoutOptions.Center,
        Children =
        {
            new Label { Text = "📱", FontSize = 48, HorizontalOptions = LayoutOptions.Center },
            new Label { Text = "No available virtual devices", HorizontalOptions = LayoutOptions.Center }
                .DynamicResource(StyleProperty, "BodyLabel"),
            new Label { Text = "Create AVDs using Android Studio or iOS Simulators using Xcode", HorizontalOptions = LayoutOptions.Center }
                .DynamicResource(StyleProperty, "CaptionLabel"),
        }
    };
}
