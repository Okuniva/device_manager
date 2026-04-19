using CommunityToolkit.Mvvm.ComponentModel;
using EmulatorManager.Services;

namespace EmulatorManager.ViewModels;

/// <summary>
/// Base class for all ViewModels
/// Provides common functionality and navigation service
/// </summary>
public abstract class ViewModelBase : ObservableObject
{
    protected readonly INavigationService NavigationService;
    
    protected ViewModelBase(INavigationService navigationService)
    {
        NavigationService = navigationService;
    }

    public async Task InitializeAsync()
    {
        using var _ = LogStore.Instance.PushContext($"[Perf] {GetType().Name}.InitializeAsync", LogSources.Global);
        await OnInitializeAsync();
    }

    protected virtual Task OnInitializeAsync() => Task.CompletedTask;
}
