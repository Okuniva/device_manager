namespace EmulatorManager.Models;

public class HotkeyGroup : List<HotkeyConfig>
{
    public string Name { get; }
    public HotkeyGroup(string name, IEnumerable<HotkeyConfig> items) : base(items) => Name = name;
}
