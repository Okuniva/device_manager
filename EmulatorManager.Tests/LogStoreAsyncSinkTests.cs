using EmulatorManager.Logging;
using EmulatorManager.Services;  // LogStore lives in EmulatorManager.Core/Services
using FluentAssertions;
using Moq;

namespace EmulatorManager.Tests;

public class LogStoreAsyncSinkTests
{
    // Waits for a TCS to complete within 2s; fails the test clearly on timeout.
    private static Task Await(TaskCompletionSource tcs, string because = "")
        => tcs.Task.WaitAsync(TimeSpan.FromSeconds(2))
            .ContinueWith(t =>
            {
                if (t.IsFaulted) throw new TimeoutException(
                    $"Async sink signal not received within 2s. {because}");
            });

    [Fact]
    public async Task AddAsyncSink_LogInfo_DeliveredWithCorrectLevelAndMessage()
    {
        var delivered = new TaskCompletionSource();
        LogEntry? received = null;

        var sink = new Mock<IAsyncLogSink>();
        sink.Setup(s => s.WriteAsync(It.IsAny<LogEntry>(), It.IsAny<CancellationToken>()))
            .Callback<LogEntry, CancellationToken>((e, _) => { received = e; delivered.TrySetResult(); })
            .Returns(ValueTask.CompletedTask);

        var store = new LogStore();
        store.AddAsyncSink(sink.Object);

        store.LogInfo("hello", "global");
        await Await(delivered, "LogInfo entry should reach async sink");

        received!.Value.Message.Should().Be("hello");
        received!.Value.Level.Should().Be("INFO");
        received!.Value.Source.Should().Be("global");

        store.Shutdown();
    }

    [Fact]
    public async Task AddAsyncSink_LogError_LevelIsError()
    {
        var delivered = new TaskCompletionSource();
        LogEntry? received = null;

        var sink = new Mock<IAsyncLogSink>();
        sink.Setup(s => s.WriteAsync(It.IsAny<LogEntry>(), It.IsAny<CancellationToken>()))
            .Callback<LogEntry, CancellationToken>((e, _) => { received = e; delivered.TrySetResult(); })
            .Returns(ValueTask.CompletedTask);

        var store = new LogStore();
        store.AddAsyncSink(sink.Object);

        store.LogError("boom", "global");
        await Await(delivered);

        received!.Value.Level.Should().Be("ERROR");

        store.Shutdown();
    }

    [Fact]
    public async Task AddAsyncSink_LogWarning_LevelIsWarning()
    {
        var delivered = new TaskCompletionSource();
        LogEntry? received = null;

        var sink = new Mock<IAsyncLogSink>();
        sink.Setup(s => s.WriteAsync(It.IsAny<LogEntry>(), It.IsAny<CancellationToken>()))
            .Callback<LogEntry, CancellationToken>((e, _) => { received = e; delivered.TrySetResult(); })
            .Returns(ValueTask.CompletedTask);

        var store = new LogStore();
        store.AddAsyncSink(sink.Object);

        store.LogWarning("watch out", "global");
        await Await(delivered);

        received!.Value.Level.Should().Be("WARNING");

        store.Shutdown();
    }

    [Fact]
    public async Task AddAsyncSink_MultipleSinks_AllReceiveEntry()
    {
        var delivered1 = new TaskCompletionSource();
        var delivered2 = new TaskCompletionSource();

        var sink1 = new Mock<IAsyncLogSink>();
        sink1.Setup(s => s.WriteAsync(It.IsAny<LogEntry>(), It.IsAny<CancellationToken>()))
            .Callback(() => delivered1.TrySetResult())
            .Returns(ValueTask.CompletedTask);

        var sink2 = new Mock<IAsyncLogSink>();
        sink2.Setup(s => s.WriteAsync(It.IsAny<LogEntry>(), It.IsAny<CancellationToken>()))
            .Callback(() => delivered2.TrySetResult())
            .Returns(ValueTask.CompletedTask);

        var store = new LogStore();
        store.AddAsyncSink(sink1.Object);
        store.AddAsyncSink(sink2.Object);

        store.LogInfo("broadcast", "global");
        await Task.WhenAll(Await(delivered1), Await(delivered2));

        store.Shutdown();
    }

    [Fact]
    public async Task Shutdown_FlushesAsyncSinks()
    {
        var flushed = new TaskCompletionSource();

        var sink = new Mock<IAsyncLogSink>();
        sink.Setup(s => s.FlushAsync(It.IsAny<CancellationToken>()))
            .Callback(() => flushed.TrySetResult())
            .Returns(ValueTask.CompletedTask);

        var store = new LogStore();
        store.AddAsyncSink(sink.Object);

        store.Shutdown();
        await Await(flushed, "FlushAsync should be called on Shutdown");

        sink.Verify(s => s.FlushAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AsyncSink_ThrowsOnFirstWrite_ConsumerContinues_SecondEntryDelivered()
    {
        var secondDelivered = new TaskCompletionSource();
        var callCount = 0;

        var sink = new Mock<IAsyncLogSink>();
        sink.Setup(s => s.WriteAsync(It.IsAny<LogEntry>(), It.IsAny<CancellationToken>()))
            .Returns<LogEntry, CancellationToken>((_, _) =>
            {
                if (++callCount == 1)
                    throw new Exception("first write fails");
                secondDelivered.TrySetResult();
                return ValueTask.CompletedTask;
            });

        var store = new LogStore();
        store.AddAsyncSink(sink.Object);

        store.LogInfo("first", "global");
        store.LogInfo("second", "global");

        await Await(secondDelivered, "consumer should continue after sink exception");
        sink.Verify(s => s.WriteAsync(It.IsAny<LogEntry>(), It.IsAny<CancellationToken>()), Times.Exactly(2));

        store.Shutdown();
    }

    [Fact]
    public async Task NoAsyncSink_LogInfo_DoesNotThrow()
    {
        var store = new LogStore();

        var act = () => store.LogInfo("no sink registered", "global");

        act.Should().NotThrow();
        await Task.CompletedTask;
    }
}
