using System.Threading.Channels;
using EmulatorManager.Logging;

namespace EmulatorManager.Services;

public static class LogSources
{
    public const string Global = "global";
}

/// <summary>
/// Pure in-memory log store. No file I/O, no UI dependencies, no ObservableCollection.
/// Callers write via LogInfo/LogError/LogWarning/PushContext.
/// Subscribers (LogPanelViewModel) react to EntryAdded/SourceAdded/Cleared.
/// Synchronous sinks (file) are called inline; async sinks (Loki) are fed via a background channel.
/// </summary>
public class LogStore
{
    private static LogStore? _instance;
    public static LogStore Instance => _instance
        ?? throw new InvalidOperationException("LogStore not yet created");

    private readonly Lock _lock = new();

    // Sinks are added at startup before any logging, so no concurrent mutation after init.
    private readonly List<ILogSink> _sinks = new();
    private readonly List<IAsyncLogSink> _asyncSinks = new();
    private Channel<LogEntry>? _asyncChannel;
    private CancellationTokenSource? _asyncCts;

    /// <summary>
    /// Register a synchronous sink (e.g. LogFileWriter).
    /// Call during app startup only, before logging begins.
    /// </summary>
    public void AddSink(ILogSink sink) => _sinks.Add(sink);

    /// <summary>
    /// Register an async sink (e.g. LokiSink). Starts a background consumer
    /// on first call. Call during app startup only.
    /// </summary>
    public void AddAsyncSink(IAsyncLogSink sink)
    {
        _asyncSinks.Add(sink);
        EnsureAsyncConsumer();
    }

