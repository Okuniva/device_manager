# ProcessRunner

Complete process execution utilities moved from PuffinDom project.

## Overview

This implementation provides robust external process execution with:
- ✅ Output streaming (stdout/stderr)
- ✅ Timeout support
- ✅ Cancellation token support
- ✅ Real-time output handling
- ✅ Comprehensive error handling
- ✅ Cross-platform support (Windows, macOS, Linux)
- ✅ Logging integration

## Components

### 1. ExternalProgramRunner
Main entry point for executing external programs.

```csharp
using EmulatorManager.Utils.ProcessRunner;

// Simple execution
var result = ExternalProgramRunner.Run(
    path: "adb",
    arguments: "devices -l",
    message: "Listing ADB devices"
);

// With timeout and cancellation
var cts = new CancellationTokenSource();
var result = ExternalProgramRunner.Run(
    path: "emulator",
    arguments: "-avd Pixel_5",
    timeout: TimeSpan.FromMinutes(2),
    cancellationToken: cts.Token,
    waitForExit: false,  // Don't wait for completion
    message: "Starting emulator"
);

// With output handling
var result = ExternalProgramRunner.Run(
    path: "adb",
    arguments: "shell getprop sys.boot_completed",
    handleOutput: output => 
    {
        Console.WriteLine($"Got: {output.Data}");
        return true; // Continue processing
    }
);

// With input (stdin)
var result = ExternalProgramRunner.RunWithInput(
    input: "some data",
    path: "command",
    arguments: "args"
);
```

### 2. ProcessResult
Contains execution results.

```csharp
ProcessResult result = ExternalProgramRunner.Run(...);

// Check success
if (result.IsSuccess) 
{
    Console.WriteLine($"Exit Code: {result.ExitCode}");
    Console.WriteLine($"Duration: {result.Elapsed}");
    Console.WriteLine($"Output: {result.Output}");
}

// Get stdout only
foreach (var line in result.GetOutput())
{
    Console.WriteLine(line);
}

// Get stderr only
foreach (var line in result.GetErrorOutput())
{
    Console.WriteLine(line);
}
```

### 3. ProcessExtensions
Extension methods for `ProcessStartInfo`.

```csharp
var psi = new ProcessStartInfo
{
    FileName = "adb",
    Arguments = "devices"
};

// Execute with options
var result = psi.Run(
    collectOutput: true,
    log: true,
    timeout: TimeSpan.FromSeconds(30)
);
```

### 4. ProcessOutput
Represents a single output line.

```csharp
public class ProcessOutput
{
    public string Data { get; }      // The actual output line
    public bool IsError { get; }     // True if from stderr
}
```

### 5. ProcessResultException
Exception thrown on process failure.

```csharp
try
{
    var result = ExternalProgramRunner.Run(..., assert: true);
}
catch (ProcessResultException ex)
{
    Console.WriteLine($"Exit code: {ex.ExitCode}");
    Console.WriteLine($"Output: {ex.ProcessResult.Output}");
}
```

## Usage Examples

### Example 1: Simple ADB Command

```csharp
var result = ExternalProgramRunner.Run(
    path: "adb",
    arguments: "devices -l",
    message: "Get ADB devices"
);

if (result.IsSuccess)
{
    foreach (var line in result.GetOutput())
    {
        Console.WriteLine(line);
    }
}
```

### Example 2: Start Emulator (Non-blocking)

```csharp
var result = ExternalProgramRunner.Run(
    path: "/Users/user/Library/Android/sdk/emulator/emulator",
    arguments: "-avd Pixel_5",
    waitForExit: false,  // Don't wait - emulator runs indefinitely
    assert: false,       // Don't throw on non-zero exit
    message: "Starting emulator"
);
```

### Example 3: Check Boot Status with Timeout

```csharp
try
{
    var result = ExternalProgramRunner.Run(
        path: "adb",
        arguments: "-s emulator-5554 shell getprop sys.boot_completed",
        timeout: TimeSpan.FromSeconds(5),
        message: "Check boot status"
    );

    bool bootCompleted = result.Output.Trim() == "1";
}
catch (ProcessResultException ex)
{
    Console.WriteLine($"Timeout or error: {ex.Message}");
}
```

### Example 4: Stream Output in Real-time

```csharp
var result = ExternalProgramRunner.Run(
    path: "adb",
    arguments: "logcat",
    handleOutput: output => 
    {
        // Process each line as it arrives
        if (output.IsError)
            Console.WriteLine($"ERROR: {output.Data}");
        else
            Console.WriteLine($"INFO: {output.Data}");
        
        // Return false to stop processing
        return !output.Data.Contains("FATAL");
    },
    collectOutput: false  // Don't store in memory
);
```

### Example 5: With Cancellation

```csharp
var cts = new CancellationTokenSource();

// Cancel after 30 seconds
cts.CancelAfter(TimeSpan.FromSeconds(30));

var result = ExternalProgramRunner.Run(
    path: "long-running-command",
    cancellationToken: cts.Token,
    message: "Long operation"
);
```

## Integration with AdbService

Here's how to use ProcessRunner in the AdbService:

```csharp
public async Task<List<AdbDeviceInfo>> GetDevicesAsync()
{
    var result = ExternalProgramRunner.Run(
        path: _adbPath,
        arguments: "devices -l",
        assert: false,  // Don't throw on error
        log: true,
        message: "List ADB devices"
    );

    if (!result.IsSuccess)
        return new List<AdbDeviceInfo>();

    // Parse output
    var devices = new List<AdbDeviceInfo>();
    foreach (var line in result.GetOutput().Skip(1)) // Skip header
    {
        // Parse device line...
    }

    return devices;
}
```

## Key Features

### Automatic Command Resolution
- Searches for `.exe` extension on Windows
- Handles commands with/without extensions
- Uses `where` command on Windows to find executables in PATH

### Cross-Platform Support
```csharp
// Works on all platforms
ExternalProgramRunner.Run("adb", "devices");

// Automatically handled:
// - Windows: adb.exe
// - macOS/Linux: adb
```

### Logging Integration
All process output is automatically logged to `LogStore.Instance`.

### Timeout Handling
```csharp
// Default timeout: 5 minutes
ExternalProgramRunner.Run("command");

// Custom timeout
ExternalProgramRunner.Run("command", timeout: TimeSpan.FromSeconds(30));
```

### Error Handling
```csharp
// Throw on error (default)
ExternalProgramRunner.Run("command", assert: true);

// Return result without throwing
var result = ExternalProgramRunner.Run("command", assert: false);
if (!result.IsSuccess)
{
    Console.WriteLine($"Failed with exit code: {result.ExitCode}");
}
```

## Differences from PuffinDom Version

1. **Logging**: Uses `LogStore.Instance` instead of `PuffinDom.Tools.Logging.Log`
2. **Extensions**: Removed dependency on `PuffinDom.Tools.Extensions`
3. **OS Detection**: Uses `RuntimeInformation.IsOSPlatform()` instead of `RunningOSTools`
4. **Simplified**: Removed unused threading utilities

## Source

Migrated from: `PuffinDom.Tools.ExternalApplicationsTools`
