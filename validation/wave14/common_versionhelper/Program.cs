using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

if (!OperatingSystem.IsWindows())
    throw new PlatformNotSupportedException("VersionHelper validation requires Windows.");

Check(TryGetNativeVersion(out NativeOsVersionInfoEx native), "RtlGetVersion succeeds");

static bool AtLeast(NativeOsVersionInfoEx version, uint major, uint minor, ushort servicePackMajor) =>
    version.MajorVersion > major ||
    (version.MajorVersion == major &&
     (version.MinorVersion > minor ||
      (version.MinorVersion == minor && version.ServicePackMajor >= servicePackMajor)));

Check(VersionHelper.IsWindowsXpOrGreater() == AtLeast(native, 5, 1, 0), "Windows XP threshold");
Check(VersionHelper.IsWindowsXpSp1OrGreater() == AtLeast(native, 5, 1, 1), "Windows XP SP1 threshold");
Check(VersionHelper.IsWindowsXpSp2OrGreater() == AtLeast(native, 5, 1, 2), "Windows XP SP2 threshold");
Check(VersionHelper.IsWindowsXpSp3OrGreater() == AtLeast(native, 5, 1, 3), "Windows XP SP3 threshold");
Check(VersionHelper.IsWindowsVistaOrGreater() == AtLeast(native, 6, 0, 0), "Windows Vista threshold");
Check(VersionHelper.IsWindowsVistaSp1OrGreater() == AtLeast(native, 6, 0, 1), "Windows Vista SP1 threshold");
Check(VersionHelper.IsWindowsVistaSp2OrGreater() == AtLeast(native, 6, 0, 2), "Windows Vista SP2 threshold");
Check(VersionHelper.IsWindows7OrGreater() == AtLeast(native, 6, 1, 0), "Windows 7 threshold");
Check(VersionHelper.IsWindows7Sp1OrGreater() == AtLeast(native, 6, 1, 1), "Windows 7 SP1 threshold");
Check(VersionHelper.IsWindows8OrGreater() == AtLeast(native, 6, 2, 0), "Windows 8 threshold");
Check(VersionHelper.IsWindows8Point1OrGreater() == AtLeast(native, 6, 3, 0), "Windows 8.1 threshold");
Check(VersionHelper.IsWindows10OrGreater() == AtLeast(native, 10, 0, 0), "Windows 10 threshold");
Check(VersionHelper.IsWindowsServer() == (native.ProductType != 1), "server/workstation product type");
Check(VersionHelper.IsWin64() == IsLegacyDelphiWin64(),
    "IsWin64 follows Delphi's WOW64 plus AMD64/IA64 detection");

string osText = VersionHelper.GetOSString();
string edition = VersionHelper.IsWin64() ? "64-bit Edition" : "32-bit Edition";
string formattedVersion = $"Version {native.MajorVersion}.{native.MinorVersion}, Build {native.BuildNumber}, {edition}";
Check(osText.Contains(formattedVersion, StringComparison.Ordinal), "OS string includes native version, build, and edition");
Check(osText.StartsWith("Windows", StringComparison.Ordinal), "OS string resolves a Windows name");
if (native.ServicePackMajor != 0 && native.MajorVersion < 10)
    Check(osText.Contains($"Service Pack {native.ServicePackMajor} ({formattedVersion})", StringComparison.Ordinal), "service-pack format");
else
    Check(osText.EndsWith($"({formattedVersion})", StringComparison.Ordinal), "non-service-pack format");

Console.WriteLine("Common VersionHelper Release checks passed.");

static bool IsLegacyDelphiWin64()
{
    if (!NativeMethods.IsWow64Process(NativeMethods.GetCurrentProcess(), out bool isWow64) || !isWow64)
        return false;
    NativeMethods.GetNativeSystemInfo(out NativeSystemInfo systemInfo);
    return systemInfo.ProcessorArchitecture is 9 or 6;
}

static bool TryGetNativeVersion(out NativeOsVersionInfoEx version)
{
    version = new NativeOsVersionInfoEx
    {
        Size = (uint)Marshal.SizeOf<NativeOsVersionInfoEx>(),
        ServicePack = string.Empty
    };
    return NativeMethods.RtlGetVersion(ref version) == 0;
}

[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
struct NativeOsVersionInfoEx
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
struct NativeSystemInfo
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

static class NativeMethods
{
    [DllImport("ntdll.dll", CharSet = CharSet.Unicode)]
    internal static extern int RtlGetVersion(ref NativeOsVersionInfoEx versionInfo);

    [DllImport("kernel32.dll")]
    internal static extern nint GetCurrentProcess();

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static extern bool IsWow64Process(nint process, [MarshalAs(UnmanagedType.Bool)] out bool wow64Process);

    [DllImport("kernel32.dll")]
    internal static extern void GetNativeSystemInfo(out NativeSystemInfo systemInfo);
}