    private void EnsureAsyncConsumer()
    {
        if (_asyncChannel != null) return;
        _asyncChannel = Channel.CreateBounded<LogEntry>(new BoundedChannelOptions(10_000)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });
        _asyncCts = new CancellationTokenSource();
        _ = Task.Run(() => ConsumeAsync(_asyncCts.Token));
    }

    private async Task ConsumeAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var entry in _asyncChannel!.Reader.ReadAllAsync(ct))
            {
                foreach (var sink in _asyncSinks)
                {
                    try { await sink.WriteAsync(entry, ct); }
                    catch { /* never crash the consumer */ }
                }
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            // Flush all async sinks on shutdown
            foreach (var sink in _asyncSinks)
            {
                try { await sink.FlushAsync(); }
                catch { }
            }
        }
    }

    /// <summary>Stops the async consumer and disposes all sinks.</summary>
    public void Shutdown()
    {
        _asyncChannel?.Writer.TryComplete();
        _asyncCts?.Cancel();

        foreach (var sink in _sinks)
            if (sink is IDisposable d) d.Dispose();
        foreach (var sink in _asyncSinks)
            sink.Dispose();
    }

    /// <summary>Per-source plain lists. Source=null entries never appear here (file-only).</summary>
    public Dictionary<string, List<string>> SourceLogs { get; } = new();

    // Maps raw source key (e.g. "emulator-5554") → friendly label (e.g. "Resizable").
    private readonly Dictionary<string, string> _sourceDisplayNames = new();

    /// <summary>Register or update a friendly display name for a log source key.</summary>
    public void RegisterSourceName(string source, string displayName)
    {
        lock (_lock) _sourceDisplayNames[source] = displayName;
    }

    /// <summary>Remove the display name registration (call when a device disconnects).</summary>
    public void UnregisterSourceName(string source)
    {
        lock (_lock) _sourceDisplayNames.Remove(source);
    }

    /// <summary>
    /// Returns the registered friendly name for <paramref name="source"/>,
    /// or the raw key if none is registered.
    /// </summary>
    public string GetDisplayName(string source)
    {
        lock (_lock) return _sourceDisplayNames.TryGetValue(source, out var name) ? name : source;
    }

    /// <summary>Fired on the caller's thread when a new entry is added to any source.</summary>
    public event Action<string, string>? EntryAdded;

    /// <summary>Fired on the caller's thread when a batch of entries is added to a source.</summary>
    public event Action<string, IReadOnlyList<string>>? EntriesAdded;

    /// <summary>Fired on the caller's thread when a new source key is first created.</summary>
    public event Action<string>? SourceAdded;

    /// <summary>Fired on the caller's thread when Clear() is called.</summary>
    public event Action? Cleared;

    // AsyncLocal flows through ExecutionContext across await continuations.
    private static readonly AsyncLocal<int> ContextDepth = new();

    public LogStore()
    {
        _instance = this;
        // Pre-register Global so its chip is always visible before any log arrives.
        SourceLogs[LogSources.Global] = new();
    }

    /// <summary>
    /// Logs a context header, indents all messages written inside the returned scope,
    /// and logs elapsed time on dispose.
    /// </summary>
    public IDisposable PushContext(string message, string? source = null)
    {
        LogInfo(message, source);
        var startTime = DateTime.Now;
        ContextDepth.Value++;

        return new ActionDisposable(() =>
        {
            var elapsed = DateTime.Now - startTime;
            ContextDepth.Value--;
            LogInfo($"Finished in {elapsed.TotalSeconds:F2}s | {message}", source);
        });
    }

    public void LogInfo(string message, string? source = null)
    {
        var ts = DateTime.Now;
        var padded = Pad(message);
        AppendLog($"[{ts:HH:mm:ss}] {padded}", source, "INFO", padded, ts);
    }

    public void LogInfoBatch(IReadOnlyList<string> messages, string? source = null)
    {
        var ts = DateTime.Now;
        var tsStr = ts.ToString("HH:mm:ss");
        var formatted = new List<string>(messages.Count);
        var padded = new List<string>(messages.Count);
        foreach (var m in messages)
        {
            var p = Pad(m);
            padded.Add(p);
            formatted.Add($"[{tsStr}] {p}");
        }
        AppendLogs(formatted, padded, source, ts);
    }

    public void LogError(string message, string? source = null)
    {
        var ts = DateTime.Now;
        var padded = Pad(message);
        AppendLog($"[{ts:HH:mm:ss}] ERROR: {padded}", source, "ERROR", padded, ts);
    }

    public void LogWarning(string message, string? source = null)
    {
        var ts = DateTime.Now;
        var padded = Pad(message);
        AppendLog($"[{ts:HH:mm:ss}] WARNING: {padded}", source, "WARNING", padded, ts);
    }

    public void Clear()
    {
        lock (_lock)
        {
            foreach (var list in SourceLogs.Values)
                list.Clear();
        }
        Cleared?.Invoke();
    }

    private void AppendLog(string formatted, string? source, string level, string message, DateTime timestamp)
    {
        bool sourceIsNew = false;
        lock (_lock)
        {
            if (source != null)
            {
                if (!SourceLogs.TryGetValue(source, out var list))
                {
                    list = new List<string>();
                    SourceLogs[source] = list;
                    sourceIsNew = true;
                }
                list.Add(formatted);
            }
        }

        // Fire events outside lock to avoid deadlocks
        EntryAdded?.Invoke(source ?? string.Empty, formatted);
        if (sourceIsNew) SourceAdded?.Invoke(source!);

        if (_sinks.Count > 0 || _asyncSinks.Count > 0)
        {
            var entry = new LogEntry
            {
                Level = level,
                Source = source,
                Message = message,
                FormattedLine = formatted,
                Timestamp = timestamp
            };
            foreach (var sink in _sinks)
                sink.Write(in entry);
            _asyncChannel?.Writer.TryWrite(entry);
        }
    }

    private void AppendLogs(IReadOnlyList<string> formatted, IReadOnlyList<string> messages, string? source, DateTime timestamp)
    {
        var sourceKey = source ?? string.Empty;

        if (source == null)
        {
            // source=null entries are app-internal only (no UI display)
            foreach (var line in formatted)
                EntryAdded?.Invoke(sourceKey, line);
        }
        else
        {
            bool sourceIsNew = false;
            lock (_lock)
            {
                if (!SourceLogs.TryGetValue(source, out var list))
                {
                    list = new List<string>();
                    SourceLogs[source] = list;
                    sourceIsNew = true;
                }
                list.AddRange(formatted);
            }

            // Fire events outside lock to avoid deadlocks
            if (sourceIsNew) SourceAdded?.Invoke(source);
            EntriesAdded?.Invoke(source, formatted);
        }

        if (_sinks.Count > 0 || _asyncSinks.Count > 0)
        {
            for (int i = 0; i < formatted.Count; i++)
            {
                var entry = new LogEntry
                {
                    Level = "INFO",
                    Source = source,
                    Message = messages[i],
                    FormattedLine = formatted[i],
                    Timestamp = timestamp
                };
                foreach (var sink in _sinks)
                    sink.Write(in entry);
                _asyncChannel?.Writer.TryWrite(entry);
            }
        }
    }

    private static string Pad(string message)
    {
        var depth = ContextDepth.Value;
        if (depth <= 0) return message;
        var pad = new string(' ', depth * 4);
        return pad + message.Replace("\n", $"\n{pad}");
    }

    private sealed class ActionDisposable(Action action) : IDisposable
    {
        public void Dispose() => action();
    }
}
