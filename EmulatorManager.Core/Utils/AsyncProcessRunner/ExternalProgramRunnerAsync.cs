using System.Diagnostics;
using System.Runtime.InteropServices;
using EmulatorManager.Services;
using EmulatorManager.Utils.ProcessRunner;

namespace EmulatorManager.Utils.AsyncProcessRunner;

/// <summary>
/// Async runner for external programs. Drop-in async replacement for ExternalProgramRunner.
/// Callers can await directly without Task.Run wrappers.
/// </summary>
public static class ExternalProgramRunnerAsync
{
    private static TimeSpan DefaultTimeout => TimeSpan.FromMinutes(5);

    public static async Task<ProcessResult> RunAsync(
        string path,
        string? arguments = null,
        Func<ProcessOutput, bool>? handleOutput = null,
        bool log = true,
        bool waitForExit = true,
        bool assert = true,
        TimeSpan? timeout = null,
        bool collectOutput = true,
        CancellationToken? cancellationToken = null,
        string? workingDirectory = null,
        string message = "Starting process",
        string? logSource = LogSources.Global)
    {
        var result = await RunProcessAsync(
            FindCommand(path),
            message,
            arguments,
            null,
            handleOutput,
            waitForExit,
            collectOutput,
            timeout,
            log,
            cancellationToken,
            workingDirectory,
            logSource);

        if (result.IsSuccess)
            LogStore.Instance.LogInfo($"{message} completed in {result.Elapsed.TotalSeconds:F2}s", logSource);
        else
        {
            LogStore.Instance.LogError(
                $"Failed {message} in {result.Elapsed.TotalSeconds:F2}s (exit {result.ExitCode})", logSource);

            if (!string.IsNullOrWhiteSpace(result.Output))
                LogStore.Instance.LogError($"Output: {result.Output.Trim()}", logSource);

            if (assert)
            {
                const int maxOutputLength = 255;
                throw new ProcessResultException(
                    result,
                    $"Failed to execute: {path} {arguments} - exit code: {result.ExitCode}, " +
                    $"with first {maxOutputLength} output symbols: {result.Output.Substring(0, Math.Min(maxOutputLength, result.Output.Length))}",
                    result.ExitCode);
            }
        }

        return result;
    }

    public static async Task<ProcessResult> RunWithInputAsync(
        string input,
        string path,
        string? arguments = null,
        bool collectOutput = true,
        Func<ProcessOutput, bool>? handleOutput = null,
        bool assert = true,
        string message = "Starting process",
        string? logSource = LogSources.Global)
    {
        var result = await RunProcessAsync(
            FindCommand(path),
            message,
            arguments,
            input,
            handleOutput,
            collectOutput: collectOutput,
            logSource: logSource);

        if (assert && !result.IsSuccess)
            throw new ProcessResultException(
                result,
                $"Failed to execute: {path} {arguments} - exit code: {result.ExitCode}\n{result.Output}",
                result.ExitCode);

        LogStore.Instance.LogInfo(message + result, logSource);
        LogStore.Instance.LogInfo(result.Output, logSource);

        return result;
    }

    private static async Task<ProcessResult> RunProcessAsync(
        string path,
        string message,
        string? arguments = null,
        string? input = null,
        Func<ProcessOutput, bool>? handleOutput = null,
        bool waitForExit = true,
        bool collectOutput = true,
        TimeSpan? timeout = null,
        bool log = true,
        CancellationToken? cancellationToken = null,
        string? workingDirectory = null,
        string? logSource = LogSources.Global)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            path = PreparePathForWindowsOS(path);

        var psi = new ProcessStartInfo
        {
            FileName = path,
            CreateNoWindow = true,
        };

        if (arguments != null)
            psi.Arguments = arguments;

        if (workingDirectory != null)
            psi.WorkingDirectory = workingDirectory;

        LogStore.Instance.LogInfo($"{message} | {path} {arguments}", logSource);

        return await psi.RunAsync(
            input,
            collectOutput,
            handleOutput,
            waitForExit,
            timeout ?? DefaultTimeout,
            log,
            cancellationToken,
            logSource);
    }

    private static string FindCommand(string path, bool allowOSFallback = true)
    {
        if (File.Exists(path))
            return path;

        var exePath = Path.ChangeExtension(path, "exe");
        var noExtensionPath = Path.ChangeExtension(path, null);

        if (File.Exists(exePath))
            path = exePath;
        else if (File.Exists(noExtensionPath))
            path = noExtensionPath;
        else if (!allowOSFallback)
            throw new FileNotFoundException("Unable to find command file.", path);

        return path;
    }

    private static string PreparePathForWindowsOS(string path)
    {
        var processStartInfo = new ProcessStartInfo
        {
            FileName = "where",
            CreateNoWindow = true,
            Arguments = path,
        };

        // Sync call is acceptable here — this only runs on Windows path resolution,
        // not on the UI thread (called from within RunProcessAsync on a thread-pool context).
        var result = processStartInfo.Run(log: false, waitForExit: true, timeout: TimeSpan.FromSeconds(5));
        var outputPaths = result.GetOutput().ToList();

        path = outputPaths.FirstOrDefault(Path.HasExtension) ?? path;

        return path;
    }
}
