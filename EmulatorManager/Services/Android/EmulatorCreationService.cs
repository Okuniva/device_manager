using EmulatorManager.Helpers;
using EmulatorManager.Models;
using EmulatorManager.Utils.ProcessRunner;

namespace EmulatorManager.Services.Android;

public class EmulatorCreationService : IEmulatorCreationService
{
    private static readonly TimeSpan BootDiscoveryTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan BootPollInterval = TimeSpan.FromSeconds(2);

    private readonly IAdbService _adbService;

    public EmulatorCreationService(IAdbService adbService)
    {
        _adbService = adbService;
    }

    public async Task<string> CreateAndInitAndroid33Async(CancellationToken ct = default)
    {
        if (!_adbService.IsAdbAvailable())
            throw new InvalidOperationException("ADB not found. Ensure Android SDK is installed and adb is in PATH.");

        var (sdkPath, sdkArgs) = EmulatorCreationScript.GetSdkManagerInstallArgs();
        await Task.Run(() =>
        {
            using var logContext = LogStore.Instance.PushContext("Installing Android 33 system image", LogSources.Global);
            ExternalProgramRunner.Run(
                path: sdkPath,
                arguments: sdkArgs,
                timeout: TimeSpan.FromMinutes(30),
                message: $"Installing package {EmulatorCreationScript.GetSystemImagePackage()}",
                logSource: LogSources.Global);
        }, ct);

        var avds = await Task.Run(() => _adbService.GetAvailableAvds(), ct);
        if (avds.Contains(EmulatorCreationScript.AvdName))
        {
            var devices = await Task.Run(() => _adbService.GetDevices(), ct);
            var runningDevice = devices.FirstOrDefault(d => d.AvdName == EmulatorCreationScript.AvdName);
            if (runningDevice != null)
            {
                using var logContext = LogStore.Instance.PushContext($"Stopping running emulator {EmulatorCreationScript.AvdName}", LogSources.Global);
                await Task.Run(() => _adbService.StopEmulator(runningDevice.Id), ct);
                await Task.Delay(2000, ct);
            }

            var (delPath, delArgs) = EmulatorCreationScript.GetAvdManagerDeleteArgs();
            using (LogStore.Instance.PushContext($"Deleting existing AVD {EmulatorCreationScript.AvdName}", LogSources.Global))
            {
                await Task.Run(() =>
                {
                    ExternalProgramRunner.Run(
                        path: delPath,
                        arguments: delArgs,
                        assert: false,
                        message: $"Deleting AVD {EmulatorCreationScript.AvdName}",
                        logSource: LogSources.Global);
                }, ct);
            }
        }

        var (createPath, createArgs, createInput) = EmulatorCreationScript.GetAvdManagerCreateArgs();
        await Task.Run(() =>
        {
            using var logContext = LogStore.Instance.PushContext($"Creating AVD {EmulatorCreationScript.AvdName}", LogSources.Global);
            ExternalProgramRunner.RunWithInput(
                input: createInput,
                path: createPath,
                arguments: createArgs,
                message: $"Creating AVD {EmulatorCreationScript.AvdName}",
                logSource: LogSources.Global);
        }, ct);

        var configPath = EmulatorCreationScript.GetConfigPath(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        await Task.Run(() =>
        {
            using var logContext = LogStore.Instance.PushContext("Writing performance config", LogSources.Global);
            File.WriteAllText(configPath, Emulator33Config.GetConfigContent());
        }, ct);

        var devicesBefore = await Task.Run(() => _adbService.GetDevices(), ct);
        var idsBefore = devicesBefore.Select(d => d.Id).ToHashSet();

        using (LogStore.Instance.PushContext($"Booting emulator {EmulatorCreationScript.AvdName}", LogSources.Global))
        {
            await Task.Run(() => _adbService.StartEmulator(EmulatorCreationScript.AvdName), ct);
        }

        var deviceId = await DiscoverDeviceAsync(idsBefore, ct);
        await WaitForBootAsync(deviceId, ct);
        await RunAdbInitAsync(deviceId, ct);

        return EmulatorCreationScript.AvdName;
    }

    private async Task<string> DiscoverDeviceAsync(HashSet<string> idsBefore, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + BootDiscoveryTimeout;
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();

            var devices = await Task.Run(() => _adbService.GetDevices(), ct);
            var newDevice = devices.FirstOrDefault(d => !idsBefore.Contains(d.Id) && d.State == EmulatorState.Running);
            if (newDevice != null)
                return newDevice.Id;

            await Task.Delay(BootPollInterval, ct);
        }

        throw new TimeoutException($"Emulator {EmulatorCreationScript.AvdName} did not appear in device list within {BootDiscoveryTimeout.TotalMinutes} minutes.");
    }

    private async Task WaitForBootAsync(string deviceId, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + BootDiscoveryTimeout;
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();

            if (await Task.Run(() => _adbService.IsBootCompleted(deviceId), ct))
                return;

            await Task.Delay(BootPollInterval, ct);
        }

        throw new TimeoutException($"Emulator {deviceId} did not complete boot within {BootDiscoveryTimeout.TotalMinutes} minutes.");
    }

    private async Task RunAdbInitAsync(string deviceId, CancellationToken ct)
    {
        var commands = EmulatorCreationScript.GetAdbInitCommands(deviceId);
        foreach (var (path, arguments) in commands)
        {
            ct.ThrowIfCancellationRequested();

            await Task.Run(() =>
            {
                ExternalProgramRunner.Run(
                    path,
                    arguments,
                    assert: false,
                    message: $"ADB init: {arguments}",
                    logSource: deviceId);
            }, ct);
        }
    }
}
