using System.Text.Json;
using EmulatorManager.Models;
using FluentAssertions;

namespace EmulatorManager.Tests;

public class SimulatorDeviceParsingTests
{
    private const string SampleDevicesJson = """
        {
          "devices": {
            "com.apple.CoreSimulator.SimRuntime.iOS-17-2": [
              {
                "udid": "A1B2C3D4-E5F6-7890-ABCD-EF1234567890",
                "name": "iPhone 15 Pro",
                "state": "Booted",
                "deviceTypeIdentifier": "com.apple.CoreSimulator.SimDeviceType.iPhone-15-Pro",
                "isAvailable": true
              },
              {
                "udid": "B2C3D4E5-F6A7-8901-BCDE-F12345678901",
                "name": "iPhone 15",
                "state": "Shutdown",
                "deviceTypeIdentifier": "com.apple.CoreSimulator.SimDeviceType.iPhone-15",
                "isAvailable": true
              }
            ],
            "com.apple.CoreSimulator.SimRuntime.iOS-16-4": [
              {
                "udid": "C3D4E5F6-A7B8-9012-CDEF-123456789012",
                "name": "iPhone 14",
                "state": "Shutdown",
                "deviceTypeIdentifier": "com.apple.CoreSimulator.SimDeviceType.iPhone-14",
                "isAvailable": false
              }
            ]
          }
        }
        """;

    private const string SampleRuntimesJson = """
        {
          "runtimes": [
            {
              "identifier": "com.apple.CoreSimulator.SimRuntime.iOS-17-2",
              "name": "iOS 17.2",
              "version": "17.2",
              "isAvailable": true
            },
            {
              "identifier": "com.apple.CoreSimulator.SimRuntime.iOS-16-4",
              "name": "iOS 16.4",
              "version": "16.4",
              "isAvailable": true
            }
          ]
        }
        """;

    [Fact]
    public void DeserializeDeviceList_ParsesAllDevicesAcrossRuntimes()
    {
        var result = JsonSerializer.Deserialize<SimulatorDeviceList>(SampleDevicesJson);

        result.Should().NotBeNull();
        result!.Devices.Should().HaveCount(2);

        var allDevices = result.Devices.Values.SelectMany(d => d).ToList();
        allDevices.Should().HaveCount(3);
    }

    [Fact]
    public void DeserializeDeviceList_ParsesBootedDevice()
    {
        var result = JsonSerializer.Deserialize<SimulatorDeviceList>(SampleDevicesJson)!;
        var allDevices = result.Devices.Values.SelectMany(d => d).ToList();

        var booted = allDevices.First(d => d.State == "Booted");
        booted.Name.Should().Be("iPhone 15 Pro");
        booted.Udid.Should().Be("A1B2C3D4-E5F6-7890-ABCD-EF1234567890");
        booted.DeviceTypeIdentifier.Should().Be("com.apple.CoreSimulator.SimDeviceType.iPhone-15-Pro");
        booted.IsAvailable.Should().BeTrue();
    }

    [Fact]
    public void DeserializeDeviceList_ParsesUnavailableDevice()
    {
        var result = JsonSerializer.Deserialize<SimulatorDeviceList>(SampleDevicesJson)!;
        var allDevices = result.Devices.Values.SelectMany(d => d).ToList();

        var unavailable = allDevices.First(d => !d.IsAvailable);
        unavailable.Name.Should().Be("iPhone 14");
        unavailable.IsAvailable.Should().BeFalse();
    }

    [Fact]
    public void DeserializeRuntimes_ParsesAllRuntimes()
    {
        var result = JsonSerializer.Deserialize<SimulatorRuntimesList>(SampleRuntimesJson);

        result.Should().NotBeNull();
        result!.Runtimes.Should().HaveCount(2);
    }

    [Fact]
    public void DeserializeRuntimes_ParsesRuntimeFields()
    {
        var result = JsonSerializer.Deserialize<SimulatorRuntimesList>(SampleRuntimesJson)!;

        var latest = result.Runtimes.First();
        latest.Identifier.Should().Be("com.apple.CoreSimulator.SimRuntime.iOS-17-2");
        latest.Name.Should().Be("iOS 17.2");
        latest.Version.Should().Be("17.2");
        latest.IsAvailable.Should().BeTrue();
    }

