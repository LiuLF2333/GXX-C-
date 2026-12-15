using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>OS data needed to reproduce Common/Share.pas GetWindowsVersion formatting.</summary>
public readonly record struct ShareOsVersionInfo(
    uint MajorVersion,
    uint MinorVersion,
    uint BuildNumber,
    uint PlatformId,
    string ServicePack,
    ushort SuiteMask,
    byte ProductType);

/// <summary>
/// Windows-version query boundary. It keeps the legacy text formatter testable while
/// the default implementation uses GetVersionExA and the same optional registry probes.
/// </summary>
public interface IShareWindowsVersionProvider
{
    bool TryGetExtendedVersion(out ShareOsVersionInfo version);
    bool TryGetBaseVersion(out ShareOsVersionInfo version);
    string? ReadLegacyProductType();
    bool HasHotfix(string registrySubKey);
}

/// <summary>Managed port of the public helpers in Common/Share.pas.</summary>
public static class Share
{
    private const uint VER_PLATFORM_WIN32S = 0;
    private const uint VER_PLATFORM_WIN32_WINDOWS = 1;
    private const uint VER_PLATFORM_WIN32_NT = 2;

    private const byte VER_NT_WORKSTATION = 1;
    private const byte VER_NT_SERVER = 3;

    private const ushort VER_SUITE_ENTERPRISE = 0x0002;
    private const ushort VER_SUITE_DATACENTER = 0x0080;
    private const ushort VER_SUITE_PERSONAL = 0x0200;
    private const ushort VER_SUITE_BLADE = 0x0400;

    private const string ProductOptionsKey = @"SYSTEM\CurrentControlSet\Control\ProductOptions";
    private const string Nt4Sp6HotfixKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Hotfix\Q246009";

    /// <summary>
    /// Converts four dot-separated components into the little-endian 32-bit integer
    /// used by Delphi MakeLong(MakeWord(A,B), MakeWord(C,D)). Malformed nonempty
    /// octets become zero and numeric values narrow to their low byte, matching the source.
    /// </summary>
    public static int MakeIPToInt(string? ipAddress)
    {
        string remainder = ipAddress ?? string.Empty;
        string aText = TakeDelimitedPart(ref remainder);
        remainder = remainder.Trim(); // Delphi trims only the returned remainder, not the token.
        string bText = TakeDelimitedPart(ref remainder);
        remainder = remainder.Trim();
        string cText = TakeDelimitedPart(ref remainder);
        string dText = remainder.Trim();

        if (aText.Length == 0 || bText.Length == 0 || cText.Length == 0 || dText.Length == 0)
            return -1;

        byte a = unchecked((byte)ParseLegacyInteger(aText));
        byte b = unchecked((byte)ParseLegacyInteger(bText));
        byte c = unchecked((byte)ParseLegacyInteger(cText));
        byte d = unchecked((byte)ParseLegacyInteger(dText));
        return unchecked((int)((uint)a | ((uint)b << 8) | ((uint)c << 16) | ((uint)d << 24)));
    }

    /// <summary>Reverses MakeIPToInt's little-endian byte ordering.</summary>
    public static string MakeIntToIP(int ipAddress)
    {
        uint value = unchecked((uint)ipAddress);
        return string.Create(CultureInfo.InvariantCulture, $"{(byte)value}.{(byte)(value >> 8)}.{(byte)(value >> 16)}.{(byte)(value >> 24)}");
    }

    /// <summary>Returns the legacy Share.pas Windows label, including its historical naming quirks.</summary>
    public static string GetWindowsVersion() => GetWindowsVersion(WindowsVersionProvider.Instance);

