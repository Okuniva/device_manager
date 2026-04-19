using System.Net;
using System.Text.Json;
using EmulatorManager.Logging;
using FluentAssertions;

namespace EmulatorManager.Tests;

public class LokiSinkTests
{
    private sealed class FakeHandler : HttpMessageHandler
    {
        public List<string> RequestBodies { get; } = new();
        public HttpStatusCode StatusCode { get; set; } = HttpStatusCode.NoContent;
        public bool ThrowOnSend { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (ThrowOnSend)
                throw new HttpRequestException("simulated network failure");

            var body = request.Content!.ReadAsStringAsync(ct).GetAwaiter().GetResult();
            RequestBodies.Add(body);
            return Task.FromResult(new HttpResponseMessage(StatusCode));
        }
    }

    private static LogEntry MakeEntry(string level = "INFO", string source = "global",
        string message = "test", DateTime? ts = null)
    {
        var timestamp = ts ?? new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        return new LogEntry
        {
            Level = level,
            Source = source,
            Message = message,
            FormattedLine = $"[{timestamp:HH:mm:ss}] {message}",
            Timestamp = timestamp
        };
    }

    private static LokiSink MakeSink(FakeHandler handler, int batchSize = 100,
        Dictionary<string, string>? extraLabels = null)
        => new(new HttpClient(handler), "http://localhost:3100",
            extraLabels, batchSize, flushInterval: TimeSpan.FromMinutes(1));

    // ── Batching ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task FlushAsync_EmptyBatch_SendsNoRequest()
    {
        var handler = new FakeHandler();
        using var sink = MakeSink(handler);

        await sink.FlushAsync();

        handler.RequestBodies.Should().BeEmpty();
    }

    [Fact]
    public async Task WriteAsync_BelowBatchSize_DoesNotFlush()
    {
        var handler = new FakeHandler();
        using var sink = MakeSink(handler, batchSize: 5);

        await sink.WriteAsync(MakeEntry());
        await sink.WriteAsync(MakeEntry());

        handler.RequestBodies.Should().BeEmpty("flush is triggered at batchSize, not before");
    }

    [Fact]
    public async Task WriteAsync_AtBatchSize_FlushesAutomatically()
    {
        var handler = new FakeHandler();
        using var sink = MakeSink(handler, batchSize: 2);

        await sink.WriteAsync(MakeEntry());
        await sink.WriteAsync(MakeEntry());

        handler.RequestBodies.Should().HaveCount(1);
    }

    [Fact]
    public async Task FlushAsync_AfterFlush_BatchIsCleared_NoSecondRequest()
    {
        var handler = new FakeHandler();
        using var sink = MakeSink(handler);

        await sink.WriteAsync(MakeEntry());
        await sink.FlushAsync();
        await sink.FlushAsync(); // second flush: batch already empty

        handler.RequestBodies.Should().HaveCount(1);
    }

    // ── Payload format ────────────────────────────────────────────────────────

