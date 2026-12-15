using GameOfGeeM2.CSharp.MicroServer;

Check(IpFilter.TryIpToValue("192.168.1.5", out uint standard) && standard == 0xc0a80105, "IPv4 host order");
Check(IpFilter.TryIpToValue("0xc0.0250.1.5", out uint mixed) && mixed == standard, "inet_addr hex/octal forms");
Check(IpFilter.TryIpToValue("3232235781", out uint onePart) && onePart == standard, "inet_addr single 32-bit part");
Check(IpFilter.TryIpToValue("192.168.261", out uint threePart) && threePart == standard, "inet_addr three-part form");
Check(!IpFilter.TryIpToValue("255.255.255.255", out _), "INADDR_NONE rejected");
Check(!IpFilter.TryIpToValue("192.168.1.256", out _), "octet overflow rejected");
Check(!IpFilter.TryIpToValue("192.168.1.08", out _), "invalid octal digit rejected");
Check(!IpFilter.TryIpToValue(" 192.168.1.5 ", out _), "address parser does not trim caller input");

var source = new MemoryFiles();
source.Set("app/BlockIPList.txt", ["# comment", "; comment", " 192.168.1.5 ", "invalid", "192.168.1.5", "\u00A0192.168.1.6\u00A0"]);
source.Set("app/IPSectionList.txt", [
    "10.0.0.10-10.0.0.20", "10.0.0.20-10.0.0.30", "10.0.0.31-10.0.0.30", "bad-10.1.1.1", "-10.1.1.1", "# ignored",
    "10.0.0.40-\u00A010.0.0.50"
]);
var filter = new IpFilter(source);
Check(filter.LoadIps("app") == IpFilter.LogIpFilterLoaded, "IP loaded log string");
Check(filter.LoadSections("app") == IpFilter.LogIpSectionsLoaded, "section loaded log string");
Check(filter.IpFilterCount == 2, "duplicate IPs retained; bad/comment lines skipped");
Check(filter.IpSectionCount == 2, "overlapping valid sections retained, reversed/bad skipped");
Check(filter.Accept("192.168.1.6"), "NBSP-wrapped IP line is not trimmed like Delphi SysUtils.Trim");
Check(filter.Accept("10.0.0.45"), "NBSP-prefixed range endpoint is not trimmed like Delphi SysUtils.Trim");
Check(!filter.Accept("192.168.1.5", 9999), "single IP blocked; port ignored");
Check(!filter.Accept("10.0.0.10", 1) && !filter.Accept("10.0.0.30", 65535), "inclusive range endpoints blocked");
Check(filter.Accept("10.0.0.9") && filter.Accept("10.0.0.31"), "outside section accepted");
Check(filter.Accept("not-an-ip"), "invalid remote address accepted");
Check(filter.IpFilterRefused == 3, "refusal counter");

var missing = new IpFilter(new MemoryFiles());
Check(missing.LoadIps("absent") == IpFilter.LogIpFilterLoaded && missing.IpFilterCount == 0, "missing file logs completion with empty list");
Check(missing.LoadSections("absent") == IpFilter.LogIpSectionsLoaded && missing.IpSectionCount == 0, "missing section file logs completion");

Console.WriteLine("MicroServer uIpFilter compatibility checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
}

sealed class MemoryFiles : IIpFilterFileSource
{
    private readonly Dictionary<string, IReadOnlyList<string>> _files = new(StringComparer.OrdinalIgnoreCase);
    public void Set(string path, IReadOnlyList<string> lines) => _files[Normalize(path)] = lines;
    public bool Exists(string path) => _files.ContainsKey(Normalize(path));
    public IReadOnlyList<string> ReadLines(string path) => _files[Normalize(path)];
    private static string Normalize(string path) => path.Replace('\\', '/');
}
