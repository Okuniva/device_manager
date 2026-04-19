namespace EmulatorManager.Services;

/// <summary>
/// Abstraction for UI-thread dispatching.
/// Removes scattered MainThread.* calls, enables unit-testing without a real UI thread.
/// </summary>
public interface IUiDispatcher
{
    /// <summary>
    /// Post an action to the UI thread (fire-and-forget).
    /// </summary>
    void Run(Action action);

    /// <summary>
    /// Run an action on the UI thread and await its completion.
    /// </summary>
    Task RunAsync(Action action);

    /// <summary>
    /// Run an async action on the UI thread and await its completion.
    /// </summary>
    Task RunAsync(Func<Task> action);

    /// <summary>
    /// Run a function on the UI thread and return the result.
    /// </summary>
    Task<T> RunAsync<T>(Func<T> func);
}
