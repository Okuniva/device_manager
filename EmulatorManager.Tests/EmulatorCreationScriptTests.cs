using EmulatorManager.Helpers;
using FluentAssertions;

namespace EmulatorManager.Tests;

public class EmulatorCreationScriptTests
{
    [Fact]
    public void GetSystemImagePackage_ReturnsValidFormat()
    {
        var package = EmulatorCreationScript.GetSystemImagePackage();

        package.Should().StartWith("system-images;android-33;google_apis_playstore;");
        package.Should().NotContain("x86\"");
        package.Should().MatchRegex(@"system-images;android-33;google_apis_playstore;(arm64-v8a|x86_64)");
    }

    [Fact]
    public void GetSdkManagerInstallArgs_ReturnsCorrectPathAndQuotedPackage()
    {
        var (path, args) = EmulatorCreationScript.GetSdkManagerInstallArgs();

        path.Should().Be("sdkmanager");
        args.Should().StartWith("\"");
        args.Should().EndWith("\"");
        args.Should().Contain("system-images");
        args.Should().Contain("android-33");
        args.Should().Contain("google_apis_playstore");
    }

    [Fact]
    public void GetAvdManagerDeleteArgs_ReturnsCorrectCommand()
    {
        var (path, args) = EmulatorCreationScript.GetAvdManagerDeleteArgs();

        path.Should().Be("avdmanager");
        args.Should().Be("delete avd --name \"33_uitests\"");
    }

    [Fact]
    public void GetAvdManagerCreateArgs_ReturnsCorrectCommand()
    {
        var (path, args, stdin) = EmulatorCreationScript.GetAvdManagerCreateArgs();

        path.Should().Be("avdmanager");
        args.Should().Contain("create avd");
        args.Should().Contain("--name \"33_uitests\"");
        args.Should().Contain("--package");
        args.Should().Contain("--force");
        stdin.Should().Be("no");
    }

    [Fact]
    public void GetConfigPath_ReturnsPathWithAvdName()
    {
        var basePath = Path.GetTempPath().TrimEnd(Path.DirectorySeparatorChar);
        var path = EmulatorCreationScript.GetConfigPath(basePath);

        path.Should().Contain(".android");
        path.Should().Contain("avd");
        path.Should().Contain("33_uitests.avd");
        path.Should().EndWith("config.ini");
    }

    [Fact]
    public void GetAdbInitCommands_ReturnsAllExpectedCommands()
    {
        var commands = EmulatorCreationScript.GetAdbInitCommands("emulator-5554");

        commands.Should().Contain(c => c.Arguments.Contains("window_animation_scale 0"));
        commands.Should().Contain(c => c.Arguments.Contains("transition_animation_scale 0"));
        commands.Should().Contain(c => c.Arguments.Contains("animator_duration_scale 0"));
        commands.Should().Contain(c => c.Arguments.Contains("spell_checker_enabled 0"));
        commands.Should().Contain(c => c.Arguments.Contains("show_ime_with_hard_keyboard 1"));
        commands.Should().Contain(c => c.Arguments.Contains("screen_off_timeout 2147483647"));
        commands.Should().Contain(c => c.Arguments.Contains("hidden_api_policy_pre_p_apps 1"));
        commands.Should().Contain(c => c.Arguments.Contains("hidden_api_policy_p_apps 1"));
        commands.Should().Contain(c => c.Arguments.Contains("hidden_api_policy 1"));
        commands.Should().Contain(c => c.Arguments.Contains("development_settings_enabled 1"));
        commands.Should().Contain(c => c.Arguments.Contains("accelerometer_rotation 0"));
        commands.Should().Contain(c => c.Arguments.Contains("logcat -G 16M"));
        commands.Should().HaveCount(12);
    }

    [Fact]
    public void GetAdbInitCommands_AllCommandsTargetDevice()
    {
        var deviceId = "emulator-5554";
        var commands = EmulatorCreationScript.GetAdbInitCommands(deviceId);

        foreach (var (path, arguments) in commands)
        {
            path.Should().Be("adb");
            arguments.Should().Contain($"-s \"{deviceId}\"");
        }
    }

    [Fact]
    public void GetSystemImagePackage_NeverReturnsX86()
    {
        var package = EmulatorCreationScript.GetSystemImagePackage();

        package.Should().NotEndWith(";x86\"");
        package.Should().NotContain(";x86\"");
    }
}
