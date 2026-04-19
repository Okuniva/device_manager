using EmulatorManager.Models;
using FluentAssertions;

namespace EmulatorManager.Tests;

public class IosSimulatorDeviceTests
{
    [Theory]
    [InlineData("com.apple.CoreSimulator.SimRuntime.iOS-17-2", "17.2")]
    [InlineData("com.apple.CoreSimulator.SimRuntime.iOS-16-4", "16.4")]
    [InlineData("com.apple.CoreSimulator.SimRuntime.iOS-18-0", "18.0")]
    public void RuntimeVersion_ExtractsFromStandardRuntimeIds(string runtimeId, string expected)
    {
        var info = new SimulatorDeviceInfo("id", "name", "type", runtimeId, EmulatorState.Running, "Booted");
        var device = new IosSimulatorDevice(info);

        device.RuntimeVersion.Should().Be(expected);
    }

    [Fact]
    public void RuntimeVersion_FallsBackForNonStandardRuntimeId()
    {
        var info = new SimulatorDeviceInfo("id", "name", "type", "custom-runtime", EmulatorState.Running, "Booted");
        var device = new IosSimulatorDevice(info);

        device.RuntimeVersion.Should().Be("custom-runtime");
    }

    [Fact]
    public void State_MatchesSimInfoState()
    {
        var info = new SimulatorDeviceInfo("id", "name", "type", "runtime", EmulatorState.Offline, "Shutdown");
        var device = new IosSimulatorDevice(info);

        device.State.Should().Be(EmulatorState.Offline);
        device.IsOnline.Should().BeFalse();
    }

    [Fact]
    public void IsPending_InheritedFromBase_DefaultsFalse()
    {
        var info = new SimulatorDeviceInfo("id", "name", "type", "runtime", EmulatorState.Running, "Booted");
        var device = new IosSimulatorDevice(info);

        device.IsPending.Should().BeFalse();
    }

    [Fact]
    public void IsPending_CanBeSet()
    {
        var info = new SimulatorDeviceInfo("id", "name", "type", "runtime", EmulatorState.Running, "Booted");
        var device = new IosSimulatorDevice(info);

        device.IsPending = true;

        device.IsPending.Should().BeTrue();
    }

    [Fact]
    public void SimInfo_IsAccessible()
    {
        var info = new SimulatorDeviceInfo("ABC", "iPhone 15", "type-id", "runtime-id", EmulatorState.Running, "Booted");
        var device = new IosSimulatorDevice(info);

        device.SimInfo.Should().BeSameAs(info);
        device.SimInfo.Udid.Should().Be("ABC");
        device.SimInfo.Name.Should().Be("iPhone 15");
        device.SimInfo.DeviceTypeId.Should().Be("type-id");
        device.SimInfo.RuntimeId.Should().Be("runtime-id");
    }
}
