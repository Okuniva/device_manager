using System.Collections.Concurrent;
using System.Diagnostics;
using EmulatorManager.Services;

namespace EmulatorManager.Utils.ProcessRunner;

/// <summary>
/// Extension methods for ProcessStartInfo to execute processes
/// </summary>
public static class ProcessExtensions
{
    private const int ThreadStillRunningExitCode = 259;
    private const int ThreadStillRunningRetry = 20;
    private static readonly TimeSpan ProcessFinishedCheckInterval = TimeSpan.FromMilliseconds(30);

    public static ProcessResult Run(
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

        // Set to true in FinalizeTask before process.Dispose() so that any late-firing
        // cancellation/timeout callbacks in Terminate() skip HasExited on a disposed process.
        // ObjectDisposedException is a subtype of InvalidOperationException (already caught),
        // but the Mono debugger in debug builds intercepts first-chance exceptions before the
        // catch runs, causing a SIGABRT. Guarding with this flag avoids the throw entirely.
        var isFinalized = false;

        var stopwatch = new Stopwatch();
        var output = new ConcurrentQueue<ProcessOutput>();
        var pendingStderrLogLines = new ConcurrentQueue<string>();

        var outputTcs = new TaskCompletionSource<bool>();
        var errorsTcs = new TaskCompletionSource<bool>();
        process.OutputDataReceived += HandleOutputData;
        process.ErrorDataReceived += HandleErrorData;

        process.Exited += HandleExited;

        if (timeout != null)
        {
            var timeoutCancelToken = new CancellationTokenSource();
            timeoutCancelToken.Token.Register(() => Terminate(true));
            timeoutCancelToken.CancelAfter(timeout.Value);
        }

        cancellationToken?.Register(
            () =>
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
                ? tcs.Task.Result
                : new ProcessResult(null, 0, 0);

        var write = process.StandardInput.WriteLineAsync(input);
        Task.WhenAll(tcs.Task, write).Wait();

        return waitForExit
            ? tcs.Task.Result
            : new ProcessResult(null, 0, 0);

        void HandleExited(object? sender, EventArgs e)
        {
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
                pendingStderrLogLines.Enqueue(o.Data);
        }

        void Terminate(bool cancel = false)
        {
            if (cancel)
                tcs.TrySetCanceled();

            if (process == null! || isFinalized)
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
                    while (pendingStderrLogLines.TryDequeue(out var errLine))
                    {
                        if (exitCode == 0)
                            LogStore.Instance.LogInfo(errLine, logSource);
                        else
                            LogStore.Instance.LogError(errLine, logSource);
                    }

                    var result = new ProcessResult(output.ToArray(), exitCode, stopwatch.ElapsedMilliseconds);
                    isFinalized = true;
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
