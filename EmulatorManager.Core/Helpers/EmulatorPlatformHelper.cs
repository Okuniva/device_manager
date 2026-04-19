using System.IO;
using System.Runtime.InteropServices;

namespace EmulatorManager.Helpers;

public static class EmulatorPlatformHelper
{
    public static string GetProcessorType()
    {
        return RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.Arm64 => "arm64-v8a",
            Architecture.X64 => "x86_64",
            Architecture.X86 => "x86_64",
            _ => "x86_64"
        };
    }

    public static string GetProcessorTypeForCpuArchitecture()
    {
        return RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.Arm64 => "arm64",
            Architecture.X64 => "x86_64",
            Architecture.X86 => "x86_64",
            _ => "x86_64"
        };
    }

    public static string GetImageSystemDirectory(int androidVersion) =>
        $"system-images{Path.DirectorySeparatorChar}android-{androidVersion}{Path.DirectorySeparatorChar}google_apis_playstore{Path.DirectorySeparatorChar}{GetProcessorType()}{Path.DirectorySeparatorChar}";

    public static string GetSystemImagePackage(int androidVersion) =>
        $"system-images;android-{androidVersion};google_apis_playstore;{GetProcessorType()}";
}