    [Fact]
    public async Task FlushAsync_PayloadHasStreamsArray()
    {
        var handler = new FakeHandler();
        using var sink = MakeSink(handler);

        await sink.WriteAsync(MakeEntry());
        await sink.FlushAsync();

        var doc = JsonDocument.Parse(handler.RequestBodies[0]);
        doc.RootElement.TryGetProperty("streams", out var streams).Should().BeTrue();
        streams.GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task FlushAsync_StreamContainsStaticLabels_AppAndHost()
    {
        var handler = new FakeHandler();
        using var sink = MakeSink(handler);

        await sink.WriteAsync(MakeEntry(source: "dev1"));
        await sink.FlushAsync();

        var stream = JsonDocument.Parse(handler.RequestBodies[0])
            .RootElement.GetProperty("streams")[0].GetProperty("stream");

        stream.GetProperty("app").GetString().Should().Be("emulator_manager");
        stream.GetProperty("host").GetString().Should().Be(Environment.MachineName);
    }

    [Fact]
    public async Task FlushAsync_StreamContainsSourceAndLevelLabels()
    {
        var handler = new FakeHandler();
        using var sink = MakeSink(handler);

        await sink.WriteAsync(MakeEntry(level: "ERROR", source: "emulator-5554"));
        await sink.FlushAsync();

        var stream = JsonDocument.Parse(handler.RequestBodies[0])
            .RootElement.GetProperty("streams")[0].GetProperty("stream");

        stream.GetProperty("source").GetString().Should().Be("emulator-5554");
        stream.GetProperty("level").GetString().Should().Be("error");
    }

    [Fact]
    public async Task FlushAsync_ExtraLabels_AppearedInStream()
    {
        var handler = new FakeHandler();
        using var sink = MakeSink(handler, extraLabels: new() { ["env"] = "ci" });

        await sink.WriteAsync(MakeEntry());
        await sink.FlushAsync();

        var stream = JsonDocument.Parse(handler.RequestBodies[0])
            .RootElement.GetProperty("streams")[0].GetProperty("stream");

        stream.GetProperty("env").GetString().Should().Be("ci");
    }

    [Fact]
    public async Task FlushAsync_ValuesContainMessageAndTimestamp()
    {
        var handler = new FakeHandler();
        using var sink = MakeSink(handler);
        var ts = new DateTime(2026, 1, 1, 0, 0, 1, DateTimeKind.Utc);

        await sink.WriteAsync(MakeEntry(message: "hello loki", ts: ts));
        await sink.FlushAsync();

        var values = JsonDocument.Parse(handler.RequestBodies[0])
            .RootElement.GetProperty("streams")[0].GetProperty("values");

        var pair = values[0];
        pair[1].GetString().Should().Be("hello loki");

        // Timestamp: 2026-01-01T00:00:01Z = 1735689601000ms * 1_000_000 ns
        var expectedNano = (long)((ts - DateTime.UnixEpoch).TotalMilliseconds * 1_000_000);
        pair[0].GetString().Should().Be(expectedNano.ToString());
    }

    [Fact]
    public async Task FlushAsync_GroupsBySource_OneStreamPerSource()
    {
        var handler = new FakeHandler();
        using var sink = MakeSink(handler);

        await sink.WriteAsync(MakeEntry(source: "dev1", message: "a"));
        await sink.WriteAsync(MakeEntry(source: "dev2", message: "b"));
        await sink.WriteAsync(MakeEntry(source: "dev1", message: "c"));
        await sink.FlushAsync();

        var streams = JsonDocument.Parse(handler.RequestBodies[0])
            .RootElement.GetProperty("streams");

        streams.GetArrayLength().Should().Be(2);
    }

    [Fact]
    public async Task FlushAsync_NullSource_UsesAppAsStreamKey()
    {
        var handler = new FakeHandler();
        using var sink = MakeSink(handler);

        await sink.WriteAsync(MakeEntry(source: null!));
        await sink.FlushAsync();

        var stream = JsonDocument.Parse(handler.RequestBodies[0])
            .RootElement.GetProperty("streams")[0].GetProperty("stream");

        stream.GetProperty("source").GetString().Should().Be("app");
    }

    // ── Resilience ────────────────────────────────────────────────────────────

    [Fact]
    public async Task FlushAsync_NetworkFailure_DoesNotThrow()
    {
        var handler = new FakeHandler { ThrowOnSend = true };
        using var sink = MakeSink(handler);

        await sink.WriteAsync(MakeEntry());
        var act = async () => await sink.FlushAsync();

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task FlushAsync_Non2xxResponse_DoesNotThrow()
    {
        var handler = new FakeHandler { StatusCode = HttpStatusCode.InternalServerError };
        using var sink = MakeSink(handler);

        await sink.WriteAsync(MakeEntry());
        var act = async () => await sink.FlushAsync();

        await act.Should().NotThrowAsync();
    }

    // ── Dispose ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Dispose_FlushesRemainingEntries()
    {
        var handler = new FakeHandler();
        var sink = MakeSink(handler);

        await sink.WriteAsync(MakeEntry(message: "unsent"));
        sink.Dispose();

        handler.RequestBodies.Should().HaveCount(1);
        handler.RequestBodies[0].Should().Contain("unsent");
    }

    [Fact]
    public void Dispose_CalledTwice_DoesNotThrow()
    {
        var handler = new FakeHandler();
        var sink = MakeSink(handler);

        sink.Dispose();
        var act = sink.Dispose;

        act.Should().NotThrow();
    }
}
