namespace EmulatorManager.Logging;

/// <summary>
/// Async sink for network-based log destinations (Loki, Seq, etc.).
/// Entries are delivered via a background channel consumer — implementations
/// do NOT need to be thread-safe; only one consumer calls WriteAsync at a time.
/// </summary>
public interface IAsyncLogSink : IDisposable
{
    ValueTask WriteAsync(LogEntry entry, CancellationToken ct = default);
    ValueTask FlushAsync(CancellationToken ct = default);
}
