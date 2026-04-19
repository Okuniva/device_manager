using EmulatorManager.Models;
using EmulatorManager.ViewModels;

namespace EmulatorManager.Services.Hotkey;

public static class HotkeyResolver
{
    public static Action? Resolve(
        string commandName,
        MainPageViewModel vm,
        IReadOnlyList<MainPageDeviceItem> displayDevices)
    {
        return commandName switch
        {
            "RefreshDevices" => () => vm.RefreshDevicesCommand.Execute(null),
            "ToggleMergeMode" => () => vm.SetMergeMode(!vm.IsMergeMode),
            "ToggleFavoritesFilter" => () => vm.ShowOnlinePlusFavorites = !vm.ShowOnlinePlusFavorites,
            "StopSelectedDevice" => () =>
            {
                if (vm.SelectedDeviceId == null) return;
                var selected = displayDevices.FirstOrDefault(d => d.SelectionKey == vm.SelectedDeviceId && d.IsOnline);
                if (selected?.Device != null)
                    vm.StopEmulatorCommand.Execute(selected.Device.DeviceId);
            },
            "RunSelectedDevice" => () =>
            {
                if (vm.SelectedDeviceId == null) return;
                var selected = displayDevices.FirstOrDefault(d => d.SelectionKey == vm.SelectedDeviceId && !d.IsOnline);
                if (selected != null)
                    vm.RunEmulatorCommand.Execute(selected.AvdName);
            },
            _ when commandName.StartsWith("TestCommand_") &&
                   int.TryParse(commandName["TestCommand_".Length..], out var idx) &&
                   idx >= 1 =>
                () =>
                {
                    var selected = displayDevices.FirstOrDefault(d => d.SelectionKey == vm.SelectedDeviceId && d.IsOnline);

                    var platform = selected?.Platform ?? EmulatorPlatform.Android;
                    var platformCommands = platform == EmulatorPlatform.IOS
                        ? vm.IosMergeableCommands
                        : vm.AndroidMergeableCommands;
                    var cmd = platformCommands.FirstOrDefault(c => c.ShortcutIndex == idx);
                    if (cmd == null) return;

                    if (vm.IsMergeMode)
                    {
                        cmd.Flash(null);
                        vm.ExecuteCommandOnAllCommand.Execute(cmd);
                    }
                    else
                    {
                        if (selected?.Device == null) return;
                        cmd.Flash(selected.Device.DeviceId);
                        vm.ExecuteCommandCommand.Execute(new DeviceCommandParameter(cmd, selected.Device.DeviceId));
                    }
                },
            "TakeScreenshot" => () => ExecuteNamedCommand("Take Screenshot", vm, displayDevices),
            "CollectLogs" => () => ExecuteNamedCommand("Collect Logs", vm, displayDevices),
            _ when commandName.StartsWith("SelectDevice_") &&
                   int.TryParse(commandName["SelectDevice_".Length..], out var devIdx) &&
                   devIdx >= 1 && devIdx <= displayDevices.Count =>
                () => vm.SelectDeviceCommand.Execute(displayDevices[devIdx - 1].SelectionKey),
            _ => null
        };
    }

    private static void ExecuteNamedCommand(
        string name,
        MainPageViewModel vm,
        IReadOnlyList<MainPageDeviceItem> displayDevices)
    {
        var selected = displayDevices.FirstOrDefault(d => d.SelectionKey == vm.SelectedDeviceId && d.IsOnline);
        if (selected?.Device == null) return;
        var commands = selected.Platform == EmulatorPlatform.IOS ? vm.IosAllCommands : vm.AndroidAllCommands;
        var cmd = commands.FirstOrDefault(c => c.Name == name);
        if (cmd == null) return;
        cmd.Flash(selected.Device.DeviceId);
        vm.ExecuteCommandCommand.Execute(new DeviceCommandParameter(cmd, selected.Device.DeviceId));
    }
}
