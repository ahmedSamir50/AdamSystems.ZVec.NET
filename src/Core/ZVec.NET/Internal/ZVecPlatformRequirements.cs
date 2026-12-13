using System.Runtime.InteropServices;

namespace ZVec.NET.Internal;

/// <summary>OS families used by the native platform-support matrix.</summary>
internal enum ZVecPlatformOs
{
    Windows,
    Linux,
    MacOS,
    Android,
    IOS,
    Unknown
}

/// <summary>Process architectures used by the native platform-support matrix.</summary>
internal enum ZVecPlatformArchitecture
{
    X64,
    Arm64,
    Unknown
}

/// <summary>
/// Enforces upstream ZVec platform constraints for index types before native calls.
/// </summary>
/// <remarks>
/// Single source of truth for the native build matrix in the upstream root <c>CMakeLists.txt</c>
/// (zvec <c>v0.9.0</c>):
/// <list type="bullet">
/// <item>RaBitQ: Windows x64, Linux/macOS x64+ARM64, Android/iOS ARM64. Stub libraries on
/// Windows ARM64, Android/iOS x64, and 32-bit platforms.</item>
/// <item>DiskANN: every 64-bit Windows/Linux/macOS/Android/iOS target (x64 or ARM64).</item>
/// </list>
/// </remarks>
internal static class ZVecPlatformRequirements
{
    /// <summary>RaBitQ support for an explicit OS/architecture pair (testable matrix).</summary>
    public static bool IsRabitqSupported(ZVecPlatformOs os, ZVecPlatformArchitecture arch) =>
        (os == ZVecPlatformOs.Windows && arch == ZVecPlatformArchitecture.X64)
        || ((os is ZVecPlatformOs.Linux or ZVecPlatformOs.MacOS)
            && arch is ZVecPlatformArchitecture.X64 or ZVecPlatformArchitecture.Arm64)
        || ((os is ZVecPlatformOs.Android or ZVecPlatformOs.IOS)
            && arch == ZVecPlatformArchitecture.Arm64);

    /// <summary>DiskANN support for an explicit OS/architecture pair (testable matrix).</summary>
    public static bool IsDiskAnnSupported(ZVecPlatformOs os, ZVecPlatformArchitecture arch) =>
        os is ZVecPlatformOs.Windows
            or ZVecPlatformOs.Linux
            or ZVecPlatformOs.MacOS
            or ZVecPlatformOs.Android
            or ZVecPlatformOs.IOS
        && arch is ZVecPlatformArchitecture.X64 or ZVecPlatformArchitecture.Arm64;

    /// <summary>OS family of the current process.</summary>
    public static ZVecPlatformOs CurrentOs
    {
        get
        {
            if (OperatingSystem.IsWindows()) return ZVecPlatformOs.Windows;
            // Check mobile OSes before Linux: .NET reports IsLinux() == true on Android.
            if (OperatingSystem.IsAndroid()) return ZVecPlatformOs.Android;
            if (OperatingSystem.IsIOS()) return ZVecPlatformOs.IOS;
            if (OperatingSystem.IsLinux()) return ZVecPlatformOs.Linux;
            if (OperatingSystem.IsMacOS()) return ZVecPlatformOs.MacOS;
            return ZVecPlatformOs.Unknown;
        }
    }

    /// <summary>Architecture of the current process.</summary>
    public static ZVecPlatformArchitecture CurrentArchitecture =>
        RuntimeInformation.ProcessArchitecture switch
        {
            Architecture.X64 => ZVecPlatformArchitecture.X64,
            Architecture.Arm64 => ZVecPlatformArchitecture.Arm64,
            _ => ZVecPlatformArchitecture.Unknown
        };

    /// <summary>
    /// Throws <see cref="PlatformNotSupportedException"/> when <paramref name="param"/>
    /// is not supported on the current OS/architecture.
    /// </summary>
    public static void ThrowIfUnsupported(ZVecIndexParam param)
    {
        ArgumentNullException.ThrowIfNull(param);

        switch (param)
        {
            case ZVecHnswRabitqIndexParam:
            case ZVecIvfRabitqIndexParam:
                if (!IsRabitqSupported(CurrentOs, CurrentArchitecture))
                {
                    throw new PlatformNotSupportedException(
                        ZVecDefaults.Errors.RabitqUnsupportedPlatform);
                }
                break;

            case ZVecDiskAnnIndexParam:
                if (!IsDiskAnnSupported(CurrentOs, CurrentArchitecture))
                {
                    throw new PlatformNotSupportedException(
                        ZVecDefaults.Errors.DiskAnnRequires64BitPlatform);
                }
                break;
        }
    }
}
