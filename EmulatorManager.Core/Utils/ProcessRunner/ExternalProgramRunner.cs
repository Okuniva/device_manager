using System.Diagnostics;
using System.Runtime.InteropServices;
using EmulatorManager.Services;

namespace EmulatorManager.Utils.ProcessRunner;

/// <summary>
/// Runner for external programs with comprehensive process management
/// </summary>
public static class ExternalProgramRunner
{
    private static TimeSpan DefaultTimeout => TimeSpan.FromMinutes(5);

    /// <summary>
    /// Run an external command
    /// </summary>
    public static ProcessResult Run(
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
        var result = RunProcess(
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

    /// <summary>
    /// Run an external command with stdin input
    /// </summary>
    public static ProcessResult RunWithInput(
        string input,
        string path,
        string? arguments = null,
        bool collectOutput = true,
        Func<ProcessOutput, bool>? handleOutput = null,
        bool assert = true,
        string message = "Starting process",
        string? logSource = LogSources.Global)
    {
        var result = RunProcess(FindCommand(path), message, arguments, input, handleOutput, collectOutput: collectOutput, logSource: logSource);

        if (assert && !result.IsSuccess)
            throw new ProcessResultException(
                result,
                $"Failed to execute: {path} {arguments} - exit code: {result.ExitCode}\n{result.Output}",
                result.ExitCode);

        LogStore.Instance.LogInfo(message + result, logSource);
        LogStore.Instance.LogInfo(result.Output, logSource);

        return result;
    }

    /// <summary>
    /// Start a process fully detached from the parent app so it keeps running after the app closes.
    /// Mirrors <see cref="RunProcess"/> (path resolution, Windows handling, logging, PSI construction)
    /// but intentionally bypasses <see cref="ProcessExtensions.Run"/> — that extension always sets
    /// UseShellExecute=false and redirects stdio, which makes the process a tracked child of this app.
    ///
    /// macOS/Linux — nohup + stdin redirect keeps the child alive after this app exits.
    ///               stderr is written to a temp file so failures are diagnosable.
    /// Windows     — UseShellExecute=true creates an independent process without a parent handle.
    /// </summary>
    public static void RunDetached(
        string path,
        string? arguments = null,
        string? workingDirectory = null,
        string message = "Starting detached process",
        string? logSource = LogSources.Global)
    {
        var fullPath = FindCommand(path);

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            fullPath = PreparePathForWindowsOS(fullPath);

        LogStore.Instance.LogInfo($"{message} | {fullPath} {arguments}", logSource);

        ProcessStartInfo psi;

        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            psi = new ProcessStartInfo
            {
                FileName = fullPath,
                Arguments = arguments ?? string.Empty,
                UseShellExecute = true,
                CreateNoWindow = true,
            };
        }
        else
        {
            // nohup prevents SIGHUP; </dev/null closes stdin so no pipe is inherited from
            // this app; stderr goes to a temp log so errors are visible for debugging.
            var logFile = Path.Combine(Path.GetTempPath(), $"detached_{Path.GetFileName(fullPath)}_{DateTime.Now:yyyyMMdd_HHmmss}.log");
            var shellCmd = $"nohup \"{fullPath}\" {arguments} </dev/null >\"{logFile}\" 2>&1 &";

            LogStore.Instance.LogInfo($"Shell cmd: {shellCmd}", logSource);
            LogStore.Instance.LogInfo($"Output log: {logFile}", logSource);

            // Use ArgumentList so each element is a discrete OS-level argv — no shell
            // splitting or quoting interpretation, which avoids the single-quote parsing
            // bug that occurs when using the Arguments string property on Unix.
            psi = new ProcessStartInfo
            {
                FileName = "/bin/sh",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            psi.ArgumentList.Add("-c");
            psi.ArgumentList.Add(shellCmd);
        }

        if (workingDirectory != null)
            psi.WorkingDirectory = workingDirectory;

        using var process = new Process { StartInfo = psi };
        process.Start();

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            var stdout = process.StandardOutput.ReadToEnd();
            var stderr = process.StandardError.ReadToEnd();
            process.WaitForExit(5000);

            LogStore.Instance.LogInfo($"Shell exited with code {process.ExitCode}", logSource);

            if (!string.IsNullOrWhiteSpace(stdout))
                LogStore.Instance.LogInfo($"Shell stdout: {stdout.Trim()}", logSource);

            if (!string.IsNullOrWhiteSpace(stderr))
                LogStore.Instance.LogError($"Shell stderr: {stderr.Trim()}", logSource);

            if (process.ExitCode != 0)
                LogStore.Instance.LogError($"Shell exited {process.ExitCode} — detached process may not have started", logSource);
        }
    }

    /// <summary>
    /// Find command executable, handling different OS path conventions
    /// </summary>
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

    /// <summary>
    /// Execute the process with all options
    /// </summary>
    private static ProcessResult RunProcess(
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

        return psi.Run(
            input,
            collectOutput,
            handleOutput,
            waitForExit,
            timeout ?? DefaultTimeout,
            log,
            cancellationToken,
            logSource);
    }

    /// <summary>
    /// Prepare path for Windows OS using 'where' command
    /// </summary>
    private static string PreparePathForWindowsOS(string path)
    {
        var processStartInfo = new ProcessStartInfo
        {
            FileName = "where",
            CreateNoWindow = true,
            Arguments = path,
        };

        var result = processStartInfo.Run(log: false, waitForExit: true, timeout: TimeSpan.FromSeconds(5));
        var outputPaths = result.GetOutput().ToList();

        path = outputPaths.FirstOrDefault(Path.HasExtension) ?? path;

        return path;
    }
}
