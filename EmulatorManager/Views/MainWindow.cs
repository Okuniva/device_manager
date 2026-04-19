using CommunityToolkit.Maui.Behaviors;
using CommunityToolkit.Maui.Markup;
using EmulatorManager.Controls;
using EmulatorManager.Models;
using EmulatorManager.ViewModels;
using EmulatorManager.Services;
using EmulatorManager.Services.Android;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui.Controls.Shapes;
#if MACCATALYST
using EmulatorManager.Platforms.MacCatalyst;
using UIKit;
#endif

namespace EmulatorManager.Views;

public class MainWindow : ContentPage
{
    private MainWindowViewModel? _mainWindowViewModel;
    private IServiceProvider? _serviceProvider;
    private NavigationDestination _currentDestination = NavigationDestination.MainPage;
    private ContentView ContentArea = null!;
    private Sidebar SidebarView = null!;
    private MenuFlyoutItem _refreshItem = null!;

    public MainWindow()
    {
        NavigationPage.SetHasNavigationBar(this, false);
        this.DynamicResource(BackgroundColorProperty, "BackgroundDark");

        var saveItem = new MenuFlyoutItem { Text = "Save Settings" };
        saveItem.Clicked += OnSaveSettingsClicked;

        var reloadItem = new MenuFlyoutItem { Text = "Reload Settings" };
        reloadItem.Clicked += OnReloadSettingsClicked;

        var fileMenu = new MenuBarItem { Text = "File" };
        fileMenu.Add(saveItem);
        fileMenu.Add(reloadItem);

        var settingsItem = new MenuFlyoutItem { Text = "Settings" };
        settingsItem.Clicked += OnOpenSettingsClicked;

        _refreshItem = new MenuFlyoutItem { Text = "Refresh" };

        var viewMenu = new MenuBarItem { Text = "View" };
        viewMenu.Add(settingsItem);
        viewMenu.Add(_refreshItem);

        MenuBarItems.Add(fileMenu);
        MenuBarItems.Add(viewMenu);

        SidebarView = new Sidebar();
        SidebarView.NavigationChanged += OnNavigationChanged;

        var sidebarBorder = new Border
        {
            StrokeThickness = 1,
            Content = SidebarView
        }.DynamicResource(Border.BackgroundColorProperty, "SurfaceDark")
         .DynamicResource(Border.StrokeProperty, "Border");

        var sidebarColDef = new ColumnDefinition { Width = 200 };

        ContentArea = new ContentView
        {
            AutomationId = "MainWindow_ContentArea"
        }.DynamicResource(ContentView.BackgroundColorProperty, "BackgroundDark");

        var gridSplitter = new GridSplitter
        {
            ResizeDirection = GridSplitterDirection.Row
        }.DynamicResource(GridSplitter.GripColorProperty, "Border")
         .DynamicResource(GridSplitter.BackgroundColorProperty, "SurfaceDark");
        gridSplitter.SetValue(GridSplitter.MinBeforeSizeProperty, 200.0);
        gridSplitter.SetValue(GridSplitter.MinAfterSizeProperty, 80.0);

        var logPanel = new LogPanel();

        var rootGrid = new Grid
        {
            ColumnDefinitions = [sidebarColDef, new ColumnDefinition { Width = GridLength.Star }],
            RowDefinitions =
            [
                new RowDefinition { Height = GridLength.Star },
                new RowDefinition { Height = GridLength.Auto },
                new RowDefinition { Height = 340 },
            ],
            Children = { sidebarBorder, ContentArea, gridSplitter, logPanel }
        };

        Grid.SetRow(sidebarBorder, 0);
        Grid.SetColumn(sidebarBorder, 0);
        Grid.SetRowSpan(sidebarBorder, 3);

        Grid.SetRow(ContentArea, 0);
        Grid.SetColumn(ContentArea, 1);

        Grid.SetRow(gridSplitter, 1);
        Grid.SetColumn(gridSplitter, 1);

        Grid.SetRow(logPanel, 2);
        Grid.SetColumn(logPanel, 1);

        SidebarView.IsCollapsedChanged += (_, collapsed) =>
        {
            sidebarColDef.Width = collapsed ? new GridLength(44) : new GridLength(200);
            ((IView)rootGrid).InvalidateMeasure();
        };

        Content = rootGrid;
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object? sender, EventArgs e)
    {
        using var _ = LogStore.Instance.PushContext("[MainWindow] OnLoaded");

        _serviceProvider = Handler?.MauiContext?.Services;

        if (_serviceProvider == null)
        {
            LogStore.Instance.LogError("[MainWindow] Init failed: Handler or MauiContext.Services is null. Main Page and All Devices will not load.");
            return;
        }

        _mainWindowViewModel = _serviceProvider.GetRequiredService<MainWindowViewModel>();
        BindingContext = _mainWindowViewModel;

        await ShowPage(NavigationDestination.MainPage);

        using (LogStore.Instance.PushContext("[MainWindow] Load hotkeys"))
            await _mainWindowViewModel.InitializeAsync();

        SetupNativeHotkeys(_mainWindowViewModel);
#if MACCATALYST
        // Rebuild the macOS menu bar now that hotkey commands are loaded,
        // so AppDelegate.BuildMenu can register them as global NSMenu shortcuts.
        RebuildMenu();
        SetupQuitHandler();
#endif
    }

