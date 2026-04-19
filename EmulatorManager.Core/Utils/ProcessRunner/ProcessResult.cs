using System.Text;

namespace EmulatorManager.Utils.ProcessRunner;

/// <summary>
/// Represents the result of a process execution
/// </summary>
public class ProcessResult
{
    private readonly ProcessOutput[] _outputItems;
    private StringBuilder? _outputBuilder;
    private string? _outputString;

    public ProcessResult(
        ProcessOutput[]? output,
        int exitCode,
        long elapsed)
    {
        _outputItems = output ?? [];
        ExitCode = exitCode;
        Elapsed = TimeSpan.FromMilliseconds(elapsed);
    }

    /// <summary>
    /// Combined output from stdout and stderr
    /// </summary>
    public string Output =>
        _outputString ??= GetOutputBuilder().ToString().Trim();

    /// <summary>
    /// Process exit code
    /// </summary>
    public int ExitCode { get; }

    /// <summary>
    /// True if exit code is 0
    /// </summary>
    public bool IsSuccess => ExitCode == 0;

    /// <summary>
    /// Time elapsed during process execution
    /// </summary>
    public TimeSpan Elapsed { get; }

    /// <summary>
    /// Number of output lines
    /// </summary>
    public int OutputCount => _outputItems.Length;

    /// <summary>
    /// Get only stdout lines
    /// </summary>
    public IEnumerable<string> GetOutput()
    {
        foreach (var item in _outputItems)
            if (!item.IsError)
                yield return item.Data;
    }

    /// <summary>
    /// Get only stderr lines
    /// </summary>
    public IEnumerable<string> GetErrorOutput()
    {
        foreach (var item in _outputItems)
            if (item.IsError)
                yield return item.Data;
    }

    public override string ToString() =>
        $"Completed with exit code '{ExitCode}' in {Elapsed.TotalSeconds:F2}s.";

    private StringBuilder GetOutputBuilder()
    {
        if (_outputBuilder != null)
            return _outputBuilder;

        var builder = new StringBuilder();
        foreach (var processOutput in _outputItems)
            if (processOutput != null)
                builder.AppendLine(processOutput.Data);

        _outputBuilder = builder;
        return _outputBuilder;
    }
}
