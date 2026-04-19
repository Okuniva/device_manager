using System.Text;

namespace EmulatorManager.Logging;

/// <summary>
/// Writes log entries to a rolling daily file under <c>logDirectory/app_YYYY-MM-DD.log</c>.
/// Mirrors the UI panel format: source label + the pre-formatted LogStore line.
/// AutoFlush = true so no data is lost on crash.
/// </summary>
public sealed class LogFileWriter : ILogSink, IDisposable
{
    private readonly string _logDirectory;
    private readonly int _retainDays;
    private readonly Lock _lock = new();

    private StreamWriter? _writer;
    private string _currentFilePath = string.Empty;
    private DateOnly _currentDate;
    private bool _disposed;

    public LogFileWriter(string logDirectory, int retainDays = 7)
    {
        _logDirectory = logDirectory;
        _retainDays = retainDays;
        Directory.CreateDirectory(logDirectory);
        PruneOldLogs();
    }

    /// <summary>Path of the log file currently being written to.</summary>
    public string CurrentFilePath
    {
        get { lock (_lock) return _currentFilePath; }
    }

    public void Write(in LogEntry entry)
    {
        // Capture value-type fields before entering lock (avoids ref issues).
        var line = FormatLine(entry.Source, entry.FormattedLine);
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            EnsureFileForToday();
            _writer!.WriteLine(line);
        }
    }

    public void Flush()
    {
        lock (_lock) _writer?.Flush();
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _writer?.Dispose();
            _writer = null;
        }
    }

    // ── private ──────────────────────────────────────────────────────────────

    private static string FormatLine(string? source, string formattedLine)
    {
        // Produce: "[global         ] [14:23:45] message"
        // Fixed-width source column keeps columns aligned in the log file.
        var label = source ?? "app";
        return $"[{label,-15}] {formattedLine}";
    }

    private void EnsureFileForToday()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        if (_writer != null && today == _currentDate) return;

        _writer?.Dispose();
        _currentDate = today;
        _currentFilePath = Path.Combine(_logDirectory, $"app_{today:yyyy-MM-dd}.log");
        _writer = new StreamWriter(_currentFilePath, append: true, Encoding.UTF8)
        {
            AutoFlush = true
        };
    }

    private void PruneOldLogs()
    {
        try
        {
            var cutoff = DateTime.Now.AddDays(-_retainDays);
            foreach (var file in Directory.GetFiles(_logDirectory, "app_*.log"))
                if (File.GetLastWriteTime(file) < cutoff)
                    File.Delete(file);
        }
        catch { /* best-effort; never crash on cleanup */ }
    }
}
