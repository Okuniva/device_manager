using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EmulatorManager.Models;
using EmulatorManager.Services;
using EmulatorManager.Services.Android;
using EmulatorManager.Services.iOS;

namespace EmulatorManager.ViewModels;

/// <summary>
/// ViewModel for AllDevicesView
/// Responsibilities: Show running devices + available AVDs, launch emulators
/// </summary>
public partial class AllDevicesViewModel : ViewModelBase
{
    private readonly IAdbService _adbService;
    private readonly ISimulatorService _simulatorService;
    private readonly IEmulatorCreationService _emulatorCreationService;
    private readonly IFavoritesService _favoritesService;

    [ObservableProperty]
    private ObservableCollection<AndroidDevice> _devices = new();

    [ObservableProperty]
    private ObservableCollection<AvdDevice> _allAvds = new();

    [ObservableProperty]
    private ObservableCollection<DeviceGroup> _groupedAvds = new();

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotCreating))]
    private bool _isCreating;

    public bool IsNotCreating => !IsCreating;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasError))]
    private string? _errorMessage;

    public bool HasError => ErrorMessage != null;

    public AllDevicesViewModel(
        INavigationService navigationService,
        IAdbService adbService,
        ISimulatorService simulatorService,
        IEmulatorCreationService emulatorCreationService,
        IFavoritesService favoritesService) : base(navigationService)
    {
        using var _ = LogStore.Instance.PushContext("[Perf] AllDevicesViewModel ctor", LogSources.Global);
        _adbService = adbService;
        _simulatorService = simulatorService;
        _emulatorCreationService = emulatorCreationService;
        _favoritesService = favoritesService;
    }

    protected override async Task OnInitializeAsync()
    {
        await RefreshDataAsync();
    }

    [RelayCommand]
    private async Task RefreshDataAsync()
    {
        IsLoading = true;
        ErrorMessage = null;

        try
        {
            var (isAvailable, adbDevices, avds, iosSimulators) = await Task.Run(() =>
            {
                var available = _adbService.IsAdbAvailable();
                List<AdbDeviceInfo> devices = [];
                List<string> avdList = [];
                if (available)
                {
                    devices = _adbService.GetDevices();
                    avdList = _adbService.GetAvailableAvds();
                }

                List<SimulatorDeviceInfo> iosSims = [];
                try { iosSims = _simulatorService.GetDevices(); } catch { /* xcrun not available */ }

                return (available, devices, avdList, iosSims);
            });

            if (!isAvailable)
            {
                LogStore.Instance.LogError("[AllDevices] ADB state: LOST — cannot load AVDs. Check log for details.", LogSources.Global);
                ErrorMessage = "ADB not found. Please ensure Android SDK is installed.";
                Devices.Clear();
            }
            else
            {
                Devices.Clear();
                foreach (var device in adbDevices)
                    Devices.Add(new AndroidDevice(device));
            }

            // Build combined virtual device list (Android AVDs + iOS Simulators)
            var runningDevices = adbDevices
                .Where(d => d.AvdName != null)
                .ToDictionary(d => d.AvdName!, d => d);

            var favorites = _favoritesService.GetFavorites();

            var newAvds = new List<AvdDevice>();

            // Android AVDs
            foreach (var avd in avds)
            {
                if (runningDevices.TryGetValue(avd, out var device))
                {
                    newAvds.Add(new AvdDevice(
                        AvdName: avd,
                        IsRunning: true,
                        DeviceId: device.Id,
                        State: device.State,
                        IsFavorite: favorites.Contains(avd),
                        Platform: EmulatorPlatform.Android
                    ));
                }
                else
                {
                    newAvds.Add(new AvdDevice(
                        AvdName: avd,
                        IsRunning: false,
                        IsFavorite: favorites.Contains(avd),
                        Platform: EmulatorPlatform.Android
                    ));
                }
            }

            // iOS Simulators
            foreach (var sim in iosSimulators)
            {
                var displayName = sim.RuntimeVersion.Length > 0
                    ? $"{sim.Name} ({sim.RuntimeVersion})"
                    : sim.Name;
                newAvds.Add(new AvdDevice(
                    AvdName: sim.Udid,
                    IsRunning: sim.State == EmulatorState.Running,
                    DeviceId: sim.Udid,
                    State: sim.State,
                    IsFavorite: _favoritesService.IsSimulatorFavorite(sim.Name, sim.RuntimeVersionNumber),
                    Platform: EmulatorPlatform.IOS,
                    DisplayName: displayName,
                    SimulatorName: sim.Name,
                    SimulatorVersionNumber: sim.RuntimeVersionNumber
                ));
            }

            if (AllAvds.SequenceEqual(newAvds))
                return;

            AllAvds = new ObservableCollection<AvdDevice>(newAvds);
            RebuildGroupedAvds();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error refreshing data: {ex.Message}";
            LogStore.Instance.LogError($"Error refreshing data: {ex.Message}", LogSources.Global);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private void RebuildGroupedAvds()
    {
        var groups = new List<DeviceGroup>();

        var androidAvds = AllAvds.Where(a => a.Platform == EmulatorPlatform.Android).ToList();
        if (androidAvds.Count > 0)
            groups.Add(new DeviceGroup("Android", androidAvds));

        var iosGroups = AllAvds
            .Where(a => a.Platform == EmulatorPlatform.IOS)
            .GroupBy(a => a.SimulatorVersionNumber ?? "Unknown")
            .OrderByDescending(g => Version.TryParse(g.Key, out var v) ? v : new Version(0, 0))
            .Select(g => new DeviceGroup($"iOS {g.Key}", g));

        groups.AddRange(iosGroups);
        GroupedAvds = new ObservableCollection<DeviceGroup>(groups);
    }

    [RelayCommand]
    private void ToggleFavorite(string avdName)
    {
        var device = AllAvds.FirstOrDefault(a => a.AvdName == avdName);
        bool current;
        if (device?.Platform == EmulatorPlatform.IOS)
        {
            var simName = device.SimulatorName ?? device.DisplayName ?? avdName;
            var simVersion = device.SimulatorVersionNumber ?? string.Empty;
            current = _favoritesService.IsSimulatorFavorite(simName, simVersion);
            _favoritesService.SetSimulatorFavorite(simName, simVersion, !current);
        }
        else
        {
            current = _favoritesService.IsFavorite(avdName);
            _favoritesService.SetFavorite(avdName, !current);
        }

        foreach (var group in GroupedAvds)
            for (var j = 0; j < group.Count; j++)
                if (group[j].AvdName == avdName) { group[j] = group[j] with { IsFavorite = !current }; break; }

        for (var i = 0; i < AllAvds.Count; i++)
            if (AllAvds[i].AvdName == avdName) { AllAvds[i] = AllAvds[i] with { IsFavorite = !current }; break; }
    }

    [RelayCommand]
    private async Task RunEmulatorAsync(string avdNameOrUdid)
    {
        ErrorMessage = null;

        try
        {
            var avdDevice = AllAvds.FirstOrDefault(a => a.AvdName == avdNameOrUdid || a.DeviceId == avdNameOrUdid);
            if (avdDevice?.Platform == EmulatorPlatform.IOS)
            {
                using var logContext = LogStore.Instance.PushContext($"Booting iOS simulator: {avdNameOrUdid}", LogSources.Global);
                await Task.Run(() => _simulatorService.BootSimulator(avdDevice.DeviceId!));
            }
            else
            {
                using var logContext = LogStore.Instance.PushContext($"Starting emulator: {avdNameOrUdid}", LogSources.Global);
                await Task.Run(() => _adbService.StartEmulator(avdNameOrUdid));
            }

            await Task.Delay(2000);
            await RefreshDataAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error starting emulator: {ex.Message}";
            LogStore.Instance.LogError(ex.Message, LogSources.Global);
        }
    }

    [RelayCommand]
    private async Task StopEmulatorAsync(string deviceId)
    {
        ErrorMessage = null;

        try
        {
            var avdDevice = AllAvds.FirstOrDefault(a => a.DeviceId == deviceId);
            if (avdDevice?.Platform == EmulatorPlatform.IOS)
            {
                using var logContext = LogStore.Instance.PushContext($"Shutting down iOS simulator: {deviceId}", deviceId);
                await Task.Run(() => _simulatorService.ShutdownSimulator(deviceId));
            }
            else
            {
                using var logContext = LogStore.Instance.PushContext($"Stopping emulator: {deviceId}", deviceId);
                await Task.Run(() => _adbService.StopEmulator(deviceId));
            }

            await Task.Delay(1000);
            await RefreshDataAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error stopping emulator: {ex.Message}";
            LogStore.Instance.LogError(ex.Message, deviceId);
        }
    }

    [RelayCommand]
    private async Task CreateAndInitAndroid33Async()
    {
        ErrorMessage = null;
        IsCreating = true;

        try
        {
            using var logContext = LogStore.Instance.PushContext("Create & Init Android 33", LogSources.Global);
            await _emulatorCreationService.CreateAndInitAndroid33Async();

            await RefreshDataAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error creating emulator: {ex.Message}";
            LogStore.Instance.LogError(ex.Message, LogSources.Global);
        }
        finally
        {
            IsCreating = false;
        }
    }
}
