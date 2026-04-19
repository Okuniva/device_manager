namespace EmulatorManager.Services;

/// <summary>
/// Host-OS operations that are not Android/ADB related.
/// </summary>
public interface ISystemService
{
    /// <summary>
    /// Copy a PNG file from the local filesystem into the system clipboard.
    /// </summary>
    bool CopyImageToClipboard(string localImagePath);
    void OpenFile(string path);
}