    /// <summary>Formats version data using the original Share.pas platform/product rules.</summary>
    public static string GetWindowsVersion(IShareWindowsVersionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        string result = "Microsoft Windows";
        bool extended = provider.TryGetExtendedVersion(out ShareOsVersionInfo version);
        if (!extended)
            _ = provider.TryGetBaseVersion(out version);

        switch (version.PlatformId)
        {
            case VER_PLATFORM_WIN32S:
                result += FormattableString.Invariant($" {version.MajorVersion}.{version.MinorVersion}");
                break;

            case VER_PLATFORM_WIN32_WINDOWS:
                if (version.MajorVersion == 4 && version.MinorVersion == 0)
                {
                    result += " 95";
                    if (version.ServicePack.Length > 1 && version.ServicePack[1] is 'B' or 'C') result += " OSR2";
                }
                else if (version.MajorVersion == 4 && version.MinorVersion == 10)
                {
                    result += " 98";
                    if (version.ServicePack.Length > 1 && version.ServicePack[1] == 'A') result += " Second Edition";
                }
                else if (version.MajorVersion == 4 && version.MinorVersion == 90)
                {
                    result += " Millenium Edition";
                }
                break;

            case VER_PLATFORM_WIN32_NT:
                AppendNtReleaseName(ref result, version);
                if (extended)
                    AppendExtendedProductName(ref result, version);
                else
                    AppendRegistryProductName(ref result, provider.ReadLegacyProductType());

                result += " " + version.ServicePack;
                if (version.MajorVersion == 4 && version.ServicePack.Equals("Service Pack 6", StringComparison.OrdinalIgnoreCase) &&
                    provider.HasHotfix(Nt4Sp6HotfixKey))
                    result += "a";

                result += FormattableString.Invariant($" (Build {version.BuildNumber & 0xFFFF})");
                break;
        }

        return result;
    }

    private static string TakeDelimitedPart(ref string remainder)
    {
        // HUtil32.GetValidStr3 skips any run of leading delimiters, returns the next
        // token, and leaves everything after the first following delimiter as remainder.
        int first = 0;
        while (first < remainder.Length && remainder[first] == '.') first++;
        remainder = remainder[first..];
        int separator = remainder.IndexOf('.');
        if (separator < 0)
        {
            string onlyPart = remainder;
            remainder = string.Empty;
            return onlyPart;
        }

        string part = remainder[..separator];
        remainder = remainder[(separator + 1)..];
        return part;
    }

