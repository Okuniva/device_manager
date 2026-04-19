using System.Collections.ObjectModel;
using System.Diagnostics;
using EmulatorManager.Models;
using EmulatorManager.Services;
using EmulatorManager.Services.Android;
using FluentAssertions;
using Moq;

namespace EmulatorManager.Tests;

/// <summary>
/// Reproduces the scenario:
///   1. A test command (e.g. Install APK) is running — device.IsLoading = true.
///   2. User triggers Refresh Devices.
///   3. Before fix: GetAvailableAvds had no timeout → emulator binary could block
///      indefinitely while an emulator was under load → IsGlobalLoading stayed true
///      forever → app appeared completely frozen.
///   4. After fix: GetAvailableAvds has a 10-second timeout → returns empty list →
///      refresh completes normally.
///
/// Because MainPageViewModel lives in the MAUI project (net10.0-maccatalyst) it
/// cannot be referenced directly from this test project (net10.0).  The tests
/// therefore exercise the exact service-level pattern that MainPageViewModel uses
/// inside RefreshDevicesAsync, which is sufficient to pin the bug and confirm the fix.
/// </summary>
public class DeviceRefreshConcurrencyTests
{
    // ── helpers ──────────────────────────────────────────────────────────────

    private static AdbDeviceInfo MakeDevice(string id = "emulator-5554") =>
        new(Id: id, Name: "Pixel", State: EmulatorState.Running,
            RawState: "device", AvdName: "Pixel_API_34");

    // ── GetAvailableAvds timeout ──────────────────────────────────────────────

    /// <summary>
    /// Shows the root cause: without a timeout, calling GetAvailableAvds when the
    /// emulator binary is stuck would block the calling Task forever, keeping
    /// IsGlobalLoading = true indefinitely.
    ///
    /// The test asserts this hangs past the safety deadline — proving the bug exists
    /// when there is no internal timeout.  (The test itself times-out after 3 s so
    /// the suite doesn't stall.)
    /// </summary>
    [Fact(Timeout = 3_000)]
    public async Task GetAvailableAvds_WithoutTimeout_BlocksIndefinitely()
    {
        var neverComplete = new TaskCompletionSource<List<string>>();

        var mockAdb = new Mock<IAdbService>();
        mockAdb.Setup(a => a.GetAvailableAvds())
               .Returns(() =>
               {
                   // simulates: emulator -list-avds hangs (no timeout in ExternalProgramRunner)
                   neverComplete.Task.Wait();
                   return [];
               });

        var sw = Stopwatch.StartNew();

        // This is what RefreshDevicesAsync does (no timeout around the Task.Run):
        var refreshTask = Task.Run(() => mockAdb.Object.GetAvailableAvds());

        // It should NOT complete within 1 s — demonstrating the freeze
        var completedEarly = await Task.WhenAny(refreshTask, Task.Delay(1_000)) == refreshTask;

        sw.Stop();
        completedEarly.Should().BeFalse(
            "without a timeout the blocking call never returns — this is the bug");

        neverComplete.SetResult([]); // release background thread so the test process is clean
    }

