using System.Collections.Concurrent;
using System.Diagnostics;
using EmulatorManager.Services;
using EmulatorManager.Utils.ProcessRunner;

namespace EmulatorManager.Utils.AsyncProcessRunner;

/// <summary>
/// Async extension methods for ProcessStartInfo to execute processes without blocking a thread.
/// Mirrors ProcessExtensions.Run but returns Task so the caller can await instead of .Result.
/// </summary>
public static class ProcessExtensionsAsync
{
    private const int ThreadStillRunningExitCode = 259;
    private const int ThreadStillRunningRetry = 20;
    private static readonly TimeSpan ProcessFinishedCheckInterval = TimeSpan.FromMilliseconds(30);

    public static async Task<ProcessResult> RunAsync(
        this ProcessStartInfo processStartInfo,
        string? input = null,
        bool collectOutput = true,
        Func<ProcessOutput, bool>? handleOutput = null,
        bool waitForExit = true,
        TimeSpan? timeout = null,
        bool log = true,
        CancellationToken? cancellationToken = null,
        string? logSource = LogSources.Global)
    {
        processStartInfo.UseShellExecute = false;
        processStartInfo.RedirectStandardOutput = true;
        processStartInfo.RedirectStandardError = true;

        if (input != null)
            processStartInfo.RedirectStandardInput = true;

        var process = new Process
        {
            StartInfo = processStartInfo,
            EnableRaisingEvents = true,
        };

        var tcs = new TaskCompletionSource<ProcessResult>();

        var stopwatch = new Stopwatch();
        var output = new ConcurrentQueue<ProcessOutput>();

        var outputTcs = new TaskCompletionSource<bool>();
        var errorsTcs = new TaskCompletionSource<bool>();
        process.OutputDataReceived += HandleOutputData;
        process.ErrorDataReceived += HandleErrorData;

        process.Exited += HandleExited;

        if (timeout != null)
        {
            var timeoutCts = new CancellationTokenSource();
            timeoutCts.Token.Register(() => Terminate(true));
            timeoutCts.CancelAfter(timeout.Value);
        }

        cancellationToken?.Register(() =>
        {
            Terminate();
            Detach();
        });

        stopwatch.Start();

        if (process.Start())
        {
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }
        else
            tcs.TrySetException(new InvalidOperationException("Failed to start process."));

        if (input == null)
            return waitForExit
                ? await tcs.Task
                : new ProcessResult(Array.Empty<ProcessOutput>(), 0, 0);

        var write = process.StandardInput.WriteLineAsync(input);
        await Task.WhenAll(tcs.Task, write);

        return waitForExit
            ? await tcs.Task
            : new ProcessResult(Array.Empty<ProcessOutput>(), 0, 0);

        void HandleExited(object? sender, EventArgs e)
        {
            // ExitCode 259 means the thread is still running; brief spin on the thread-pool thread.
            for (var retries = 0; retries < ThreadStillRunningRetry && process.ExitCode == ThreadStillRunningExitCode; retries++)
                Thread.Sleep(ProcessFinishedCheckInterval);

            var exitCode = process.ExitCode;
            if (exitCode == ThreadStillRunningExitCode)
                exitCode = 0;

            FinalizeTask(exitCode);
        }

        void HandleOutputData(object? sender, DataReceivedEventArgs? e)
        {
            if (e?.Data == null)
            {
                outputTcs.TrySetResult(true);
                return;
            }

            var o = new ProcessOutput(e.Data);

            if (handleOutput != null)
                try
                {
                    if (!handleOutput.Invoke(o))
                        Detach();
                }
                catch (OperationCanceledException)
                {
                    outputTcs.TrySetCanceled();
                    Terminate();
                    return;
                }
                catch (Exception ex)
                {
                    outputTcs.TrySetException(ex);
                    Terminate();
                    return;
                }

            if (collectOutput)
                output.Enqueue(o);

            if (log)
                LogStore.Instance.LogInfo(o.ToString(), logSource);
        }

        void HandleErrorData(object? sender, DataReceivedEventArgs? e)
        {
            if (e?.Data == null)
            {
                errorsTcs.TrySetResult(true);
                return;
            }

            var o = new ProcessOutput(e.Data, true);

            if (handleOutput != null)
                try
                {
                    if (!handleOutput.Invoke(o))
                        Detach();
                }
                catch (OperationCanceledException)
                {
                    errorsTcs.TrySetCanceled();
                    Terminate();
                    return;
                }
                catch (Exception ex)
                {
                    errorsTcs.TrySetException(ex);
                    Terminate();
                    return;
                }

            if (collectOutput)
                output.Enqueue(o);

            if (log)
                LogStore.Instance.LogError(o.ToString(), logSource);
        }

        void Terminate(bool cancel = false)
        {
            if (cancel)
                tcs.TrySetCanceled();

            if (process == null!)
                return;

            try
            {
                if (!process.HasExited)
                    process.Kill();
            }
            catch (InvalidOperationException)
            {
            }
        }

        void Detach()
        {
            process.Exited -= HandleExited;
            process.OutputDataReceived -= HandleOutputData;
            process.ErrorDataReceived -= HandleErrorData;

            HandleErrorData(null, null);
            HandleOutputData(null, null);

            FinalizeTask(0);
        }

        void FinalizeTask(int exitCode)
        {
            if (exitCode != 0)
                LogStore.Instance.LogError($"Failed! Exit code: {exitCode}", logSource);

            Task.WhenAll(outputTcs.Task, errorsTcs.Task).ContinueWith(t =>
            {
                try
                {
                    var result = new ProcessResult(output.ToArray(), exitCode, stopwatch.ElapsedMilliseconds);
                    process.Dispose();

                    if (t.IsFaulted)
                        tcs.TrySetException(new ProcessResultException(
                            result,
                            $"The process threw an exception: {t.Exception!.InnerException?.Message ?? t.Exception.Message}",
                            exitCode,
                            t.Exception!.InnerException ?? t.Exception));
                    else
                        tcs.TrySetResult(result);
                }
                catch (Exception ex)
                {
                    LogStore.Instance.LogError($"FinalizeTask - The process threw an exception: {ex.Message}", logSource);
                    var result = new ProcessResult(output.ToArray(), exitCode, stopwatch.ElapsedMilliseconds);
                    tcs.TrySetException(new ProcessResultException(
                        result,
                        $"The process threw an exception: {ex.Message}",
                        exitCode,
                        ex));
                }
            }, TaskContinuationOptions.None);
        }
    }
}
