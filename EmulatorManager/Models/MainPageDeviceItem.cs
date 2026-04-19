using CommunityToolkit.Mvvm.ComponentModel;

namespace EmulatorManager.Models;

/// <summary>
/// Unified display model for the Main Page device list.
/// Represents either an online device (Android or iOS) or an offline favorite placeholder.
/// </summary>
public partial class MainPageDeviceItem : ObservableObject
{
    public string DeviceName { get; }
    public bool IsOnline { get; }
    public EmulatorPlatform Platform { get; }

    /// <summary>Non-null for online devices; null for offline favorites.</summary>
    public DeviceBase? Device { get; }

    /// <summary>Convenience cast — non-null only for online Android devices.</summary>
    public AndroidDevice? AndroidDevice => Device as AndroidDevice;

    /// <summary>Convenience cast — non-null only for online iOS devices.</summary>
    public IosSimulatorDevice? IosDevice => Device as IosSimulatorDevice;

    /// <summary>
    /// Forwards IsLoading from the underlying device so per-device command buttons
    /// can disable themselves while a command is in flight.
    /// </summary>
    public bool IsLoading => Device?.IsLoading ?? false;

    public string SelectionKey => Device?.DeviceId ?? DeviceName;

    // Keep AvdName as a convenience alias for backward compatibility in bindings
    public string AvdName => DeviceName;

    public MainPageDeviceItem(AndroidDevice device)
    {
        Device = device;
        DeviceName = device.DisplayName;
        Platform = EmulatorPlatform.Android;
        IsOnline = true;
        device.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DeviceBase.IsLoading))
                OnPropertyChanged(nameof(IsLoading));
        };
    }

    public MainPageDeviceItem(IosSimulatorDevice device)
    {
        Device = device;
        DeviceName = device.DisplayName;
        Platform = EmulatorPlatform.IOS;
        IsOnline = true;
        device.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DeviceBase.IsLoading))
                OnPropertyChanged(nameof(IsLoading));
        };
    }

    /// <summary>For offline iOS simulator favorites: the UDID passed to BootSimulator. Null for offline Android AVDs.</summary>
    public string? OfflineUdid { get; }

    /// <summary>Offline favorite placeholder (Android AVD).</summary>
    public MainPageDeviceItem(string avdName)
    {
        DeviceName = avdName;
        Platform = EmulatorPlatform.Android;
        IsOnline = false;
    }

    /// <summary>Offline favorite placeholder (iOS simulator). DeviceName is the human-readable name; OfflineUdid is used to boot.</summary>
    public MainPageDeviceItem(SimulatorDeviceInfo sim)
    {
        DeviceName = sim.RuntimeVersion.Length > 0 ? $"{sim.Name} ({sim.RuntimeVersion})" : sim.Name;
        OfflineUdid = sim.Udid;
        Platform = EmulatorPlatform.IOS;
        IsOnline = false;
    }

    /// <summary>Offline favorite placeholder with explicit platform.</summary>
    public MainPageDeviceItem(string name, EmulatorPlatform platform)
    {
        DeviceName = name;
        Platform = platform;
        IsOnline = false;
    }
}
