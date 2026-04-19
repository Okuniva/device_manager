namespace EmulatorManager.Logging;

/// <summary>
/// Implemented by anything that consumes log entries produced by LogStore.
/// Current implementation: LogFileWriter (rolling file).
/// Future: SeqSink, GrafanaLokiSink, etc.
/// </summary>
public interface ILogSink
{
    /// <summary>
    /// Called synchronously on the logging thread. Implementations must be thread-safe.
    /// </summary>
    void Write(in LogEntry entry);

    /// <summary>Flush pending writes to the underlying medium.</summary>
    void Flush();
}
