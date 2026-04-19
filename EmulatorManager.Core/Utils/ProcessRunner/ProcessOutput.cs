namespace EmulatorManager.Utils.ProcessRunner;

/// <summary>
/// Represents a single line of output from a process (stdout or stderr)
/// </summary>
public class ProcessOutput
{
    public ProcessOutput(string data, bool isError = false)
    {
        Data = data;
        IsError = isError;
    }

    public string Data { get; }
    public bool IsError { get; }

    public override string ToString() => Data;
}
