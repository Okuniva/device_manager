using EmulatorManager.Utils.ProcessRunner;

namespace EmulatorManager.Services;

/// <summary>
/// macOS (Mac Catalyst) implementation of host-OS operations.
/// </summary>
public class SystemService : ISystemService
{
    /// <summary>
    /// Copies a PNG file to the macOS clipboard via <c>osascript</c>.
    /// The script is written to a temp file to avoid shell-quoting issues
    /// that arise when using the <c>-e</c> flag with <c>ProcessStartInfo</c>.
    /// </summary>
    public bool CopyImageToClipboard(string localImagePath)
    {
        var scriptPath = Path.Combine(Path.GetTempPath(), "emgr_copy_image.applescript");
        File.WriteAllText(scriptPath,
            $"set the clipboard to (read (POSIX file \"{localImagePath}\") as «class PNGf»)");

        var result = ExternalProgramRunner.Run(
            path: "osascript",
            arguments: $"\"{scriptPath}\"",
            assert: false,
            log: true,
            timeout: TimeSpan.FromSeconds(10),
            message: "Copying image to clipboard");

        return result.IsSuccess;
    }

    public void OpenFile(string path)
    {
        ExternalProgramRunner.Run(
            path: "open",
            arguments: $"\"{path}\"",
            assert: false,
            log: false,
            timeout: TimeSpan.FromSeconds(10),
            message: $"Opening file {path}");
    }
}
