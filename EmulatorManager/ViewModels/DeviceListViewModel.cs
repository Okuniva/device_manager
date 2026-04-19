using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EmulatorManager.Models;
using EmulatorManager.Services;
using EmulatorManager.Services.Android;
using EmulatorManager.Services.iOS;

namespace EmulatorManager.ViewModels;

/// <summary>
/// ViewModel for displaying list of running devices
/// Single Responsibility: Device display and stop operations
/// </summary>
public partial class DeviceListViewModel : ViewModelBase
{
    private readonly IAdbService _adbService;
    
    [ObservableProperty]
    private ObservableCollection<AndroidDevice> _devices = new();
    
    [ObservableProperty]
    private bool _isLoading;
    
    [ObservableProperty]
    private string? _errorMessage;
    
    public DeviceListViewModel(
        INavigationService navigationService,
        IAdbService adbService) : base(navigationService)
    {
        _adbService = adbService;
    }
    
    protected override async Task OnInitializeAsync()
    {
        await RefreshDevicesAsync();
    }
    
    [RelayCommand]
    private async Task RefreshDevicesAsync()
    {
        IsLoading = true;
        ErrorMessage = null;
        
        try
        {
            var (isAvailable, adbDevices) = await Task.Run(() =>
            {
                var available = _adbService.IsAdbAvailable();
                if (!available) return (available, new List<AdbDeviceInfo>());
                
                var devices = _adbService.GetDevices();
                return (available, devices);
            });
            
            if (!isAvailable)
            {
                ErrorMessage = "ADB not found. Please ensure Android SDK is installed.";
                Devices.Clear();
            }
            else
            {
                Devices.Clear();
                foreach (var device in adbDevices)
                {
                    Devices.Add(new AndroidDevice(device));
                }
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error fetching devices: {ex.Message}";
            LogStore.Instance.LogError($"Error fetching devices: {ex.Message}", LogSources.Global);
        }
        finally
        {
            IsLoading = false;
        }
    }
    
    [RelayCommand]
    private async Task StopEmulatorAsync(string deviceId)
    {
        var device = Devices.FirstOrDefault(d => d.DeviceId == deviceId);
        if (device?.IsPending == true) return;
        
        IsLoading = true;
        
        try
        {
            using var logContext = LogStore.Instance.PushContext($"Stopping emulator: {deviceId}", deviceId);
            await Task.Run(() => _adbService.StopEmulator(deviceId));
            await Task.Delay(1000);
            await RefreshDevicesAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Error stopping emulator: {ex.Message}";
            LogStore.Instance.LogError(ex.Message, deviceId);
        }
        finally
        {
            IsLoading = false;
        }
    }
}
