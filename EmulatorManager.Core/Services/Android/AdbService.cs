using EmulatorManager.Core;
using EmulatorManager.Models;
using EmulatorManager.Utils.AsyncProcessRunner;
using EmulatorManager.Utils.ProcessRunner;

namespace EmulatorManager.Services.Android;

public class AdbService : IAdbService
{
    private readonly Func<AppSettings> _getSettings;

    public AdbService(Func<AppSettings> getSettings)
    {
        _getSettings = getSettings;
    }

    private string AdbPath => AndroidSdkLocator.ResolveAdb(_getSettings().AdbPath);
    private string EmulatorPath => AndroidSdkLocator.ResolveEmulator(_getSettings().EmulatorPath);

    public bool IsAdbAvailable()
    {
        try
        {
            var result = ExternalProgramRunner.Run(
                path: AdbPath,
                arguments: "version",
                assert: false,
                log: false,
                timeout: Timeouts.Quick,
                message: "Checking ADB availability");

            if (!result.IsSuccess)
            {
                LogStore.Instance.LogError($"[ADB] State: LOST — adb version failed (exit {result.ExitCode}). Ensure adb is in PATH.", LogSources.Global);
            }
            return result.IsSuccess;
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"[ADB] State: LOST — exception: {ex.Message}", LogSources.Global);
            return false;
        }
    }

    public List<AdbDeviceInfo> GetDevices()
    {
        try
        {
            var result = ExternalProgramRunner.Run(
                path: AdbPath,
                arguments: "devices",
                assert: false,
                log: false,
                timeout: Timeouts.Default,
                message: "Getting connected devices");

            var devices = new List<AdbDeviceInfo>();

            foreach (var line in result.GetOutput())
            {
                if (!line.Contains('\t'))
                    continue;

                var parts = line.Split('\t', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 2)
                    continue;

                var serial = parts[0].Trim();
                var stateStr = parts[1].Trim().ToLowerInvariant();

                var state = stateStr switch
                {
                    "device" => EmulatorState.Running,
                    "offline" => EmulatorState.Offline,
                    "unauthorized" => EmulatorState.Unauthorized,
                    _ => EmulatorState.Unknown,
                };

                var name = GetDeviceName(serial) ?? serial;
                var avdName = GetAvdName(serial);

                devices.Add(new AdbDeviceInfo(
                    Id: serial,
                    Name: name,
                    State: state,
                    RawState: stateStr,
                    AvdName: avdName));
            }

            return devices;
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Error getting devices: {ex.Message}", LogSources.Global);
            return new List<AdbDeviceInfo>();
        }
    }

    public List<string> GetAvailableAvds()
    {
        try
        {
            var result = ExternalProgramRunner.Run(
                path: EmulatorPath,
                arguments: "-list-avds",
                assert: false,
                log: false,
                timeout: Timeouts.Default,
                message: "Getting available AVDs");

            var avds = result.GetOutput()
                .Where(line => !string.IsNullOrWhiteSpace(line))
                .Select(line => line.Trim())
                .ToList();

            return avds;
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Error getting AVDs: {ex.Message}", LogSources.Global);
            return new List<string>();
        }
    }

    public void StartEmulator(string avdName)
    {
        ExternalProgramRunner.RunDetached(
            path: EmulatorPath,
            arguments: $"-avd \"{avdName}\" -memory 2048 -no-boot-anim -no-snapshot",
            message: $"Starting emulator {avdName}");
    }

    public void StopEmulator(string deviceId)
    {
        EnsureDeviceVisible(deviceId);

        using var logContext = LogStore.Instance.PushContext($"Stopping emulator: {deviceId}", deviceId);

        ExternalProgramRunner.Run(
            path: AdbPath,
            arguments: $"-s \"{deviceId}\" emu kill",
            assert: false,
            log: true,
            timeout: Timeouts.Action,
            message: $"Shutting down virtual device {deviceId}");
    }

    public bool IsBootCompleted(string deviceId)
    {
        try
        {
            var result = ExternalProgramRunner.Run(
                path: AdbPath,
                arguments: $"-s \"{deviceId}\" shell getprop sys.boot_completed",
                assert: false,
                log: false,
                timeout: Timeouts.Quick,
                message: "Checking boot completion");

            return result.Output.Trim() == "1";
        }
        catch
        {
            return false;
        }
    }

    public string? GetAvdName(string deviceId)
    {
        try
        {
            var result = ExternalProgramRunner.Run(
                path: AdbPath,
                arguments: $"-s \"{deviceId}\" shell getprop ro.boot.qemu.avd_name",
                assert: false,
                log: false,
                timeout: Timeouts.Quick,
                message: "Getting AVD name");

            var avdName = result.Output.Trim();
            return string.IsNullOrWhiteSpace(avdName) ? null : avdName;
        }
        catch
        {
            return null;
        }
    }

    private string? GetDeviceName(string deviceId)
    {
        try
        {
            var model = GetDeviceProperty(deviceId, "ro.product.model");
            var manufacturer = GetDeviceProperty(deviceId, "ro.product.manufacturer");

            if (model != null && manufacturer != null)
                return $"{manufacturer} {model}";

            return model ?? deviceId;
        }
        catch
        {
            return null;
        }
    }

    private string? GetDeviceProperty(string deviceId, string property)
    {
        try
        {
            var result = ExternalProgramRunner.Run(
                path: AdbPath,
                arguments: $"-s \"{deviceId}\" shell getprop {property}",
                assert: false,
                log: false,
                timeout: Timeouts.Quick,
                message: $"Getting property {property}");

            var value = result.Output.Trim();
            return string.IsNullOrWhiteSpace(value) ? null : value;
        }
        catch
        {
            return null;
        }
    }

    public async Task<bool> InstallApk(string deviceId, string apkPath)
    {
        var result = await ExternalProgramRunnerAsync.RunAsync(
            path: AdbPath,
            arguments: $"-s \"{deviceId}\" install \"{apkPath}\"",
            assert: false,
            log: true,
            message: $"Installing APK on {deviceId}",
            logSource: deviceId);

        return result.IsSuccess;
    }

    public bool TakeScreenshot(string deviceId, string screenshotPath)
    {
        var result = ExternalProgramRunner.Run(
            path: AdbPath,
            arguments: $"-s \"{deviceId}\" shell screencap -p {screenshotPath}",
            assert: false,
            log: true,
            timeout: Timeouts.Action,
            message: $"Taking screenshot on {deviceId}",
            logSource: deviceId);

        return result.IsSuccess;
    }

    public bool PullFile(string deviceId, string remotePath, string localPath)
    {
        var result = ExternalProgramRunner.Run(
            path: AdbPath,
            arguments: $"-s \"{deviceId}\" pull \"{remotePath}\" \"{localPath}\"",
            assert: false,
            log: true,
            timeout: Timeouts.Action,
            message: $"Pulling {remotePath} from {deviceId}",
            logSource: deviceId);

        return result.IsSuccess;
    }

    public bool Reboot(string deviceId)
    {
        var result = ExternalProgramRunner.Run(
            path: AdbPath,
            arguments: $"-s \"{deviceId}\" reboot",
            assert: false,
            log: true,
            timeout: Timeouts.Action,
            message: $"Rebooting {deviceId}",
            logSource: deviceId);

        return result.IsSuccess;
    }

    public bool CloseApp(string deviceId, string packageName)
    {
        var result = ExternalProgramRunner.Run(
            path: AdbPath,
            arguments: $"-s \"{deviceId}\" shell am force-stop {packageName}",
            assert: false,
            log: true,
            timeout: Timeouts.Default,
            message: $"Force-stopping {packageName} on {deviceId}",
            logSource: deviceId);

        return result.IsSuccess;
    }

    public bool OpenApp(string deviceId, string packageName, string? activity = null)
    {
        string arguments;
        string message;

        if (!string.IsNullOrWhiteSpace(activity))
        {
            var component = activity.StartsWith('.') ? $"{packageName}/{activity}" : $"{packageName}/{activity}";
            arguments = $"-s \"{deviceId}\" shell am start -n \"{component}\"";
            message = $"Launching {component} on {deviceId}";
        }
        else
        {
            arguments = $"-s \"{deviceId}\" shell monkey -p {packageName} -c android.intent.category.LAUNCHER 1";
            message = $"Launching {packageName} on {deviceId}";
        }

        var result = ExternalProgramRunner.Run(
            path: AdbPath,
            arguments: arguments,
            assert: false,
            log: true,
            timeout: Timeouts.Default,
            message: message,
            logSource: deviceId);

        return result.IsSuccess;
    }

    public bool ReopenApp(string deviceId, string packageName, string? activity = null)
    {
        CloseApp(deviceId, packageName);
        return OpenApp(deviceId, packageName, activity);
    }

    public bool UninstallPackage(string deviceId, string packageName)
    {
        var result = ExternalProgramRunner.Run(
            path: AdbPath,
            arguments: $"-s \"{deviceId}\" uninstall {packageName}",
            assert: false,
            log: true,
            timeout: Timeouts.Action,
            message: $"Uninstalling {packageName} on {deviceId}",
            logSource: deviceId);

        return result.IsSuccess;
    }

    public async Task<bool> GrantPermission(string deviceId, string packageName, string permission)
    {
        var result = await ExternalProgramRunnerAsync.RunAsync(
            path: AdbPath,
            arguments: $"-s \"{deviceId}\" shell pm grant {packageName} {permission}",
            assert: false,
            log: true,
            message: $"Granting {permission} to {packageName} on {deviceId}",
            logSource: deviceId);

        return result.IsSuccess;
    }

    public async Task<bool> GrantAppOpsPermission(string deviceId, string packageName, string appOp)
    {
        var result = await ExternalProgramRunnerAsync.RunAsync(
            path: AdbPath,
            arguments: $"-s \"{deviceId}\" shell appops set {packageName} {appOp} allow",
            assert: false,
            log: true,
            message: $"Setting appops {appOp} for {packageName} on {deviceId}",
            logSource: deviceId);

        return result.IsSuccess;
    }

    public async Task<bool> DisableStylusHandwriting(string deviceId)
    {
        var result = await ExternalProgramRunnerAsync.RunAsync(
            path: AdbPath,
            arguments: $"-s \"{deviceId}\" shell settings put secure stylus_handwriting_enabled 0",
            assert: false,
            log: true,
            message: $"Disabling stylus handwriting on {deviceId}",
            logSource: deviceId);

        return result.IsSuccess;
    }

    public async Task<bool> DisableBatteryOptimization(string deviceId, string packageName)
    {
        var result = await ExternalProgramRunnerAsync.RunAsync(
            path: AdbPath,
            arguments: $"-s \"{deviceId}\" shell dumpsys deviceidle whitelist +{packageName}",
            assert: false,
            log: true,
            message: $"Whitelisting {packageName} from battery optimisation on {deviceId}",
            logSource: deviceId);

        return result.IsSuccess;
    }

    public void WipeData(string deviceId)
    {
        var avdName = GetAvdName(deviceId);
        if (string.IsNullOrWhiteSpace(avdName))
        {
            LogStore.Instance.LogError($"Could not determine AVD name for {deviceId} — wipe aborted", deviceId);
            return;
        }

        StopEmulator(deviceId);
        WaitForDeviceOffline(deviceId, logSource: deviceId);

        LogStore.Instance.LogInfo($"Restarting '{avdName}' with -wipe-data...", deviceId);

        ExternalProgramRunner.RunDetached(
            path: EmulatorPath,
            arguments: $"-avd \"{avdName}\" -wipe-data",
            message: $"Wiping data and restarting {avdName}",
            logSource: deviceId);
    }

    private static void WaitForDeviceOffline(
        string deviceId,
        TimeSpan? timeout = null,
        string? logSource = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? Timeouts.Action);
        var pollInterval = Timeouts.PollInterval;

        while (DateTime.UtcNow < deadline)
        {
            var result = ExternalProgramRunner.Run(
                path: AndroidSdkLocator.ResolveAdb(),
                arguments: "devices",
                assert: false,
                log: false,
                timeout: Timeouts.Quick,
                message: "Polling device list",
                logSource: logSource);

            var stillVisible = result.GetOutput()
                .Any(line => line.StartsWith(deviceId, StringComparison.OrdinalIgnoreCase));

            if (!stillVisible)
            {
                LogStore.Instance.LogInfo($"Emulator {deviceId} is offline", logSource);
                return;
            }

            Thread.Sleep(pollInterval);
        }

        LogStore.Instance.LogWarning($"Timed out waiting for {deviceId} to go offline — proceeding anyway", logSource);
    }

    private void EnsureDeviceVisible(string deviceId)
    {
        var result = ExternalProgramRunner.Run(
            path: AdbPath,
            arguments: "devices",
            assert: false,
            log: false,
            timeout: Timeouts.Quick,
            message: "Checking device visibility");

        var found = result.GetOutput()
            .Any(line => line.StartsWith(deviceId, StringComparison.OrdinalIgnoreCase));

        if (!found)
            throw new Exception($"Unable to find device '{deviceId}'.");
    }

    public bool IsPackageInstalled(string deviceId, string packageName)
    {
        try
        {
            var result = ExternalProgramRunner.Run(
                path: AdbPath,
                arguments: $"-s \"{deviceId}\" shell pm list packages {packageName}",
                assert: false,
                log: false,
                timeout: Timeouts.Default,
                message: $"Checking if {packageName} is installed");

            return result.Output.Contains(packageName);
        }
        catch
        {
            return false;
        }
    }

    public string? GetInstalledApkChecksum(string deviceId, string packageName)
    {
        try
        {
            var pathResult = ExternalProgramRunner.Run(
                path: AdbPath,
                arguments: $"-s \"{deviceId}\" shell pm path {packageName}",
                assert: false,
                log: false,
                timeout: Timeouts.Default,
                message: $"Getting APK path for {packageName}");

            var output = pathResult.Output.Trim();
            if (string.IsNullOrEmpty(output) || !output.StartsWith("package:"))
            {
                using var logContext = LogStore.Instance.PushContext($"Package {packageName} not found on {deviceId}", deviceId);
                return null;
            }

            var apkPath = output.Substring("package:".Length).Trim();

            var checksumResult = ExternalProgramRunner.Run(
                path: AdbPath,
                arguments: $"-s \"{deviceId}\" shell sha256sum \"{apkPath}\"",
                assert: false,
                log: false,
                timeout: Timeouts.Heavy,
                message: $"Calculating checksum for {packageName}");

            var checksumOutput = checksumResult.Output.Trim();
            if (string.IsNullOrEmpty(checksumOutput))
            {
                LogStore.Instance.LogError($"Failed to get checksum for {packageName} on {deviceId}", deviceId);
                return null;
            }

            var checksum = checksumOutput.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();

            LogStore.Instance.LogInfo($"Device {deviceId} APK checksum: {checksum?.Substring(0, Math.Min(16, checksum?.Length ?? 0))}...", deviceId);
            return checksum?.ToUpperInvariant();
        }
        catch (Exception ex)
        {
            var msg = ex is AggregateException ae && ae.InnerException is TaskCanceledException
                ? "APK checksum timed out (emulator may be slow)"
                : ex.Message;
            LogStore.Instance.LogError($"Error getting APK checksum: {msg}", LogSources.Global);
            return null;
        }
    }

    public bool SetEmuGeoFix(string deviceId, double latitude, double longitude)
    {
        // emu geo fix expects: longitude first, then latitude
        var lon = longitude.ToString("F6", System.Globalization.CultureInfo.InvariantCulture);
        var lat = latitude.ToString("F6", System.Globalization.CultureInfo.InvariantCulture);

        var result = ExternalProgramRunner.Run(
            path: AdbPath,
            arguments: $"-s \"{deviceId}\" emu geo fix {lon} {lat}",
            assert: false,
            log: true,
            timeout: Timeouts.Default,
            message: $"Setting GPS location on {deviceId}",
            logSource: deviceId);

        return result.IsSuccess;
    }

    public (double Lat, double Lon)? GetCurrentLocation(string deviceId)
    {
        try
        {
            var result = ExternalProgramRunner.Run(
                path: AdbPath,
                arguments: $"-s \"{deviceId}\" shell dumpsys location",
                assert: false,
                log: false,
                timeout: Timeouts.Default,
                message: "Reading device location");

            foreach (var line in result.GetOutput())
            {
                var trimmed = line.TrimStart();
                if (!trimmed.StartsWith("passive:") && !trimmed.StartsWith("gps:"))
                    continue;

                // Format: "passive: Location[fused 43.238000,76.883000 hAcc=...]"
                var locIdx = trimmed.IndexOf("Location[", StringComparison.Ordinal);
                if (locIdx < 0) continue;

                var coordStart = trimmed.IndexOf(' ', locIdx + 9); // skip "Location["
                if (coordStart < 0) continue;
                coordStart++;

                var coordEnd = trimmed.IndexOf(' ', coordStart);
                var coordSpan = coordEnd < 0
                    ? trimmed.AsSpan(coordStart)
                    : trimmed.AsSpan(coordStart, coordEnd - coordStart);

                var commaIdx = coordSpan.IndexOf(',');
                if (commaIdx < 0) continue;

                if (double.TryParse(coordSpan[..commaIdx],
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var lat) &&
                    double.TryParse(coordSpan[(commaIdx + 1)..],
                        System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out var lon))
                    return (lat, lon);
            }

            return null;
        }
        catch
        {
            return null;
        }
    }

    public string CollectLogcat(string deviceId, string packageName, int minutes)
    {
        var outputPath = Path.Combine(Path.GetTempPath(), $"android_log_{deviceId.Replace(":", "_")}_{DateTime.Now:yyyyMMdd_HHmmss}.log");
        var startTime = DateTime.Now.AddMinutes(-minutes).ToString("MM-dd HH:mm:ss.000");

        var pidResult = ExternalProgramRunner.Run(
            path: AdbPath,
            arguments: $"-s \"{deviceId}\" shell pidof -s {packageName}",
            assert: false,
            log: false,
            timeout: Timeouts.Quick,
            message: $"Getting PID for {packageName} on {deviceId}",
            logSource: deviceId);

        var pidArg = pidResult.IsSuccess && !string.IsNullOrWhiteSpace(pidResult.Output)
            ? $"--pid={pidResult.Output.Trim()} "
            : string.Empty;

        var result = ExternalProgramRunner.Run(
            path: AdbPath,
            arguments: $"-s \"{deviceId}\" logcat -d {pidArg}-t \"{startTime}\"",
            assert: false,
            log: false,
            timeout: TimeSpan.FromSeconds(30),
            message: $"Collecting logcat for {packageName} on {deviceId}",
            logSource: deviceId);

        File.WriteAllText(outputPath, result.Output);
        return outputPath;
    }

}
