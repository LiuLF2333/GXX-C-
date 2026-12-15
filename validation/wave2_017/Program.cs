using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.Common;

internal sealed class FakeVersionProvider : IShareWindowsVersionProvider
{
    public ShareOsVersionInfo Extended { get; init; }
    public ShareOsVersionInfo Base { get; init; }
    public string? ProductType { get; init; }
    public bool Hotfix { get; init; }
    public bool ExtendedAvailable { get; init; } = true;
    public bool TryGetExtendedVersion(out ShareOsVersionInfo version) { version = Extended; return ExtendedAvailable; }
    public bool TryGetBaseVersion(out ShareOsVersionInfo version) { version = Base; return true; }
    public string? ReadLegacyProductType() => ProductType;
    public bool HasHotfix(string registrySubKey) => Hotfix && registrySubKey.Contains("Q246009", StringComparison.Ordinal);
}

internal static class Program
{
    private static void Main()
    {
        Check(Share.MakeIPToInt("1.2.3.4") == 0x04030201, "IPv4 DWORD byte order");
        Check(Share.MakeIntToIP(unchecked((int)0x04030201)) == "1.2.3.4", "IPv4 reverse byte order");
        Check(Share.MakeIPToInt(" 1..2.3.4 ") == 0x04030201, "legacy repeated delimiter handling");
        Check(Share.MakeIPToInt("1.2.3") == -1, "missing octet sentinel");
        Check(Share.MakeIPToInt("256.257.-1.4") == unchecked((int)0x04FF0100), "low-byte narrowing");
        Check(Share.MakeIPToInt("abc.2.3.4") == 0x04030200, "invalid integer fallback");

        Check(Marshal.SizeOf<Share.TIPaddr>() == 8, "TIPaddr size");
        Check(Marshal.OffsetOf<Share.TIPaddr>(nameof(Share.TIPaddr.Port)).ToInt32() == 4, "TIPaddr.Port offset");
        Check(Marshal.SizeOf<Share.OsVersionInfoExA>() == 156, "OSVERSIONINFOEXA size");
        Check(Marshal.OffsetOf<Share.OsVersionInfoExA>(nameof(Share.OsVersionInfoExA.ServicePackMajor)).ToInt32() == 148,
            "OSVERSIONINFOEXA service pack offset");
        Check(Marshal.SizeOf<Share.OsVersionInfoExW>() == 284, "OSVERSIONINFOEXW size");
        Check(Marshal.SizeOf<Share.OsVersionInfoA>() == 148, "OSVERSIONINFOA size");

        var workstation = new FakeVersionProvider
        {
            Extended = new ShareOsVersionInfo(10, 0, 19045, 2, "", 0x0200, 1)
        };
        Check(Share.GetWindowsVersion(workstation) == "Microsoft Windows Home Edition  (Build 19045)",
            $"workstation label formatting: {Share.GetWindowsVersion(workstation)}");

        var nt4 = new FakeVersionProvider
        {
            ExtendedAvailable = false,
            Base = new ShareOsVersionInfo(4, 0, 1381, 2, "Service Pack 6", 0, 0),
            ProductType = "ServerNT",
            Hotfix = true
        };
        Check(Share.GetWindowsVersion(nt4) == "Microsoft Windows NT 4.0 Advance Server Service Pack 6a (Build 1381)",
            "legacy registry product and hotfix label");

        var server2003 = new FakeVersionProvider
        {
            Extended = new ShareOsVersionInfo(5, 2, 3790, 2, "Service Pack 1", 0x0080, 3)
        };
        Check(Share.GetWindowsVersion(server2003) == "Microsoft Windows 2003 Server Datacenter Edition Service Pack 1 (Build 3790)",
            "server suite label formatting");

        Console.WriteLine("wave2_017 checks passed");
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
    }
}
