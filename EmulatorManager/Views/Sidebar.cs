using CommunityToolkit.Maui.Behaviors;
using CommunityToolkit.Maui.Markup;
using EmulatorManager.Models;
using Microsoft.Maui.Controls.Shapes;

namespace EmulatorManager.Views;

public class Sidebar : ContentView
{
    public event EventHandler<NavigationDestination>? NavigationChanged;
    public event EventHandler<bool>? IsCollapsedChanged;

    private static readonly Color SelectedColor = Color.FromArgb("#21262D");
    private static readonly Color TransparentColor = Colors.Transparent;

    private NavigationDestination _currentDestination = NavigationDestination.MainPage;
    private Border _mainPageButton = null!;
    private Border _allDevicesButton = null!;
    private Border _debugButton = null!;
    private Border _settingsButton = null!;
    private Border _keymapButton = null!;
    private TouchBehavior _mainPageTouch = null!;
    private TouchBehavior _allDevicesTouch = null!;
    private TouchBehavior _debugTouch = null!;
    private TouchBehavior _settingsTouch = null!;
    private TouchBehavior _keymapTouch = null!;

    private VerticalStackLayout _navLayout = null!;
    private BoxView _separator = null!;
    private Border _collapseBtn = null!;
    private Border _expandBtn = null!;
    private bool _isCollapsed;

    // (iconLabel, textLabel) pairs for each nav button — updated on collapse/expand
    private readonly List<(Label icon, Label text)> _navButtonContents = new();

    public Sidebar()
    {
        AutomationId = "MainWindow_Sidebar";
        this.DynamicResource(BackgroundColorProperty, "SurfaceDark");

        (_mainPageButton, _mainPageTouch) = NavButton("Sidebar_MainPage", "⊡", "Main Page", true, OnMainPageTapped);
        (_allDevicesButton, _allDevicesTouch) = NavButton("Sidebar_AllDevices", "⊞", "All Devices", false, OnAllDevicesTapped);
        (_debugButton, _debugTouch) = NavButton("Sidebar_Debug", "◈", "Debug", false, OnDebugTapped);
        (_settingsButton, _settingsTouch) = NavButton("Sidebar_Settings", "⚙", "Settings", false, OnSettingsTapped);
        (_keymapButton, _keymapTouch) = NavButton("Sidebar_Keymap", "⌨", "Hotkeys", false, OnKeymapTapped);

        _navLayout = new VerticalStackLayout
        {
            Padding = new Thickness(8, 8),
            Spacing = 8,
            Children = { _mainPageButton, _allDevicesButton, _debugButton, _settingsButton, _keymapButton }
        };

        _separator = new BoxView
        {
            HeightRequest = 1,
            HorizontalOptions = LayoutOptions.Fill
        }.DynamicResource(BoxView.ColorProperty, "Border");

        // Both buttons occupy the same cell; only one is visible at a time.
        // HorizontalOptions = End keeps them at the same right-anchored position.
        _collapseBtn = ToggleButton("Sidebar_CollapseNav", "‹", OnToggleCollapse);
        _expandBtn = ToggleButton("Sidebar_ExpandNav", "›", OnToggleCollapse);
        _expandBtn.IsVisible = false;

        var footerButtons = new Grid
        {
            Children = { _collapseBtn, _expandBtn }
        };

        var footer = new VerticalStackLayout
        {
            Padding = new Thickness(4, 0, 4, 4),
            Spacing = 4,
            Children = { _separator, footerButtons }
        };

        Content = new Grid
        {
            RowDefinitions =
            [
                new RowDefinition { Height = GridLength.Star },
                new RowDefinition { Height = GridLength.Auto }
            ],
            Children = { _navLayout, footer }
        };
        Grid.SetRow(_navLayout, 0);
        Grid.SetRow(footer, 1);
    }

