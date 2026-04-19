using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EmulatorManager.Services;

namespace EmulatorManager.ViewModels;

/// <summary>
/// ViewModel for DebugView.
/// Responsibilities: Debug console and log testing.
/// </summary>
public partial class DebugViewModel : ViewModelBase, IDisposable
{
    private readonly IUiDispatcher _dispatcher;

    [ObservableProperty]
    private int _logCount;

    public DebugViewModel(INavigationService navigationService, IUiDispatcher uiDispatcher)
        : base(navigationService)
    {
        _dispatcher = uiDispatcher;
        UpdateLogCount();
        LogStore.Instance.EntryAdded += OnEntryAdded;
        LogStore.Instance.Cleared += OnCleared;
    }

    private void OnEntryAdded(string source, string message) =>
        _dispatcher.Run(UpdateLogCount);

    private void OnCleared() =>
        _dispatcher.Run(UpdateLogCount);

    private void UpdateLogCount() =>
        LogCount = LogStore.Instance.SourceLogs.Values.Sum(l => l.Count);

    [RelayCommand]
    private void AddTestLog()
    {
        using var ctx = LogStore.Instance.PushContext("AddTestLog batch", LogSources.Global);
        for (int i = 0; i < 100; i++)
            LogStore.Instance.LogInfo(
                $"🧪 Test log entry #{LogCount + 1} from DebugView - {DateTime.Now:HH:mm:ss}",
                LogSources.Global);
    }

    [RelayCommand]
    private void ClearAllLogs() =>
        LogStore.Instance.Clear();

    public void Dispose()
    {
        LogStore.Instance.EntryAdded -= OnEntryAdded;
        LogStore.Instance.Cleared -= OnCleared;
    }
}