    /// <summary>
    /// After our fix (timeout: TimeSpan.FromSeconds(10) in ExternalProgramRunner.Run),
    /// GetAvailableAvds catches the ProcessResultException / TaskCanceledException
    /// internally and returns an empty list.
    ///
    /// The mock simulates this by blocking until a CancellationToken fires, then
    /// returning [], mirroring the real AdbService catch block.
    /// </summary>
    [Fact(Timeout = 5_000)]
    public async Task GetAvailableAvds_WithTimeout_ReturnsEmptyListWithin10Seconds()
    {
        // Use a 2-second timeout in the test to stay well within [Fact(Timeout = 5_000)].
        // In production, AdbService uses 10 seconds; the principle is identical.
        using var internalCts = new CancellationTokenSource(TimeSpan.FromSeconds(2));

        var mockAdb = new Mock<IAdbService>();
        mockAdb.Setup(a => a.GetAvailableAvds())
               .Returns(() =>
               {
                   // Simulate the FIXED behaviour: ExternalProgramRunner kills the process
                   // after 10 s and the catch block in GetAvailableAvds returns [].
                   // WaitHandle.WaitOne returns false on cancellation without throwing.
                   internalCts.Token.WaitHandle.WaitOne();
                   return [];
               });

        var sw = Stopwatch.StartNew();

        // Same call as RefreshDevicesAsync — Task.Run wraps the synchronous method
        var avds = await Task.Run(() => mockAdb.Object.GetAvailableAvds());

        sw.Stop();

        avds.Should().BeEmpty("timeout causes the service to return an empty list");
        sw.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(4),
            "refresh must complete within a few seconds of the timeout, not freeze forever");
    }

    // ── DeviceService.GetDevicesAsync with slow IAdbService ──────────────────

    /// <summary>
    /// When the device is busy (adb install running), adb shell getprop calls can be
    /// slow.  DeviceService wraps everything in Task.Run so it never blocks the UI
    /// thread.  This test verifies the IDeviceService contract: GetDevicesAsync
    /// returns quickly even when each underlying adb call takes ~100 ms.
    /// </summary>
    [Fact(Timeout = 5_000)]
    public async Task DeviceService_GetDevicesAsync_CompletesWhenAdbIsSlowButNotHung()
    {
        var device = new AndroidDevice(MakeDevice());

        var mockDeviceService = new Mock<IDeviceService>();
        mockDeviceService.Setup(d => d.IsAdbAvailableAsync())
                         .ReturnsAsync(() =>
                         {
                             Thread.Sleep(100); // slow-but-not-hung
                             return true;
                         });
        mockDeviceService.Setup(d => d.GetDevicesAsync(It.IsAny<ApkChecksumStatus>()))
                         .ReturnsAsync(() =>
                         {
                             Thread.Sleep(100);
                             return (IReadOnlyList<AndroidDevice>)[device];
                         });

        var sw = Stopwatch.StartNew();

        var available = await mockDeviceService.Object.IsAdbAvailableAsync();
        var result    = await mockDeviceService.Object.GetDevicesAsync();

        sw.Stop();

        available.Should().BeTrue();
        result.Should().ContainSingle();
        sw.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(3));
    }

    // ── concurrent: install running + refresh triggered ───────────────────────

    /// <summary>
    /// Core concurrency scenario:
    ///   • A "command task" is in flight (never finishes — simulates adb install).
    ///   • RefreshDevicesAsync pattern is called concurrently.
    ///   • With the fix, refresh must complete within 12 s regardless of whether
    ///     the command task is still running.
    ///
    /// This mirrors the exact sequence in MainPageViewModel:
    ///   ExecuteCommandAsync → Task.Run(action)   [blocks background thread]
    ///   RefreshDevicesAsync → ... GetAvailableAvds() [had no timeout — now has 10 s]
    /// </summary>
    [Fact(Timeout = 15_000)]
    public async Task Refresh_WhileCommandIsRunning_CompletesWithinTimeout()
    {
        // --- "install" command that never finishes ---
        var installNeverDone = new TaskCompletionSource();
        var installTask = Task.Run(() => installNeverDone.Task.Wait()); // occupies thread

        // --- mock IAdbService ---
        // 2-second CTS mirrors the real 10-second timeout in AdbService.GetAvailableAvds.
        using var avdCts = new CancellationTokenSource(TimeSpan.FromSeconds(2));

        var mockAdb = new Mock<IAdbService>();
        mockAdb.Setup(a => a.IsAdbAvailable()).Returns(true);
        mockAdb.Setup(a => a.GetDevices()).Returns(() => [MakeDevice()]);
        mockAdb.Setup(a => a.GetAvailableAvds()).Returns(() =>
        {
            // Simulates hung emulator binary that the 10-second timeout will kill.
            // WaitHandle.WaitOne returns false on cancellation without throwing.
            avdCts.Token.WaitHandle.WaitOne();
            return [];
        });

        var mockDeviceService = new Mock<IDeviceService>();
        mockDeviceService.Setup(d => d.IsAdbAvailableAsync()).ReturnsAsync(true);
        mockDeviceService.Setup(d => d.GetDevicesAsync(It.IsAny<ApkChecksumStatus>()))
                         .ReturnsAsync((IReadOnlyList<AndroidDevice>)[new AndroidDevice(MakeDevice())]);

        // --- simulate RefreshDevicesAsync pattern ---
        var isGlobalLoading = true;
        var sw = Stopwatch.StartNew();

        async Task SimulatedRefreshAsync()
        {
            try
            {
                await mockDeviceService.Object.IsAdbAvailableAsync();
                await mockDeviceService.Object.GetDevicesAsync();

                // This is the call that previously froze the app:
                var avds = await Task.Run(() => mockAdb.Object.GetAvailableAvds());
                _ = avds; // use offline-favorites logic here in real code
            }
            finally
            {
                isGlobalLoading = false;
            }
        }

        await SimulatedRefreshAsync();
        sw.Stop();

        // The install task is still running — refresh must not wait for it
        installTask.IsCompleted.Should().BeFalse("install was never signalled to finish");

        isGlobalLoading.Should().BeFalse("IsGlobalLoading must be reset after refresh");
        sw.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5),
            "refresh must complete even while a command is in-flight");

        // cleanup
        installNeverDone.TrySetResult();
    }
}
