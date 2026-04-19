using System.Text.Json.Serialization;

namespace EmulatorManager.Models;

public class SimulatorDeviceList
{
    [JsonPropertyName("devices")]
    public Dictionary<string, List<SimulatorDeviceJson>> Devices { get; set; } = new();
}

public class SimulatorDeviceJson
{
    [JsonPropertyName("udid")]
    public string Udid { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("state")]
    public string State { get; set; } = string.Empty;

    [JsonPropertyName("deviceTypeIdentifier")]
    public string DeviceTypeIdentifier { get; set; } = string.Empty;

    [JsonPropertyName("isAvailable")]
    public bool IsAvailable { get; set; }
}

public class SimulatorRuntimesList
{
    [JsonPropertyName("runtimes")]
    public List<SimulatorRuntimeJson> Runtimes { get; set; } = [];
}

public class SimulatorRuntimeJson
{
    [JsonPropertyName("identifier")]
    public string Identifier { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("version")]
    public string Version { get; set; } = string.Empty;

    [JsonPropertyName("isAvailable")]
    public bool IsAvailable { get; set; }
}
