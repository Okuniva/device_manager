using EmulatorManager.Logging;
using FluentAssertions;

namespace EmulatorManager.Tests;

public class LogFileWriterTests : IDisposable
{
    private readonly string _logDir;

    public LogFileWriterTests()
    {
        _logDir = Path.Combine(Path.GetTempPath(), $"LogFileWriterTests_{Guid.NewGuid()}");
    }

    public void Dispose()
    {
        try { Directory.Delete(_logDir, recursive: true); } catch { }
    }

    private static LogEntry MakeEntry(string level = "INFO", string? source = "global",
        string message = "test message", string? formattedLine = null, DateTime? ts = null)
    {
        var timestamp = ts ?? new DateTime(2026, 3, 14, 10, 0, 0);
        return new LogEntry
        {
            Level = level,
            Source = source,
            Message = message,
            FormattedLine = formattedLine ?? $"[{timestamp:HH:mm:ss}] {message}",
            Timestamp = timestamp
        };
    }

    [Fact]
    public void Constructor_CreatesLogDirectory()
    {
        using var writer = new LogFileWriter(_logDir);

        Directory.Exists(_logDir).Should().BeTrue();
    }

    [Fact]
    public void Write_CreatesLogFileForToday()
    {
        using var writer = new LogFileWriter(_logDir);

        writer.Write(MakeEntry());

        var today = DateOnly.FromDateTime(DateTime.Now);
        var expectedFile = Path.Combine(_logDir, $"app_{today:yyyy-MM-dd}.log");
        File.Exists(expectedFile).Should().BeTrue();
    }

    [Fact]
    public void Write_FileContainsFormattedLine()
    {
        using var writer = new LogFileWriter(_logDir);
        var entry = MakeEntry(formattedLine: "[10:00:00] hello world");

        writer.Write(entry);

        var content = File.ReadAllText(writer.CurrentFilePath);
        content.Should().Contain("[10:00:00] hello world");
    }

    [Fact]
    public void Write_FileContainsSourceLabel()
    {
        using var writer = new LogFileWriter(_logDir);
        var entry = MakeEntry(source: "emulator-5554");

        writer.Write(entry);

        var content = File.ReadAllText(writer.CurrentFilePath);
        content.Should().Contain("emulator-5554");
    }

    [Fact]
    public void Write_NullSource_UsesAppLabel()
    {
        using var writer = new LogFileWriter(_logDir);
        var entry = MakeEntry(source: null);

        writer.Write(entry);

        var content = File.ReadAllText(writer.CurrentFilePath);
        content.Should().Contain("[app");
    }

    [Fact]
    public void Write_AppendsToPreviousContent()
    {
        using var writer = new LogFileWriter(_logDir);

        writer.Write(MakeEntry(message: "first"));
        writer.Write(MakeEntry(message: "second"));

        var lines = File.ReadAllLines(writer.CurrentFilePath);
        lines.Should().HaveCount(2);
        lines[0].Should().Contain("first");
        lines[1].Should().Contain("second");
    }

    [Fact]
    public void Write_IsThreadSafe()
    {
        using var writer = new LogFileWriter(_logDir);
        const int count = 100;

        Parallel.For(0, count, i =>
            writer.Write(MakeEntry(message: $"line {i}")));

        var lines = File.ReadAllLines(writer.CurrentFilePath);
        lines.Should().HaveCount(count);
    }

    [Fact]
    public void Write_AfterDispose_ThrowsObjectDisposedException()
    {
        var writer = new LogFileWriter(_logDir);
        writer.Dispose();

        var act = () => writer.Write(MakeEntry());

        act.Should().Throw<ObjectDisposedException>();
    }

    [Fact]
    public void Constructor_PrunesFilesOlderThanRetainDays()
    {
        // Create a stale file
        Directory.CreateDirectory(_logDir);
        var staleFile = Path.Combine(_logDir, "app_2020-01-01.log");
        File.WriteAllText(staleFile, "old");
        File.SetLastWriteTime(staleFile, DateTime.Now.AddDays(-30));

        using var writer = new LogFileWriter(_logDir, retainDays: 7);

        File.Exists(staleFile).Should().BeFalse("old log should be pruned on startup");
    }

    [Fact]
    public void Constructor_KeepsFilesWithinRetainDays()
    {
        Directory.CreateDirectory(_logDir);
        var recentFile = Path.Combine(_logDir, "app_recent.log");
        File.WriteAllText(recentFile, "recent");
        File.SetLastWriteTime(recentFile, DateTime.Now.AddDays(-3));

        using var writer = new LogFileWriter(_logDir, retainDays: 7);

        File.Exists(recentFile).Should().BeTrue("recent log should not be pruned");
    }
}
