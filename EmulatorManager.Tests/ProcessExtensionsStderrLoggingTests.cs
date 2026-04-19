using System.Diagnostics;
using EmulatorManager.Services;
using EmulatorManager.Utils.ProcessRunner;
using FluentAssertions;

namespace EmulatorManager.Tests;

public class ProcessExtensionsStderrLoggingTests
{
    [Fact]
    public void Run_StderrOnlyWithExitZero_LogsStderrAsInfo()
    {
        if (OperatingSystem.IsWindows())
            return;

        var lines = new List<string>();
        var store = new LogStore();
        store.EntryAdded += (_, formatted) => lines.Add(formatted);

        var psi = new ProcessStartInfo
        {
            FileName = "/bin/sh",
            ArgumentList = { "-c", "echo 'stderr-diagnostic-line' >&2" },
        };

        var result = psi.Run(log: true, timeout: TimeSpan.FromSeconds(10), logSource: LogSources.Global);

        result.IsSuccess.Should().BeTrue();
        lines.Should().Contain(l => l.Contains("stderr-diagnostic-line", StringComparison.Ordinal));
        foreach (var l in lines.Where(x => x.Contains("stderr-diagnostic-line", StringComparison.Ordinal)))
            l.Should().NotContain("ERROR:");

        store.Shutdown();
    }

    [Fact]
    public void Run_StderrWithExitNonZero_LogsStderrAsError()
    {
        if (OperatingSystem.IsWindows())
            return;

        var lines = new List<string>();
        var store = new LogStore();
        store.EntryAdded += (_, formatted) => lines.Add(formatted);

        var psi = new ProcessStartInfo
        {
            FileName = "/bin/sh",
            ArgumentList = { "-c", "echo 'stderr-fail-line' >&2; exit 1" },
        };

        var result = psi.Run(log: true, timeout: TimeSpan.FromSeconds(10), logSource: LogSources.Global);

        result.IsSuccess.Should().BeFalse();
        lines.Should().Contain(l =>
            l.Contains("ERROR:", StringComparison.Ordinal) &&
            l.Contains("stderr-fail-line", StringComparison.Ordinal));

        store.Shutdown();
    }
}
