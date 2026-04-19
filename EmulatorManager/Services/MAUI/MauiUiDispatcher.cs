namespace EmulatorManager.Services;

/// <summary>
/// MAUI implementation of <see cref="IUiDispatcher"/> backed by <see cref="MainThread"/>.
/// </summary>
public class MauiUiDispatcher : IUiDispatcher
{
    public void Run(Action action)
    {
        if (MainThread.IsMainThread)
            action();
        else
            MainThread.BeginInvokeOnMainThread(action);
    }

    public Task RunAsync(Action action) =>
        MainThread.InvokeOnMainThreadAsync(action);

    public Task RunAsync(Func<Task> action) =>
        MainThread.InvokeOnMainThreadAsync(action);

    public Task<T> RunAsync<T>(Func<T> func) =>
        MainThread.InvokeOnMainThreadAsync(func);
}
