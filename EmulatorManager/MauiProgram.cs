using EmulatorManager.Logging;
using EmulatorManager.Services;
using EmulatorManager.Services.Android;
using EmulatorManager.Services.iOS;
using EmulatorManager.ViewModels;
using Microsoft.Extensions.Logging;
using CommunityToolkit.Maui;
using EmulatorManager.Services.Hotkey;

namespace EmulatorManager;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .UseMauiMaps()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

#if MACCATALYST
        Platforms.MacCatalyst.EditorHandlerExtensions.DisableSmartQuotes();
        Platforms.MacCatalyst.JsonEditorHandler.Setup();
        Platforms.MacCatalyst.LogTextViewHandler.Setup();
        Platforms.MacCatalyst.QuitConfirmPageHandler.Setup();
        builder.ConfigureMauiHandlers(h =>
            h.AddHandler(typeof(Picker), typeof(Platforms.MacCatalyst.MacPickerHandler)));
#endif

        // Initialize static singletons before DI builds — available everywhere without injection
        _ = new LogStore();
        _ = new SettingsService();

        // Attach file sink — every LogStore.LogInfo/Error/Warning call also writes to disk.
        var logDir = Path.Combine(FileSystem.AppDataDirectory, "logs");
        LogStore.Instance.AddSink(new LogFileWriter(logDir));

        // Attach Loki sink if telemetry is enabled in settings.
        var telemetry = SettingsService.Current.Settings.Telemetry;
        if (telemetry.Enabled && !string.IsNullOrWhiteSpace(telemetry.LokiUrl))
        {
            LogStore.Instance.AddAsyncSink(new LokiSink(telemetry.LokiUrl, telemetry.Labels));
        }

        // Register services with interfaces (Dependency Injection)
        builder.Services.AddSingleton<IHotkeyConfigurationService, HotkeyConfigurationService>();
        builder.Services.AddSingleton<ISystemService, SystemService>();
        builder.Services.AddSingleton<IAdbService>(_ => new AdbService(() => SettingsService.Current.Settings));
        builder.Services.AddSingleton<IEmulatorCreationService, EmulatorCreationService>();
        builder.Services.AddSingleton<INavigationService, MauiNavigationService>();
        builder.Services.AddSingleton<IApkWatcherService, ApkWatcherService>();
        builder.Services.AddSingleton<ICitySearchService, CitySearchService>();
        builder.Services.AddSingleton<ILocationService, LocationService>();
        builder.Services.AddSingleton<LocationService>(sp => (LocationService)sp.GetRequiredService<ILocationService>());
        builder.Services.AddSingleton<AndroidActions>();
        builder.Services.AddSingleton<ISimulatorService, SimulatorService>();
        builder.Services.AddSingleton<IIosLocationService, IosLocationService>();
        builder.Services.AddSingleton<IosLocationService>(sp => (IosLocationService)sp.GetRequiredService<IIosLocationService>());
        builder.Services.AddSingleton<IIosAppWatcherService, IosAppWatcherService>();
        builder.Services.AddSingleton<IIosAppStatusService, IosAppStatusService>();
        builder.Services.AddSingleton<IosActions>();
        builder.Services.AddSingleton<IUiDispatcher, MauiUiDispatcher>();
        builder.Services.AddSingleton<IDeviceService, DeviceService>();
        builder.Services.AddSingleton<IApkStatusService, ApkStatusService>();
        builder.Services.AddSingleton<IFavoritesService, FavoritesService>();
        builder.Services.AddSingleton<IAppLifecycleService, AppLifecycleService>();

        // Register ViewModels (Page-based naming convention)
        builder.Services.AddSingleton<MainWindowViewModel>();  // Singleton for master layout
        builder.Services.AddTransient<MainPageViewModel>();     // Transient for fresh instance per navigation
        builder.Services.AddTransient<AllDevicesViewModel>();   // Transient for fresh instance per navigation
        builder.Services.AddTransient<DebugViewModel>();        // Transient for fresh instance per navigation
        builder.Services.AddTransient<SettingsViewModel>();     // Transient for fresh instance per navigation
        builder.Services.AddTransient<KeymapViewModel>();       // Transient for fresh instance per navigation
        
        // Register Views (for Shell navigation)
        builder.Services.AddTransient<Views.MainPageView>();
        builder.Services.AddTransient<Views.AllDevicesView>();
        builder.Services.AddTransient<Views.LogPanel>();
        builder.Services.AddTransient<Views.Sidebar>();
        builder.Services.AddTransient<Views.SettingsView>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