    [Fact]
    public void MapToSimulatorDeviceInfo_BootedStateBecomesRunning()
    {
        var json = new SimulatorDeviceJson
        {
            Udid = "ABC-123",
            Name = "iPhone 15 Pro",
            State = "Booted",
            DeviceTypeIdentifier = "com.apple.CoreSimulator.SimDeviceType.iPhone-15-Pro",
            IsAvailable = true
        };

        var info = MapJsonToDeviceInfo(json, "com.apple.CoreSimulator.SimRuntime.iOS-17-2");

        info.State.Should().Be(EmulatorState.Running);
        info.RawState.Should().Be("Booted");
        info.Udid.Should().Be("ABC-123");
        info.Name.Should().Be("iPhone 15 Pro");
        info.RuntimeId.Should().Be("com.apple.CoreSimulator.SimRuntime.iOS-17-2");
    }

    [Fact]
    public void MapToSimulatorDeviceInfo_ShutdownStateBecomesOffline()
    {
        var json = new SimulatorDeviceJson
        {
            Udid = "DEF-456",
            Name = "iPhone 15",
            State = "Shutdown",
            DeviceTypeIdentifier = "com.apple.CoreSimulator.SimDeviceType.iPhone-15",
            IsAvailable = true
        };

        var info = MapJsonToDeviceInfo(json, "com.apple.CoreSimulator.SimRuntime.iOS-17-2");

        info.State.Should().Be(EmulatorState.Offline);
    }

    [Fact]
    public void MapToSimulatorDeviceInfo_UnknownStateBecomesUnknown()
    {
        var json = new SimulatorDeviceJson
        {
            Udid = "GHI-789",
            Name = "iPhone 14",
            State = "Creating",
            DeviceTypeIdentifier = "com.apple.CoreSimulator.SimDeviceType.iPhone-14",
            IsAvailable = true
        };

        var info = MapJsonToDeviceInfo(json, "com.apple.CoreSimulator.SimRuntime.iOS-16-4");

        info.State.Should().Be(EmulatorState.Unknown);
    }

    [Fact]
    public void SimulatorDeviceInfo_ToString_ContainsNameAndUdid()
    {
        var info = new SimulatorDeviceInfo(
            "ABC-123", "iPhone 15 Pro",
            "com.apple.CoreSimulator.SimDeviceType.iPhone-15-Pro",
            "com.apple.CoreSimulator.SimRuntime.iOS-17-2",
            EmulatorState.Running, "Booted");

        info.ToString().Should().Contain("iPhone 15 Pro");
        info.ToString().Should().Contain("ABC-123");
        info.ToString().Should().Contain("Booted");
    }

    [Fact]
    public void SimulatorDeviceInfo_RecordEquality_WorksCorrectly()
    {
        var a = new SimulatorDeviceInfo("ABC", "iPhone", "type", "runtime", EmulatorState.Running, "Booted");
        var b = new SimulatorDeviceInfo("ABC", "iPhone", "type", "runtime", EmulatorState.Running, "Booted");
        var c = new SimulatorDeviceInfo("DEF", "iPhone", "type", "runtime", EmulatorState.Running, "Booted");

        a.Should().Be(b);
        a.Should().NotBe(c);
    }

    /// <summary>
    /// This is the mapping logic that SimulatorService.GetDevices() will use.
    /// Testing it here in isolation from shell execution.
    /// </summary>
    internal static SimulatorDeviceInfo MapJsonToDeviceInfo(SimulatorDeviceJson json, string runtimeId)
    {
        var state = json.State switch
        {
            "Booted" => EmulatorState.Running,
            "Shutdown" => EmulatorState.Offline,
            "Shutting Down" => EmulatorState.Offline,
            _ => EmulatorState.Unknown
        };

        return new SimulatorDeviceInfo(
            Udid: json.Udid,
            Name: json.Name,
            DeviceTypeId: json.DeviceTypeIdentifier,
            RuntimeId: runtimeId,
            State: state,
            RawState: json.State);
    }
}
