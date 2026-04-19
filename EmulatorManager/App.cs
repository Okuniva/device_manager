using EmulatorManager.Services;
using EmulatorManager.Services.Android;
using EmulatorManager.Services.iOS;
using EmulatorManager.Utils;
using EmulatorManager.Views;
using Microsoft.Maui.Controls;

namespace EmulatorManager;

public class App : Application
{
    private readonly IAppLifecycleService _lifecycle;

    public App(IApkWatcherService apkWatcherService, IIosAppWatcherService iosAppWatcherService, IAppLifecycleService lifecycle)
    {
        _lifecycle = lifecycle;
        Resources.MergedDictionaries.Add(new Resources.Styles.Colors());
        Resources.MergedDictionaries.Add(new Resources.Styles.Styles(Resources));
        Resources["IsNotNullConverter"] = new IsNotNullConverter();
        Resources["InvertedBoolConverter"] = new InvertedBoolConverter();
        Resources["BoolToStatusColorConverter"] = new BoolToStatusColorConverter();
        Resources["DeviceCommandConverter"] = new DeviceCommandConverter();
        Resources["ApkStatusToColorConverter"] = new ApkStatusToColorConverter();

        MainThread.BeginInvokeOnMainThread(() => // temp MAUI issue fix
        {
            MainPage = new NavigationPage(new MainWindow());
        });

        LogStore.Instance.LogInfo("🚀 Emulator Manager started");
        LogStore.Instance.LogInfo($"📍 App Data Directory: {FileSystem.AppDataDirectory}");
        LogStore.Instance.LogInfo($"📍 Cache Directory: {FileSystem.CacheDirectory}");
        LogStore.Instance.LogInfo("Checking for connected devices...");

        _ = Task.Run(apkWatcherService.Initialize);
        _ = Task.Run(iosAppWatcherService.Initialize);
    }

    protected override void OnSleep() => _lifecycle.NotifySleeping();
    protected override void OnResume() => _lifecycle.NotifyResuming();
}
