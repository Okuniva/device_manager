using System.Text.Json;
using EmulatorManager.Core;
using EmulatorManager.Core.Helpers;
using EmulatorManager.Models;
using EmulatorManager.Utils;
using EmulatorManager.Utils.AsyncProcessRunner;
using EmulatorManager.Utils.ProcessRunner;

namespace EmulatorManager.Services.iOS;

public class SimulatorService : ISimulatorService
{
    public bool IsXcrunAvailable()
    {
        try
        {
            var result = ExternalProgramRunner.Run(
                path: "xcrun",
                arguments: "simctl help",
                assert: false,
                log: false,
                timeout: Timeouts.Quick,
                message: "Checking xcrun availability");

            return result.IsSuccess;
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"[iOS] xcrun not available: {ex.Message}", LogSources.Global);
            return false;
        }
    }

    public List<SimulatorDeviceInfo> GetDevices()
    {
        try
        {
            var result = ExternalProgramRunner.Run(
                path: "xcrun",
                arguments: "simctl list -j devices",
                assert: false,
                log: false,
                timeout: Timeouts.Default,
                message: "Listing iOS simulators");

            var deviceList = JsonSerializer.Deserialize<SimulatorDeviceList>(result.Output);
            if (deviceList == null) return [];

            var devices = new List<SimulatorDeviceInfo>();
            foreach (var (runtimeId, sims) in deviceList.Devices)
            {
                foreach (var sim in sims)
                {
                    if (!sim.IsAvailable) continue;
                    devices.Add(MapJsonToDeviceInfo(sim, runtimeId));
                }
            }

            return devices;
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Error getting iOS simulators: {ex.Message}", LogSources.Global);
            return [];
        }
    }

    public List<SimulatorRuntimeJson> GetRuntimes()
    {
        try
        {
            var result = ExternalProgramRunner.Run(
                path: "xcrun",
                arguments: "simctl list -j runtimes",
                assert: false,
                log: false,
                timeout: Timeouts.Default,
                message: "Listing iOS runtimes");

            var runtimesList = JsonSerializer.Deserialize<SimulatorRuntimesList>(result.Output);
            return runtimesList?.Runtimes ?? [];
        }
        catch (Exception ex)
        {
            LogStore.Instance.LogError($"Error getting iOS runtimes: {ex.Message}", LogSources.Global);
            return [];
        }
    }

    public void BootSimulator(string udid)
    {
        ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl boot {udid}",
            assert: false,
            log: true,
            timeout: Timeouts.Lifecycle,
            message: $"Booting iOS simulator {udid}",
            logSource: udid);

        ExternalProgramRunner.Run(
            path: "open",
            arguments: "-a Simulator",
            assert: false,
            log: true,
            timeout: Timeouts.Default,
            message: "Opening Simulator application");

        WaitForBoot(udid);
    }

    public void ShutdownSimulator(string udid)
    {
        ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl shutdown {udid}",
            assert: false,
            log: true,
            timeout: Timeouts.Action,
            message: $"Shutting down iOS simulator {udid}",
            logSource: udid);
    }

    public void EraseSimulator(string udid)
    {
        ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl erase {udid}",
            assert: false,
            log: true,
            timeout: Timeouts.Lifecycle,
            message: $"Erasing iOS simulator {udid}",
            logSource: udid);
    }

    public async Task<bool> InstallApp(string udid, string appPath)
    {
        var result = await ExternalProgramRunnerAsync.RunAsync(
            path: "xcrun",
            arguments: $"simctl install {udid} \"{appPath}\"",
            assert: false,
            log: true,
            message: $"Installing app on iOS simulator {udid}",
            logSource: udid);

        return result.IsSuccess;
    }

    public bool UninstallApp(string udid, string bundleId)
    {
        var result = ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl uninstall {udid} {bundleId}",
            assert: false,
            log: true,
            timeout: Timeouts.Action,
            message: $"Uninstalling {bundleId} from iOS simulator {udid}",
            logSource: udid);

        return result.IsSuccess;
    }

    public bool LaunchApp(string udid, string bundleId)
    {
        var result = ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl launch {udid} {bundleId}",
            assert: false,
            log: true,
            timeout: Timeouts.Default,
            message: $"Launching {bundleId} on iOS simulator {udid}",
            logSource: udid);

        return result.IsSuccess;
    }

    public bool LaunchAppWithArgs(string udid, string bundleId, string[] args)
    {
        var argsStr = string.Join(" ", args);
        var result = ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl launch {udid} {bundleId} {argsStr}",
            assert: false,
            log: true,
            timeout: Timeouts.Default,
            message: $"Launching {bundleId} on iOS simulator {udid} with args",
            logSource: udid);

        return result.IsSuccess;
    }

    public bool TerminateApp(string udid, string bundleId)
    {
        var result = ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl terminate {udid} {bundleId}",
            assert: false,
            log: true,
            timeout: Timeouts.Default,
            message: $"Terminating {bundleId} on iOS simulator {udid}",
            logSource: udid);

        return result.IsSuccess;
    }

    public bool TakeScreenshot(string udid, string outputPath)
    {
        var result = ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl io {udid} screenshot \"{outputPath}\"",
            assert: false,
            log: true,
            timeout: Timeouts.Action,
            message: $"Taking screenshot on iOS simulator {udid}",
            logSource: udid);

        return result.IsSuccess;
    }

    public void OpenDeepLink(string udid, string url)
    {
        ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl openurl {udid} \"{url}\"",
            assert: false,
            log: true,
            timeout: Timeouts.Default,
            message: $"Opening URL on iOS simulator {udid}",
            logSource: udid);
    }

    public void SetAppearance(string udid, string mode)
    {
        ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl ui {udid} appearance {mode}",
            assert: false,
            log: true,
            timeout: Timeouts.Quick,
            message: $"Setting appearance to {mode} on iOS simulator {udid}",
            logSource: udid);
    }

    public string CreateSimulator(string name, string deviceTypeId, string? runtimeId = null)
    {
        var args = $"simctl create \"{name}\" {deviceTypeId}";
        if (runtimeId != null)
            args += $" {runtimeId}";

        var result = ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: args,
            assert: false,
            log: true,
            timeout: Timeouts.Lifecycle,
            message: $"Creating iOS simulator {name}");

        return result.Output.Trim();
    }

    public void DeleteSimulator(string udid)
    {
        ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl delete {udid}",
            assert: false,
            log: true,
            timeout: Timeouts.Action,
            message: $"Deleting iOS simulator {udid}",
            logSource: udid);
    }

    public string? GetInstalledAppVersion(string udid, string bundleId)
    {
        var containerResult = ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl get_app_container {udid} {bundleId}",
            assert: false,
            log: false,
            timeout: Timeouts.Quick,
            logSource: udid);

        if (!containerResult.IsSuccess) return null;

        var containerPath = containerResult.Output.Trim();
        if (string.IsNullOrEmpty(containerPath)) return null;

        var versionResult = ExternalProgramRunner.Run(
            path: "defaults",
            arguments: $"read \"{containerPath}/Info\" CFBundleVersion",
            assert: false,
            log: false,
            timeout: Timeouts.Quick,
            logSource: udid);

        return versionResult.IsSuccess ? versionResult.Output.Trim() : null;
    }

    public async Task<bool> GrantPermissions(string udid, string bundleId)
    {
        var allResult = await ExternalProgramRunnerAsync.RunAsync(
            path: "xcrun",
            arguments: $"simctl privacy {udid} grant all {bundleId}",
            assert: false,
            log: true,
            message: $"Granting all permissions for {bundleId} on iOS simulator {udid}",
            logSource: udid);

        // xcrun simctl privacy does not support the "tracking" service (ATT) — it always fails
        // with "Operation not permitted". Inject the permission directly into the simulator's
        // TCC database instead, which is the only reliable approach for ATT on simulators.
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var tccDbPath = Path.Combine(home, "Library", "Developer", "CoreSimulator", "Devices",
            udid, "data", "Library", "TCC", "TCC.db");
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        // Columns: service, client, client_type, auth_value, auth_reason, auth_version,
        //          csreq, policy_id, indirect_object_identifier_type, indirect_object_identifier,
        //          indirect_object_code_identity, flags, last_modified,
        //          pid, pid_version, boot_uuid, last_reminded  (added in iOS 17+ simulator TCC.db)
        var sql = $"REPLACE INTO access VALUES ('kTCCServiceUserTracking', '{bundleId}', 0, 2, 4, 1, null, null, 0, 'UNUSED', null, 0, {timestamp}, null, null, 'UNUSED', {timestamp});";
        var trackingMessage = $"Granting tracking permission for {bundleId} on iOS simulator {udid}";
        LogStore.Instance.LogInfo($"{trackingMessage} | sqlite3 (native P/Invoke)", udid);
        if (NativeSqlite.ExecuteSql(tccDbPath, sql, out var sqlError))
            LogStore.Instance.LogInfo($"{trackingMessage} completed", udid);
        else
            LogStore.Instance.LogError($"Failed {trackingMessage}: {sqlError}", udid);

        /*
        temp not work
         
        // Notification authorization (UNUserNotificationCenter) is not a TCC service —
        // xcrun simctl privacy does not support it. Write a BBSectionInfo entry directly
        // into BulletinBoard/VersionedSectionInfo.plist with authorizationStatus=2, then
        // restart bulletindistributord so it reloads the plist from disk (the daemon caches
        // its state in-memory and won't pick up the file change otherwise).
        // var bbPlistPath = Path.Combine(home, "Library", "Developer", "CoreSimulator", "Devices",
        //     udid, "data", "Library", "BulletinBoard", "VersionedSectionInfo.plist");
        // var notifMessage = $"Granting notification permission for {bundleId} on iOS simulator {udid}";
        // LogStore.Instance.LogInfo($"{notifMessage} | BulletinBoard plist (python3)", udid);
        // if (BulletinBoardHelper.GrantNotificationPermission(bbPlistPath, bundleId, bundleId, out var bbError))
        // {
        //     LogStore.Instance.LogInfo($"{notifMessage} completed", udid);
        //     // Restart bulletindistributord so it reloads VersionedSectionInfo.plist.
        //     // On iOS 17+ simulators this service lives in the user/foreground domain.
        //     ExternalProgramRunner.Run(
        //         path: "xcrun",
        //         arguments: $"simctl spawn {udid} launchctl kickstart -k user/foreground/com.apple.bulletindistributord",
        //         assert: false,
        //         log: true,
        //         timeout: TimeSpan.FromSeconds(10),
        //         message: $"Restarting bulletindistributord on iOS simulator {udid}",
        //         logSource: udid);
        // }
        // else
        //     LogStore.Instance.LogError($"Failed {notifMessage}: {bbError}", udid);
        */
        
        // await ExternalProgramRunnerAsync.RunAsync(
        //     path: "xcrun",
        //     arguments: $"simctl privacy {udid} grant location {bundleId}",
        //     assert: false,
        //     log: true,
        //     message: $"Granting location permission for {bundleId} on iOS simulator {udid}",
        //     logSource: udid);
        //
        // await ExternalProgramRunnerAsync.RunAsync(
        //     path: "xcrun",
        //     arguments: $"simctl privacy {udid} grant location-always {bundleId}",
        //     assert: false,
        //     log: true,
        //     message: $"Granting location-always permission for {bundleId} on iOS simulator {udid}",
        //     logSource: udid);

        return allResult.IsSuccess;
    }

    public bool SetLocation(string udid, double latitude, double longitude)
    {
        var result = ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl location {udid} set {latitude:F6},{longitude:F6}",
            assert: false,
            log: true,
            timeout: Timeouts.Default,
            message: $"Setting location on iOS simulator {udid}",
            logSource: udid);

        return result.IsSuccess;
    }

    public string CollectLogs(string udid, string bundleId, int minutes)
    {
        var outputPath = Path.Combine(Path.GetTempPath(), $"ios_log_{udid[..8]}_{DateTime.Now:yyyyMMdd_HHmmss}.log");
        var result = ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl spawn {udid} log show --predicate \"subsystem == \\\"{bundleId}\\\" OR process == \\\"{bundleId}\\\"\" --last {minutes}m --info --debug",
            assert: false,
            log: false,
            timeout: TimeSpan.FromSeconds(60),
            message: $"Collecting logs for {bundleId} on {udid}",
            logSource: udid);

        File.WriteAllText(outputPath, result.Output);
        return outputPath;
    }

    private static void WaitForBoot(string udid)
    {
        ExternalProgramRunner.Run(
            path: "xcrun",
            arguments: $"simctl bootstatus {udid}",
            assert: false,
            log: true,
            timeout: Timeouts.Boot,
            message: $"Waiting for iOS simulator {udid} to boot",
            logSource: udid);
    }

    internal static SimulatorDeviceInfo MapJsonToDeviceInfo(SimulatorDeviceJson json, string runtimeId)
    {
        var state = json.State switch
        {
            "Booted" => EmulatorState.Running,
            "Shutdown" => EmulatorState.Offline,
            "Shutting Down" => EmulatorState.Offline,
            _ => EmulatorState.Unknown
        };

        return new SimulatorDeviceInfo(
            Udid: json.Udid,
            Name: json.Name,
            DeviceTypeId: json.DeviceTypeIdentifier,
            RuntimeId: runtimeId,
            State: state,
            RawState: json.State);
    }
}
