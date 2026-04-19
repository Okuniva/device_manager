using CommunityToolkit.Mvvm.ComponentModel;

namespace EmulatorManager.Models;

public abstract partial class DeviceBase : ObservableObject
{
    public abstract string DeviceId { get; }
    public abstract string DisplayName { get; }
    public abstract EmulatorPlatform Platform { get; }
    public abstract EmulatorState State { get; }

    public bool IsOnline => State == EmulatorState.Running;

    [ObservableProperty]
    private bool _isLoading;

    [ObservableProperty]
    private bool _isPending;
}