    private static long ParseLegacyInteger(string text)
    {
        if (text.Length == 0 || !(char.IsAsciiDigit(text[0]) || text[0] is '+' or '-')) return 0;
        return long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long value) ? value : 0;
    }

    private static void AppendNtReleaseName(ref string result, ShareOsVersionInfo version)
    {
        switch (version.MajorVersion)
        {
            case 3:
            case 4:
                result += FormattableString.Invariant($" NT {version.MajorVersion}.{version.MinorVersion}");
                break;
            case 5:
                if (version.MinorVersion == 0) result += " 2000";
                else if (version.MinorVersion == 1) result += " XP";
                else if (version.MinorVersion == 2) result += " 2003 Server";
                break;
            case 6:
                result += " Vista";
                break;
        }
    }

    private static void AppendExtendedProductName(ref string result, ShareOsVersionInfo version)
    {
        if (version.ProductType == VER_NT_WORKSTATION)
        {
            if (version.MajorVersion == 4) result += " Workstation";
            else if ((version.SuiteMask & VER_SUITE_PERSONAL) != 0) result += " Home Edition";
            else result += " Professional";
        }
        else if (version.ProductType == VER_NT_SERVER)
        {
            if (version.MajorVersion == 5 && version.MinorVersion == 2)
            {
                if ((version.SuiteMask & VER_SUITE_DATACENTER) != 0) result += " Datacenter Edition";
                else if ((version.SuiteMask & VER_SUITE_ENTERPRISE) != 0) result += " Enterprise Edition";
                else if ((version.SuiteMask & VER_SUITE_BLADE) != 0) result += " Web Edition";
                else result += " Standard Edition";
            }
            else if (version.MajorVersion == 5 && version.MinorVersion == 0)
            {
                if ((version.SuiteMask & VER_SUITE_DATACENTER) != 0) result += " Datacenter Server";
                else if ((version.SuiteMask & VER_SUITE_ENTERPRISE) != 0) result += " Advanced Server";
                else result += " Server";
            }
            else
            {
                result += " Server";
                if ((version.SuiteMask & VER_SUITE_ENTERPRISE) != 0) result += " Enterprise Edition";
            }
        }
    }

    private static void AppendRegistryProductName(ref string result, string? productType)
    {
        if (productType is null) return;
        if (productType.Equals("WinNT", StringComparison.OrdinalIgnoreCase)) result += " Workstation";
        else if (productType.Equals("LanManNT", StringComparison.OrdinalIgnoreCase)) result += " Server";
        else if (productType.Equals("ServerNT", StringComparison.OrdinalIgnoreCase)) result += " Advance Server";
    }

    /// <summary>Implementation-only TIPaddr record (A/B/C/D at bytes 0..3, Port at 4).</summary>
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    internal struct TIPaddr
    {
        public byte A;
        public byte B;
        public byte C;
        public byte D;
        public int Port;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Ansi)]
    internal struct OsVersionInfoExA
    {
        public uint Size, MajorVersion, MinorVersion, BuildNumber, PlatformId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string ServicePack;
        public ushort ServicePackMajor, ServicePackMinor, SuiteMask;
        public byte ProductType, Reserved;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Unicode)]
    internal struct OsVersionInfoExW
    {
        public uint Size, MajorVersion, MinorVersion, BuildNumber, PlatformId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string ServicePack;
        public ushort ServicePackMajor, ServicePackMinor, SuiteMask;
        public byte ProductType, Reserved;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 4, CharSet = CharSet.Ansi)]
    internal struct OsVersionInfoA
    {
        public uint Size, MajorVersion, MinorVersion, BuildNumber, PlatformId;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string ServicePack;
    }

    private sealed class WindowsVersionProvider : IShareWindowsVersionProvider
    {
        internal static readonly WindowsVersionProvider Instance = new();

        public bool TryGetExtendedVersion(out ShareOsVersionInfo version)
        {
            version = default;
            if (!OperatingSystem.IsWindows()) return false;
            var native = new OsVersionInfoExA { Size = (uint)Marshal.SizeOf<OsVersionInfoExA>(), ServicePack = string.Empty };
            try
            {
                bool ok = GetVersionExA(ref native);
                version = Convert(native.MajorVersion, native.MinorVersion, native.BuildNumber, native.PlatformId,
                    native.ServicePack, native.SuiteMask, native.ProductType);
                return ok;
            }
            catch (EntryPointNotFoundException) { return false; }
        }

        public bool TryGetBaseVersion(out ShareOsVersionInfo version)
        {
            version = default;
            if (!OperatingSystem.IsWindows()) return false;
            var native = new OsVersionInfoA { Size = (uint)Marshal.SizeOf<OsVersionInfoA>(), ServicePack = string.Empty };
            try
            {
                bool ok = GetVersionExA(ref native);
                version = Convert(native.MajorVersion, native.MinorVersion, native.BuildNumber, native.PlatformId,
                    native.ServicePack, 0, 0);
                return ok;
            }
            catch (EntryPointNotFoundException) { return false; }
        }

        public string? ReadLegacyProductType()
        {
            try
            {
                using RegistryKey? key = Registry.LocalMachine.OpenSubKey(ProductOptionsKey, writable: false);
                return key?.GetValue("ProductType") as string;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                return null;
            }
        }

        public bool HasHotfix(string registrySubKey)
        {
            try
            {
                using RegistryKey? key = Registry.LocalMachine.OpenSubKey(registrySubKey, writable: false);
                return key is not null;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
            {
                return false;
            }
        }

        private static ShareOsVersionInfo Convert(uint major, uint minor, uint build, uint platform,
            string servicePack, ushort suite, byte product) =>
            new(major, minor, build, platform, servicePack?.TrimEnd('\0') ?? string.Empty, suite, product);

        [DllImport("kernel32.dll", EntryPoint = "GetVersionExA", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetVersionExA(ref OsVersionInfoExA version);

        [DllImport("kernel32.dll", EntryPoint = "GetVersionExA", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetVersionExA(ref OsVersionInfoA version);
    }
}
