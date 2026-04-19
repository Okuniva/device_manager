using System.Text;
using System.Text.Json;

namespace EmulatorManager.Logging;

/// <summary>
/// Pushes log entries to Grafana Loki via the HTTP push API.
/// Batches entries by time or count for efficiency.
/// Gracefully degrades: drops entries if Loki is unreachable (never throws to caller).
/// </summary>
public sealed class LokiSink : IAsyncLogSink
{
    private readonly HttpClient _http;
    private readonly string _pushUrl;
    private readonly Dictionary<string, string> _staticLabels;
    private readonly List<LogEntry> _batch = new();
    private readonly int _batchSize;
    private readonly TimeSpan _flushInterval;
    private DateTime _lastFlush = DateTime.UtcNow;
    private bool _disposed;

    public LokiSink(string lokiBaseUrl, Dictionary<string, string>? extraLabels = null,
        int batchSize = 100, TimeSpan? flushInterval = null)
        : this(new HttpClient { Timeout = TimeSpan.FromSeconds(10) }, lokiBaseUrl, extraLabels, batchSize, flushInterval)
    { }

    internal LokiSink(HttpClient httpClient, string lokiBaseUrl, Dictionary<string, string>? extraLabels = null,
        int batchSize = 100, TimeSpan? flushInterval = null)
    {
        _pushUrl = lokiBaseUrl.TrimEnd('/') + "/loki/api/v1/push";
        _batchSize = batchSize;
        _flushInterval = flushInterval ?? TimeSpan.FromSeconds(5);
        _http = httpClient;

        _staticLabels = new Dictionary<string, string>
        {
            ["app"] = "emulator_manager",
            ["host"] = Environment.MachineName
        };
        if (extraLabels != null)
            foreach (var kv in extraLabels)
                _staticLabels[kv.Key] = kv.Value;
    }

    public async ValueTask WriteAsync(LogEntry entry, CancellationToken ct = default)
    {
        _batch.Add(entry);

        var timeSinceFlush = DateTime.UtcNow - _lastFlush;
        if (_batch.Count >= _batchSize || timeSinceFlush >= _flushInterval)
            await FlushAsync(ct);
    }

    public async ValueTask FlushAsync(CancellationToken ct = default)
    {
        if (_batch.Count == 0) return;

        var entries = new List<LogEntry>(_batch);
        _batch.Clear();
        _lastFlush = DateTime.UtcNow;

        try
        {
            var json = SerializePayload(entries);
            using var content = new StringContent(json, Encoding.UTF8, "application/json");
            using var response = await _http.PostAsync(_pushUrl, content, ct);
        }
        catch
        {
            // Graceful degradation: network failures are silently dropped.
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try
        {
            if (_batch.Count > 0)
            {
                var json = SerializePayload(_batch);
                using var content = new StringContent(json, Encoding.UTF8, "application/json");
                _http.PostAsync(_pushUrl, content).GetAwaiter().GetResult();
            }
        }
        catch { }

        _http.Dispose();
    }

    private string SerializePayload(List<LogEntry> entries)
    {
        var payload = BuildPayload(entries);
        return JsonSerializer.Serialize(payload);
    }

    private object BuildPayload(List<LogEntry> entries)
    {
        var streams = entries
            .GroupBy(e => e.Source ?? "app")
            .Select(g =>
            {
                var labels = new Dictionary<string, string>(_staticLabels)
                {
                    ["source"] = g.Key,
                    ["level"] = g.First().Level.ToLowerInvariant()
                };

                var values = g.Select(e => new[]
                {
                    ToUnixNano(e.Timestamp),
                    e.Message
                }).ToList();

                return new
                {
                    stream = labels,
                    values
                };
            })
            .ToList();

        return new { streams };
    }

    private static string ToUnixNano(DateTime dt)
    {
        var utc = dt.Kind == DateTimeKind.Utc ? dt : dt.ToUniversalTime();
        var nanos = (long)((utc - DateTime.UnixEpoch).TotalMilliseconds * 1_000_000);
        return nanos.ToString();
    }
}
