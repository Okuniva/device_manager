using EmulatorManager.Models;
using FluentAssertions;

namespace EmulatorManager.Tests;

public class DeviceModelTests
{
    [Fact]
    public void AndroidDevice_Platform_ReturnsAndroid()
    {
        var device = new AndroidDevice(
            new AdbDeviceInfo("emulator-5554", "Pixel 7", EmulatorState.Running, "device", "Pixel_7"));

        device.Platform.Should().Be(EmulatorPlatform.Android);
    }

    [Fact]
    public void AndroidDevice_DeviceId_ReturnsAdbId()
    {
        var device = new AndroidDevice(
            new AdbDeviceInfo("emulator-5554", "Pixel 7", EmulatorState.Running, "device"));

        device.DeviceId.Should().Be("emulator-5554");
    }

    [Fact]
    public void AndroidDevice_DisplayName_ReturnsAvdNameWhenAvailable()
    {
        var device = new AndroidDevice(
            new AdbDeviceInfo("emulator-5554", "Pixel 7", EmulatorState.Running, "device", "Pixel_7"));

        device.DisplayName.Should().Be("Pixel_7");
    }

    [Fact]
    public void AndroidDevice_DisplayName_ReturnsIdWhenNoAvdName()
    {
        var device = new AndroidDevice(
            new AdbDeviceInfo("emulator-5554", "Pixel 7", EmulatorState.Running, "device"));

        device.DisplayName.Should().Be("emulator-5554");
    }

    [Fact]
    public void AndroidDevice_IsOnline_TrueWhenRunning()
    {
        var device = new AndroidDevice(
            new AdbDeviceInfo("emulator-5554", "Pixel 7", EmulatorState.Running, "device"));

        device.IsOnline.Should().BeTrue();
    }

    [Fact]
    public void AndroidDevice_IsOnline_FalseWhenOffline()
    {
        var device = new AndroidDevice(
            new AdbDeviceInfo("emulator-5554", "Pixel 7", EmulatorState.Offline, "offline"));

        device.IsOnline.Should().BeFalse();
    }

    [Fact]
    public void IosSimulatorDevice_Platform_ReturnsIOS()
    {
        var info = new SimulatorDeviceInfo(
            "ABC-123", "iPhone 15 Pro",
            "com.apple.CoreSimulator.SimDeviceType.iPhone-15-Pro",
            "com.apple.CoreSimulator.SimRuntime.iOS-17-2",
            EmulatorState.Running, "Booted");

        var device = new IosSimulatorDevice(info);

        device.Platform.Should().Be(EmulatorPlatform.IOS);
    }

    [Fact]
    public void IosSimulatorDevice_DeviceId_ReturnsUdid()
    {
        var info = new SimulatorDeviceInfo(
            "ABC-123", "iPhone 15 Pro", "type", "runtime",
            EmulatorState.Running, "Booted");

        var device = new IosSimulatorDevice(info);

        device.DeviceId.Should().Be("ABC-123");
    }

    [Fact]
    public void IosSimulatorDevice_DisplayName_ReturnsSimName()
    {
        var info = new SimulatorDeviceInfo(
            "ABC-123", "iPhone 15 Pro", "type", "runtime",
            EmulatorState.Running, "Booted");

        var device = new IosSimulatorDevice(info);

        device.DisplayName.Should().Be("iPhone 15 Pro");
    }

    [Fact]
    public void IosSimulatorDevice_IsOnline_TrueWhenBooted()
    {
        var info = new SimulatorDeviceInfo(
            "ABC-123", "iPhone 15 Pro", "type", "runtime",
            EmulatorState.Running, "Booted");

        var device = new IosSimulatorDevice(info);

        device.IsOnline.Should().BeTrue();
    }

    [Fact]
    public void IosSimulatorDevice_IsOnline_FalseWhenShutdown()
    {
        var info = new SimulatorDeviceInfo(
            "ABC-123", "iPhone 15 Pro", "type", "runtime",
            EmulatorState.Offline, "Shutdown");

        var device = new IosSimulatorDevice(info);

        device.IsOnline.Should().BeFalse();
    }

    [Fact]
    public void IosSimulatorDevice_IsLoading_DefaultsFalse()
    {
        var info = new SimulatorDeviceInfo(
            "ABC-123", "iPhone 15 Pro", "type", "runtime",
            EmulatorState.Running, "Booted");

        var device = new IosSimulatorDevice(info);

        device.IsLoading.Should().BeFalse();
    }

    [Fact]
    public void IosSimulatorDevice_IsLoading_CanBeSet()
    {
        var info = new SimulatorDeviceInfo(
            "ABC-123", "iPhone 15 Pro", "type", "runtime",
            EmulatorState.Running, "Booted");

        var device = new IosSimulatorDevice(info);
        device.IsLoading = true;

        device.IsLoading.Should().BeTrue();
    }

    [Fact]
    public void IosSimulatorDevice_RuntimeVersion_ExtractsFromRuntimeId()
    {
        var info = new SimulatorDeviceInfo(
            "ABC-123", "iPhone 15 Pro", "type",
            "com.apple.CoreSimulator.SimRuntime.iOS-17-2",
            EmulatorState.Running, "Booted");

        var device = new IosSimulatorDevice(info);

        device.RuntimeVersion.Should().Be("17.2");
    }

    [Fact]
    public void IosSimulatorDevice_RuntimeVersion_FallsBackToFullId()
    {
        var info = new SimulatorDeviceInfo(
            "ABC-123", "iPhone 15 Pro", "type",
            "unknown-runtime",
            EmulatorState.Running, "Booted");

        var device = new IosSimulatorDevice(info);

        device.RuntimeVersion.Should().Be("unknown-runtime");
    }

    [Fact]
    public void DeviceBase_IsLoading_NotifiesPropertyChanged()
    {
        var info = new SimulatorDeviceInfo(
            "ABC-123", "iPhone 15 Pro", "type", "runtime",
            EmulatorState.Running, "Booted");
        var device = new IosSimulatorDevice(info);

        var changed = new List<string>();
        device.PropertyChanged += (_, e) => changed.Add(e.PropertyName!);

        device.IsLoading = true;

        changed.Should().Contain(nameof(IosSimulatorDevice.IsLoading));
    }
}
