namespace EmulatorManager.Logging;

/// <summary>
/// Carries all information about a single log event.
/// FormattedLine mirrors what the UI panel shows; Message + Level + Timestamp are for
/// structured sinks (Seq, Grafana Loki, etc.) that need unprocessed data.
/// </summary>
public readonly struct LogEntry
{
    /// <summary>"INFO", "WARNING", or "ERROR".</summary>
    public required string Level { get; init; }

    /// <summary>Device ID, "global", or null for app-internal entries.</summary>
    public string? Source { get; init; }

    /// <summary>Message with context indentation applied, but no timestamp or level prefix.</summary>
    public required string Message { get; init; }

    /// <summary>Fully formatted line as shown in the UI: "[HH:mm:ss] [LEVEL: ]message".</summary>
    public required string FormattedLine { get; init; }

    public required DateTime Timestamp { get; init; }
}
