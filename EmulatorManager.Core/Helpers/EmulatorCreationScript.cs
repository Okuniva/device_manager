namespace EmulatorManager.Helpers;

public static class EmulatorCreationScript
{
    public const string AvdName = "33_uitests";
    public const int AndroidVersion = 33;

    public static string GetSystemImagePackage() =>
        EmulatorPlatformHelper.GetSystemImagePackage(AndroidVersion);

    public static (string Path, string Arguments) GetSdkManagerInstallArgs()
    {
        var package = GetSystemImagePackage();
        return ("sdkmanager", $"\"{package}\"");
    }

    public static (string Path, string Arguments) GetAvdManagerDeleteArgs() =>
        ("avdmanager", $"delete avd --name \"{AvdName}\"");

    public static (string Path, string Arguments, string StdinInput) GetAvdManagerCreateArgs()
    {
        var package = GetSystemImagePackage();
        return ("avdmanager", $"create avd --name \"{AvdName}\" --package \"{package}\" --force", "no");
    }

    public static string GetConfigPath(string basePath) =>
        Path.Combine(basePath, ".android", "avd", $"{AvdName}.avd", "config.ini");

    public static IReadOnlyList<(string Path, string Arguments)> GetAdbInitCommands(string deviceId)
    {
        var shellCommands = new[]
        {
            "settings put global window_animation_scale 0",
            "settings put global transition_animation_scale 0",
            "settings put global animator_duration_scale 0",
            "settings put secure spell_checker_enabled 0",
            "settings put secure show_ime_with_hard_keyboard 1",
            "settings put global screen_off_timeout 2147483647",
            "settings put global hidden_api_policy_pre_p_apps 1",
            "settings put global hidden_api_policy_p_apps 1",
            "settings put global hidden_api_policy 1",
            "settings put global development_settings_enabled 1",
            "settings put system accelerometer_rotation 0",
        };

        var result = new List<(string Path, string Arguments)>();
        foreach (var cmd in shellCommands)
            result.Add(("adb", $"-s \"{deviceId}\" shell {cmd}"));
        result.Add(("adb", $"-s \"{deviceId}\" logcat -G 16M"));
        return result;
    }
}
