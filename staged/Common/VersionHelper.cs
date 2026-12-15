using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>Managed port of the Windows version helpers in Common/VersionHelper.pas.</summary>
public static class VersionHelper
{
    private const byte VerNtWorkstation = 1;
    private const int SmServerR2 = 89;
    private const ushort ProcessorArchitectureAmd64 = 9;
    private const ushort ProcessorArchitectureIa64 = 6;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
    private struct OsVersionInfoEx
    {
        public uint Size;
        public uint MajorVersion;
        public uint MinorVersion;
        public uint BuildNumber;
        public uint PlatformId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string ServicePack;
        public ushort ServicePackMajor;
        public ushort ServicePackMinor;
        public ushort SuiteMask;
        public byte ProductType;
        public byte Reserved;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SystemInfo
    {
        public ushort ProcessorArchitecture;
        public ushort Reserved;
        public uint PageSize;
        public nint MinimumApplicationAddress;
        public nint MaximumApplicationAddress;
        public nuint ActiveProcessorMask;
        public uint NumberOfProcessors;
        public uint ProcessorType;
        public uint AllocationGranularity;
        public ushort ProcessorLevel;
        public ushort ProcessorRevision;
    }

    [DllImport("ntdll.dll", CharSet = CharSet.Unicode)]
    private static extern int RtlGetVersion(ref OsVersionInfoEx versionInfo);

    [DllImport("kernel32.dll")]
    private static extern void GetNativeSystemInfo(out SystemInfo systemInfo);

    [DllImport("kernel32.dll")]
    private static extern void GetSystemInfo(out SystemInfo systemInfo);

    [DllImport("kernel32.dll")]
    private static extern nint GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWow64Process(nint process, [MarshalAs(UnmanagedType.Bool)] out bool wow64Process);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    private static bool TryGetVersion(out OsVersionInfoEx version)
    {
        version = new OsVersionInfoEx
        {
            Size = (uint)Marshal.SizeOf<OsVersionInfoEx>(),
            ServicePack = string.Empty
        };

        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            return RtlGetVersion(ref version) == 0;
        }
        catch (DllNotFoundException)
        {
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    private static bool IsVersionOrGreater(uint major, uint minor, ushort servicePackMajor)
    {
        if (!TryGetVersion(out OsVersionInfoEx version))
            return false;

        return version.MajorVersion > major ||
               (version.MajorVersion == major &&
                (version.MinorVersion > minor ||
                 (version.MinorVersion == minor && version.ServicePackMajor >= servicePackMajor)));
    }

    public static bool IsWindowsXpOrGreater() => IsVersionOrGreater(5, 1, 0);
    public static bool IsWindowsXpSp1OrGreater() => IsVersionOrGreater(5, 1, 1);
    public static bool IsWindowsXpSp2OrGreater() => IsVersionOrGreater(5, 1, 2);
    public static bool IsWindowsXpSp3OrGreater() => IsVersionOrGreater(5, 1, 3);
    public static bool IsWindowsVistaOrGreater() => IsVersionOrGreater(6, 0, 0);
    public static bool IsWindowsVistaSp1OrGreater() => IsVersionOrGreater(6, 0, 1);
    public static bool IsWindowsVistaSp2OrGreater() => IsVersionOrGreater(6, 0, 2);
    public static bool IsWindows7OrGreater() => IsVersionOrGreater(6, 1, 0);
    public static bool IsWindows7Sp1OrGreater() => IsVersionOrGreater(6, 1, 1);
    public static bool IsWindows8OrGreater() => IsVersionOrGreater(6, 2, 0);
    public static bool IsWindows8Point1OrGreater() => IsVersionOrGreater(6, 3, 0);
    public static bool IsWindows10OrGreater() => IsVersionOrGreater(10, 0, 0);

    public static bool IsWindowsServer() =>
        TryGetVersion(out OsVersionInfoEx version) && version.ProductType != VerNtWorkstation;

    /// <summary>Matches the legacy 32-bit Delphi helper: WOW64 on AMD64 or IA64.</summary>
    public static bool IsWin64()
    {
        if (!OperatingSystem.IsWindows())
            return false;

        try
        {
            if (!IsWow64Process(GetCurrentProcess(), out bool isWow64) || !isWow64)
                return false;

            GetNativeSystemInfo(out SystemInfo systemInfo);
            return systemInfo.ProcessorArchitecture is ProcessorArchitectureAmd64 or ProcessorArchitectureIa64;
        }
        catch (DllNotFoundException)
        {
            return false;
        }
        catch (EntryPointNotFoundException)
        {
            return false;
        }
    }

    /// <summary>Formats the OS name and version using the legacy Delphi resource-string layout.</summary>
    public static string GetOSString()
    {
        if (!TryGetVersion(out OsVersionInfoEx version))
            return "Unknow windows";

        string osName = GetLegacyOsName(version);
        string edition = IsWin64() ? "64-bit Edition" : "32-bit Edition";
        return version.ServicePackMajor != 0 && version.MajorVersion < 10
            ? $"{osName} Service Pack {version.ServicePackMajor} (Version {version.MajorVersion}.{version.MinorVersion}, Build {version.BuildNumber}, {edition})"
            : $"{osName} (Version {version.MajorVersion}.{version.MinorVersion}, Build {version.BuildNumber}, {edition})";
    }

    private static string GetLegacyOsName(OsVersionInfoEx version)
    {
        if (version.MajorVersion == 10)
            return "Windows 10";

        if (version.MajorVersion == 6)
        {
            return version.MinorVersion switch
            {
                0 => version.ProductType == VerNtWorkstation ? "Windows Vista" : "Windows Server 2008",
                1 => version.ProductType == VerNtWorkstation ? "Windows 7" : "Windows Server 2008 R2",
                2 => "Windows 8",
                _ => "Windows"
            };
        }

        if (version.MajorVersion == 5)
        {
            return version.MinorVersion switch
            {
                0 => "Windows 2000",
                // Preserve the source unit's legacy 5.1 label.
                1 => "Windows Server 2008 R2",
                2 => GetWindowsServer2003OrXpName(version),
                _ => "Windows"
            };
        }

        return "Windows";
    }

    private static string GetWindowsServer2003OrXpName(OsVersionInfoEx version)
    {
        if (!OperatingSystem.IsWindows())
            return "Windows 2003";

        try
        {
            GetNativeSystemInfo(out SystemInfo systemInfo);
            if (version.ProductType == VerNtWorkstation &&
                systemInfo.ProcessorArchitecture == ProcessorArchitectureAmd64)
                return "Windows XP";

            return GetSystemMetrics(SmServerR2) == 0 ? "Windows 2003" : "Windows Server 2003 R2";
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            GetSystemInfo(out SystemInfo systemInfo);
            if (version.ProductType == VerNtWorkstation &&
                systemInfo.ProcessorArchitecture == ProcessorArchitectureAmd64)
                return "Windows XP";
            return "Windows 2003";
        }
    }
}