    private void SetupNativeHotkeys(MainWindowViewModel vm)
    {
#if MACCATALYST
        var rootVc = Platform.GetCurrentUIViewController();
        if (rootVc == null)
        {
            LogStore.Instance.LogWarning("[MainWindow] SetupNativeHotkeys: rootVc is null, hotkeys won't work");
            return;
        }

        NativeHotkeyHandler.Initialize(vm.HotkeyService, name =>
        {
            var locationService = _serviceProvider?.GetService<LocationService>();
            if (locationService?.IsPickerVisible == true && name == "CloseWindow")
            {
                locationService.ClosePickerCommand.Execute(null);
                return;
            }

            if (name == "Quit" || name == "CloseWindow")
            {
                EmulatorManager.Platforms.MacCatalyst.AppQuitController.Terminate();
                return;
            }

            if (locationService?.IsPickerVisible == true)
            {
                if (name == "LocationPickerClose")
                {
                    locationService.ClosePickerCommand.Execute(null);
                    return;
                }
                if (name == "LocationPickerFocusCoord")
                {
                    locationService.RequestCitySearchFocus();
                    return;
                }
                if (name == "RunSelectedDevice" && locationService.HasDraftLocation)
                {
                    locationService.ApplyDraftCommand.Execute(null);
                    return;
                }
                // Swallow everything else — only picker-specific hotkeys above are allowed.
                return;
            }

            if (TryHandleNavigationHotkey(name))
                return;
            var action = (ContentArea.Content?.BindingContext as MainPageViewModel)?.GetHotkeyAction(name);
            action?.Invoke();
        }, rootVc);
#endif
    }