    private Border ToggleButton(string automationId, string chevron, Action onTapped)
    {
        var label = new Label
        {
            Text = chevron,
            FontSize = 16,
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Center
        }.DynamicResource(Label.TextColorProperty, "TextSecondary");

        var touch = MakeTouchBehavior();
        touch.Command = new Command(onTapped);

        return new Border
        {
            AutomationId = automationId,
            Padding = new Thickness(8, 6),
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(6) },
            Content = label,
            HorizontalOptions = LayoutOptions.End
        }.Invoke(b => b.Behaviors.Add(touch));
    }

    private void OnToggleCollapse()
    {
        _isCollapsed = !_isCollapsed;

        // Compact the nav layout padding so icons fit in the narrow strip
        _navLayout.Padding = _isCollapsed
            ? new Thickness(4, 8)
            : new Thickness(8, 8);

        foreach (var (iconLabel, textLabel) in _navButtonContents)
        {
            textLabel.IsVisible = !_isCollapsed;
            // Span both grid columns when collapsed so icon centers across the button
            Grid.SetColumnSpan(iconLabel, _isCollapsed ? 2 : 1);
            iconLabel.HorizontalOptions = _isCollapsed ? LayoutOptions.Center : LayoutOptions.Start;
        }

        _separator.IsVisible = !_isCollapsed;
        _collapseBtn.IsVisible = !_isCollapsed;
        _expandBtn.IsVisible = _isCollapsed;
        IsCollapsedChanged?.Invoke(this, _isCollapsed);
    }

    private (Border, TouchBehavior) NavButton(
        string automationId, string icon, string text, bool isSelected, Action onTapped)
    {
        var iconLabel = new Label
        {
            Text = icon,
            FontSize = 14,
            HorizontalOptions = LayoutOptions.Start,
            VerticalOptions = LayoutOptions.Center
        }.DynamicResource(Label.TextColorProperty, isSelected ? "TextPrimary" : "TextSecondary");

        var textLabel = new Label
        {
            Text = text,
            FontSize = 14,
            FontAttributes = isSelected ? FontAttributes.Bold : FontAttributes.None,
            VerticalOptions = LayoutOptions.Center
        }.DynamicResource(Label.TextColorProperty, isSelected ? "TextPrimary" : "TextSecondary");

        _navButtonContents.Add((iconLabel, textLabel));

        var contentGrid = new Grid
        {
            ColumnDefinitions =
            [
                new ColumnDefinition { Width = GridLength.Auto },
                new ColumnDefinition { Width = GridLength.Star }
            ],
            ColumnSpacing = 8,
            VerticalOptions = LayoutOptions.Center
        };
        contentGrid.Add(iconLabel, 0, 0);
        contentGrid.Add(textLabel, 1, 0);

        var touchBehavior = MakeTouchBehavior();
        touchBehavior.Command = new Command(onTapped);
        touchBehavior.DefaultBackgroundColor = isSelected ? SelectedColor : TransparentColor;

        var border = new Border
        {
            AutomationId = automationId,
            Padding = new Thickness(8, 10),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(8) },
            Content = contentGrid
        }.Invoke(b => b.Behaviors.Add(touchBehavior));

        border.BackgroundColor = isSelected ? SelectedColor : TransparentColor;
        return (border, touchBehavior);
    }

    private void OnMainPageTapped()
    {
        if (_currentDestination == NavigationDestination.MainPage) return;
        _currentDestination = NavigationDestination.MainPage;
        UpdateSelection();
        NavigationChanged?.Invoke(this, NavigationDestination.MainPage);
    }

    private void OnAllDevicesTapped()
    {
        if (_currentDestination == NavigationDestination.AllDevices) return;
        _currentDestination = NavigationDestination.AllDevices;
        UpdateSelection();
        NavigationChanged?.Invoke(this, NavigationDestination.AllDevices);
    }

    private void OnDebugTapped()
    {
        if (_currentDestination == NavigationDestination.Debug) return;
        _currentDestination = NavigationDestination.Debug;
        UpdateSelection();
        NavigationChanged?.Invoke(this, NavigationDestination.Debug);
    }

    private void OnSettingsTapped()
    {
        if (_currentDestination == NavigationDestination.Settings) return;
        _currentDestination = NavigationDestination.Settings;
        UpdateSelection();
        NavigationChanged?.Invoke(this, NavigationDestination.Settings);
    }

    private void OnKeymapTapped()
    {
        if (_currentDestination == NavigationDestination.Keymap) return;
        _currentDestination = NavigationDestination.Keymap;
        UpdateSelection();
        NavigationChanged?.Invoke(this, NavigationDestination.Keymap);
    }

    public void NavigateTo(NavigationDestination destination)
    {
        if (_currentDestination == destination) return;
        _currentDestination = destination;
        UpdateSelection();
        NavigationChanged?.Invoke(this, destination);
    }

    private void UpdateSelection()
    {
        _mainPageTouch.DefaultBackgroundColor = _currentDestination == NavigationDestination.MainPage ? SelectedColor : TransparentColor;
        _allDevicesTouch.DefaultBackgroundColor = _currentDestination == NavigationDestination.AllDevices ? SelectedColor : TransparentColor;
        _debugTouch.DefaultBackgroundColor = _currentDestination == NavigationDestination.Debug ? SelectedColor : TransparentColor;
        _settingsTouch.DefaultBackgroundColor = _currentDestination == NavigationDestination.Settings ? SelectedColor : TransparentColor;
        _keymapTouch.DefaultBackgroundColor = _currentDestination == NavigationDestination.Keymap ? SelectedColor : TransparentColor;

        _mainPageButton.BackgroundColor = _mainPageTouch.DefaultBackgroundColor;
        _allDevicesButton.BackgroundColor = _allDevicesTouch.DefaultBackgroundColor;
        _debugButton.BackgroundColor = _debugTouch.DefaultBackgroundColor;
        _settingsButton.BackgroundColor = _settingsTouch.DefaultBackgroundColor;
        _keymapButton.BackgroundColor = _keymapTouch.DefaultBackgroundColor;
    }
}
