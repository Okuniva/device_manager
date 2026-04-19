using System.Collections.ObjectModel;

namespace EmulatorManager.Models;

public class DeviceGroup : ObservableCollection<AvdDevice>
{
    public string GroupName { get; }

    public DeviceGroup(string groupName, IEnumerable<AvdDevice> devices) : base(devices)
        => GroupName = groupName;
}
