namespace EmulatorManager.Services.Android;

/// <summary>
/// Resolves absolute paths to Android SDK tools (adb, emulator).
/// Resolution order:
///   1. Configured path passed by caller — used as-is; throws if the file does not exist.
///   2. Default SDK locations — searched automatically when configured path is null/empty.
/// </summary>
public static class AndroidSdkLocator
{
    private static readonly string[] AdbSearchDirs;
    private static readonly string[] EmulatorSearchDirs;

    static AndroidSdkLocator()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        AdbSearchDirs =
        [
            Path.Combine(home, "Library/Android/sdk/platform-tools"),
            "/opt/homebrew/bin",
            "/usr/local/bin",
        ];
        EmulatorSearchDirs =
        [
            Path.Combine(home, "Library/Android/sdk/emulator"),
            "/opt/homebrew/bin",
            "/usr/local/bin",
        ];
    }

    /// <summary>
    /// Returns the absolute path to <c>adb</c>.
    /// </summary>
    /// <param name="configuredPath">Optional explicit path from settings. When non-empty, this path is used directly.</param>
    /// <exception cref="FileNotFoundException">
    /// Configured path does not exist, or adb was not found in standard SDK locations.
    /// </exception>
    public static string ResolveAdb(string? configuredPath = null) => Resolve("adb", configuredPath, AdbSearchDirs);

    /// <summary>
    /// Returns the absolute path to the Android <c>emulator</c> binary.
    /// </summary>
    /// <param name="configuredPath">Optional explicit path from settings. When non-empty, this path is used directly.</param>
    /// <exception cref="FileNotFoundException">
    /// Configured path does not exist, or emulator was not found in standard SDK locations.
    /// </exception>
    public static string ResolveEmulator(string? configuredPath = null) => Resolve("emulator", configuredPath, EmulatorSearchDirs);

    private static string Resolve(string toolName, string? configured, string[] searchDirs)
    {
        if (!string.IsNullOrWhiteSpace(configured))
        {
            if (File.Exists(configured))
                return configured;
            throw new FileNotFoundException(
                $"Configured '{toolName}Path' not found: '{configured}'. Update the path in Settings.");
        }

        foreach (var dir in searchDirs)
        {
            var candidate = Path.Combine(dir, toolName);
            if (File.Exists(candidate))
                return candidate;
        }

        throw new FileNotFoundException(
            $"'{toolName}' not found in standard SDK locations. " +
            $"Install the Android SDK or set '{toolName}Path' in Settings.");
    }
}
