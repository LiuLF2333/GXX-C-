using System.Buffers.Binary;
using System.Reflection;
using System.Text;
using System.Text.Json;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.MircroServer;
using GameOfGeeM2.CSharp.MicroServer;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        CheckManifestAndSources();
        CheckIpFilter();
        CheckMicroProtocol();
        CheckPakPasswordCache();
        CheckServerInfoLoad();
        Console.WriteLine("Wave13 manifest 075 source, candidate, and behavior checks passed.");
    }

    private static void CheckManifestAndSources()
    {
        string repoRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../../.."));
        using JsonDocument document = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
        JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
            .Single(item => item.GetProperty("id").GetString() == "075");

        var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["MircroServer\\DelphiSource\\uIpFilter.pas"] =
                ["CSharpPort\\staged\\MircroServer\\uIpFilter.cs"],
            ["MircroServer\\DelphiSource\\uMicroProto.pas"] =
                ["CSharpPort\\staged\\MircroServer\\DelphiSource\\uMicroProto.cs"],
            ["MircroServer\\DelphiSource\\uMirUpdateGate.pas"] =
                ["CSharpPort\\staged\\MircroServer\\DelphiSource\\uMirUpdateGate.cs"],
            ["MircroServer\\DelphiSource\\uMirUpdateGate.ports.pas"] = [],
            ["MircroServer\\DelphiSource\\uPakPwd.pas"] =
                ["CSharpPort\\staged\\MircroServer\\DelphiSource\\uPakPwd.cs"],
        };
        JsonElement[] files = task.GetProperty("files").EnumerateArray().ToArray();
        Check(files.Length == expected.Count, "task 075 has exactly five assigned Delphi sources");
        foreach (JsonElement file in files)
        {
            string source = file.GetProperty("source").GetString()
                ?? throw new InvalidOperationException("manifest source is null");
            string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
                .Select(candidate => candidate.GetString()
                    ?? throw new InvalidOperationException("manifest candidate is null")).ToArray();
            Check(expected.TryGetValue(source, out string[]? exact) && candidates.SequenceEqual(exact),
                $"task 075 candidate mapping is exact for {source}");
            Check(File.Exists(Path.Combine(repoRoot, source.Replace('\\', Path.DirectorySeparatorChar))),
                $"assigned Delphi source exists: {source}");
            foreach (string candidate in candidates)
                Check(File.Exists(Path.Combine(repoRoot, candidate.Replace('\\', Path.DirectorySeparatorChar))),
                    $"assigned staged candidate exists: {candidate}");
        }

        string ipSource = ReadSource("uIpFilter.pas");
        Check(ipSource.Contains("IP_FILTER_FILE   = 'BlockIPList.txt'", StringComparison.Ordinal) &&
              ipSource.Contains("IP_SECTION_FILE  = 'IPSectionList.txt'", StringComparison.Ordinal) &&
              ipSource.Contains("Result := ntohl(V)", StringComparison.Ordinal) &&
              ipSource.Contains("if not Ok then", StringComparison.Ordinal),
            "IP filter source establishes filenames, host-order addresses, and invalid-address acceptance");

        string protocolSource = ReadSource("uMicroProto.pas");
        Check(protocolSource.Contains("MICRO_SOCKET_FLAG = $BBDDEE11", StringComparison.Ordinal) &&
              protocolSource.Contains("MICRO_HEADER_SIZE = 20", StringComparison.Ordinal) &&
              protocolSource.Contains("SetLength(APayload, 178)", StringComparison.Ordinal),
            "micro protocol source establishes wire flag, header size, and PAK index payload size");

        string pakSource = ReadSource("uPakPwd.pas");
        Check(pakSource.Contains("Buf[0] := Created", StringComparison.Ordinal) &&
              pakSource.Contains("Buf[1] := Written", StringComparison.Ordinal) &&
              pakSource.Contains("Got = SizeOf(Head)", StringComparison.Ordinal),
            "PAK source tag and cache validation use creation/write times and a 12-byte cache prefix");

        string gateSource = ReadSource("uMirUpdateGate.pas");
        Check(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "uMirUpdateGate.pas"))
                  .SequenceEqual(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "uMirUpdateGate.ports.pas"))),
            "the no-candidate ports source is byte-identical to the assigned main Delphi unit");
        Check(gateSource.Contains("g_ServerManager.Add(Fields[0], Port, Grp, Fields[2])", StringComparison.Ordinal),
            "server-info source adds records from parsed host, port, group, and keyword fields");
    }

    private static string ReadSource(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, fileName));

    private static void CheckIpFilter()
    {
        Check(IpFilter.TryIpToValue("192.168.1.5", out uint ip) && ip == 0xC0A80105,
            "uIpFilter parses a normal IPv4 address into host order");
        Check(!IpFilter.TryIpToValue("255.255.255.255", out _), "INADDR_NONE is invalid");
        var filter = new IpFilter(new MemoryFiles());
        Check(filter.LoadIps("unused") == IpFilter.LogIpFilterLoaded &&
              filter.LoadSections("unused") == IpFilter.LogIpSectionsLoaded,
            "missing filter files still return both source completion messages");
        Check(filter.Accept("not-an-ip"), "unparseable remote address remains accepted");
    }

    private static void CheckMicroProtocol()
    {
        Check(MicroProto.MICRO_SOCKET_FLAG == 0xBBDDEE11 && MicroProto.MICRO_HEADER_SIZE == 20 &&
              MicroProto.CM_SOCKETCONNECT == 1000 && MicroProto.WM_COMPDATA == 5004,
            "micro protocol identifiers match the Delphi constants");
        var client = new MicroProto.TMicroClientHeader(MicroProto.MICRO_SOCKET_FLAG, 17, 1002,
            MicroProto.TMicroDataType.mdtImageWzl, 3, 22, 9);
        Check(MicroProto.TMicroClientHeader.FromBytes(client.ToBytes()) == client,
            "packed client header round-trips");
        var server = new MicroProto.TMicroServerHeader(MicroProto.MICRO_SOCKET_FLAG, 17, 5004, 1,
            0x12345678, 9);
        Check(MicroProto.TMicroServerHeader.FromBytes(server.ToBytes()) == server,
            "packed server header round-trips");
        byte[] body = "123456789"u8.ToArray();
        Check(MicroProto.MicroCrc32(body) == CheckUnit.Crc32(body), "micro protocol uses the shared custom CRC");
        MicroProto.MicroCheckCodeHashes(12345, 0x89ABCDEF, out uint first, out uint second);
        MicroProto.MicroCheckCodeHashes(12345, 0x89ABCDEF, out uint repeatedFirst, out uint repeatedSecond);
        Check(first != 0 && second != 0 && (first, second) == (repeatedFirst, repeatedSecond),
            "check-code response hashes are deterministic");

        string tempRoot = NewTempDirectory("manifest075-pak-cache-");
        try
        {
            string pakPath = Path.Combine(tempRoot, "sample.pak");
            File.WriteAllBytes(pakPath, [1, 2, 3]);
            byte[] cache = new byte[202];
            BinaryPrimitives.WriteUInt32LittleEndian(cache, UPakPwd.PakSourceTag(pakPath));
            BinaryPrimitives.WriteInt32LittleEndian(cache.AsSpan(8), 1);
            BinaryPrimitives.WriteInt32LittleEndian(cache.AsSpan(186), 190);
            BinaryPrimitives.WriteInt32LittleEndian(cache.AsSpan(191), 3);
            cache[199] = 9;
            cache[200] = 8;
            cache[201] = 7;
            File.WriteAllBytes(pakPath + ".cache", cache);
            Check(MicroProto.MicroPakIndexPayload(pakPath, out byte[] index, out string reason),
                "PAK index reads its assigned cache format: " + reason);
            Check(index.Length == 178 && BinaryPrimitives.ReadInt32LittleEndian(index) == 1,
                "PAK index payload is the 178-byte TPakKey");
            Check(MicroProto.MicroPakImagePayload(pakPath, 0, out byte[] image, out reason) &&
                  image.SequenceEqual(new byte[] { 9, 8, 7 }), "PAK image returns the cached blob: " + reason);
            Check(!MicroProto.MicroPakImagePayload(pakPath, 1, out _, out _),
                "PAK image rejects an index beyond ImageCount");
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static void CheckPakPasswordCache()
    {
        string tempRoot = NewTempDirectory("manifest075-password-");
        try
        {
            string source = Path.Combine(tempRoot, "source.pak");
            File.WriteAllBytes(source, [1, 2, 3]);
            uint tag = UPakPwd.PakSourceTag(source);
            Check(tag != 0, "source tag is available for an existing file");
            string cache = source + ".cache";
            byte[] header = new byte[12];
            BinaryPrimitives.WriteUInt32LittleEndian(header, tag);
            File.WriteAllBytes(cache, header);
            Check(UPakPwd.PakCacheUpToDate(source, cache), "matching 12-byte cache prefix is current");
            header[0] ^= 0xff;
            File.WriteAllBytes(cache, header);
            Check(!UPakPwd.PakCacheUpToDate(source, cache), "mismatched source tag makes cache stale");
            File.WriteAllBytes(cache, new byte[11]);
            Check(!UPakPwd.PakCacheUpToDate(source, cache), "short cache prefix is stale");
            Check(!UPakPwd.PakCheckPassword(Path.Combine(tempRoot, "missing.pak"), "password"),
                "missing archive fails password validation");
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static void CheckServerInfoLoad()
    {
        string tempRoot = NewTempDirectory("manifest075-server-info-");
        try
        {
            File.WriteAllText(Path.Combine(tempRoot, "!serverinfo.txt"),
                "edge.example:9000 华东\t1" + Environment.NewLine, new UTF8Encoding(false));
            using var form = new TfrmMain(new MirUpdateGateOptions
            {
                AppPath = tempRoot,
                LegacyEncoding = new UTF8Encoding(false),
                GeoIpLookup = new NoopGeoIpLookup(),
            });
            using var manager = new MirUpdateServerManager(new UTF8Encoding(false));
            typeof(TfrmMain).GetField("_serverManager", BindingFlags.Instance | BindingFlags.NonPublic)!
                .SetValue(form, manager);
            typeof(TfrmMain).GetMethod("LoadServerInfo", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(form, null);

            Check(manager.Count == 1, "server-info parser loads one source record");
            MirUpdateServerRecord record = manager[0] ?? throw new InvalidOperationException("server record missing");
            Check(record.Host == "edge.example" && record.Port == 9000 && record.Group == 1 &&
                  record.Keyword == "华东", "server-info parser preserves host, port, group, and keyword");
            FieldInfo eventField = typeof(MirUpdateServerRecord).GetField("HeartbeatReceived",
                BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new MissingFieldException(typeof(MirUpdateServerRecord).FullName, "HeartbeatReceived");
            Check((eventField.GetValue(record) as Delegate)?.GetInvocationList().Length == 1,
                "loaded record subscribes exactly one UI heartbeat handler");
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static string NewTempDirectory(string prefix)
    {
        string path = Path.Combine(Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }

    private sealed class MemoryFiles : IIpFilterFileSource
    {
        public bool Exists(string path) => false;
        public IReadOnlyList<string> ReadLines(string path) => [];
    }

    private sealed class NoopGeoIpLookup : IGeoIpLookup
    {
        public void Initialize(string databasePath) { }
        public string Lookup(string ipAddress) => string.Empty;
    }
}
