namespace EmulatorManager.Models;

public class TelemetrySettings
{
    public bool Enabled { get; set; }
    public string LokiUrl { get; set; } = "http://localhost:3100";
    public Dictionary<string, string> Labels { get; set; } = new();
}