    private bool TryHandleNavigationHotkey(string name)
    {
        var dest = name switch
        {
            "NavigateToMainPage" => NavigationDestination.MainPage,
            "NavigateToAllDevices" => NavigationDestination.AllDevices,
            "NavigateToDebug" => NavigationDestination.Debug,
            "NavigateToSettings" => NavigationDestination.Settings,
            "NavigateToKeymap" => NavigationDestination.Keymap,
            _ => (NavigationDestination?)null
        };
        if (dest == null) return false;
        SidebarView.NavigateTo(dest.Value);
        return true;
    }

#if MACCATALYST
    [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern IntPtr ObjcMsgSendPtr(IntPtr self, IntPtr sel);

    [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern void ObjcMsgSendVoid(IntPtr self, IntPtr sel);

    [System.Runtime.InteropServices.DllImport("/usr/lib/libobjc.A.dylib", EntryPoint = "objc_msgSend")]
    private static extern bool ObjcMsgSendBool(IntPtr self, IntPtr sel, IntPtr arg);

    private static void RebuildMenu()
    {
        // UIMenuSystem.mainMenuSystem is not bound in .NET — use ObjC runtime directly.
        var cls = ObjCRuntime.Class.GetHandle("UIMenuSystem");
        if (cls == IntPtr.Zero) return;

        var mainMenuSel = ObjCRuntime.Selector.GetHandle("mainMenuSystem");
        // Check if the class responds to the selector (not available on all macOS versions)
        if (!ObjcMsgSendBool(cls, ObjCRuntime.Selector.GetHandle("respondsToSelector:"), mainMenuSel))
            return;

        var mainSystem = ObjcMsgSendPtr(cls, mainMenuSel);
        if (mainSystem != IntPtr.Zero)
            ObjcMsgSendVoid(mainSystem, ObjCRuntime.Selector.GetHandle("setNeedsRebuildMenu"));
    }

    private void SetupQuitHandler()
    {
        EmulatorManager.Platforms.MacCatalyst.AppQuitController.ShowQuitDialogAndReply = async () =>
        {
            var page = new QuitConfirmPage();
            await Navigation.PushModalAsync(page);
            var (quit, dontAskAgain) = await page.ResultTask;
            if (quit)
            {
                if (dontAskAgain)
                    SettingsService.Current.SetDoNotAskConfirmQuitDialog(true);
                EmulatorManager.Platforms.MacCatalyst.AppQuitController.ReplyYes();
            }
            else
            {
                EmulatorManager.Platforms.MacCatalyst.AppQuitController.ReplyNo();
            }
        };
    }
#endif

    private void OnSaveSettingsClicked(object? sender, EventArgs e)
    {
        if (ContentArea.Content is SettingsView sv && sv.BindingContext is SettingsViewModel svm)
            svm.SaveSettingsCommand.Execute(null);
        else
            LogStore.Instance.LogWarning("[Menu] SaveSettings: Settings view not active");
    }

    private async void OnOpenSettingsClicked(object? sender, EventArgs e)
    {
        await ShowPage(NavigationDestination.Settings);
    }

    private void OnReloadSettingsClicked(object? sender, EventArgs e)
    {
        OnReloadSettings();
    }

    private void OnReloadSettings()
    {
        SettingsService.Current.ReloadSettings();
        if (ContentArea.Content is SettingsView sv && sv.BindingContext is SettingsViewModel svm)
            svm.ReloadSettingsCommand.Execute(null);
    }

    private async void OnNavigationChanged(object? sender, NavigationDestination destination)
    {
        _currentDestination = destination;
        await ShowPage(destination);
    }

    private async Task ShowPage(NavigationDestination destination)
    {
        if (_serviceProvider == null) return;

        using var _ = LogStore.Instance.PushContext($"[ShowPage] {destination}");

        if (ContentArea.Content is View oldView && oldView.BindingContext is IDisposable disposable)
        {
            disposable.Dispose();
        }

        ContentView? view = null;
        ViewModelBase? viewModel = null;

        try
        {
            switch (destination)
            {
                case NavigationDestination.MainPage:
                    var mainPageVm = _serviceProvider.GetRequiredService<MainPageViewModel>();
                    viewModel = mainPageVm;
                    view = _serviceProvider.GetRequiredService<MainPageView>();
                    view.BindingContext = viewModel;
                    _refreshItem.Command = mainPageVm.RefreshDevicesCommand;
                    break;

                case NavigationDestination.AllDevices:
                    viewModel = _serviceProvider.GetRequiredService<AllDevicesViewModel>();
                    view = new AllDevicesView { BindingContext = viewModel };
                    _refreshItem.Command = null;
                    break;

                case NavigationDestination.Debug:
                    viewModel = _serviceProvider.GetRequiredService<DebugViewModel>();
                    view = new DebugView { BindingContext = viewModel };
                    _refreshItem.Command = null;
                    break;

                case NavigationDestination.Settings:
                    viewModel = _serviceProvider.GetRequiredService<SettingsViewModel>();
                    view = new SettingsView { BindingContext = viewModel };
                    _refreshItem.Command = null;
                    break;

                case NavigationDestination.Keymap:
                    viewModel = _serviceProvider.GetRequiredService<KeymapViewModel>();
                    view = new KeymapView { BindingContext = viewModel };
                    _refreshItem.Command = null;
                    break;
            }
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"[ShowPage] Failed to create view for {destination}: {ex}", LogSources.Global);
        }

        if (view != null)
        {
            ContentArea.Content = view;

            if (viewModel != null)
            {
                using (LogStore.Instance.PushContext("VM init"))
                    await viewModel.InitializeAsync();
            }
        }
    }
}
