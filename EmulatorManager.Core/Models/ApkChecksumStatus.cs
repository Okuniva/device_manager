namespace EmulatorManager.Models;

/// <summary>
/// Status of APK checksum comparison between local file and installed APK on device
/// </summary>
public enum ApkChecksumStatus
{
    /// <summary>
    /// Checksum check is not configured or not applicable
    /// </summary>
    NotConfigured,
    
    /// <summary>
    /// Currently checking the checksum
    /// </summary>
    Checking,
    
    /// <summary>
    /// Checksums match - APK is up to date
    /// </summary>
    Match,
    
    /// <summary>
    /// Checksums don't match - APK needs update
    /// </summary>
    Mismatch,
    
    /// <summary>
    /// APK is not installed on the device
    /// </summary>
    NotInstalled,
    
    /// <summary>
    /// Error occurred while checking checksum
    /// </summary>
    Error
}
