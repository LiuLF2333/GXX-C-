using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using CommonEncryptUnit = GameOfGeeM2.CSharp.Common.EncryptUnitLf;
using IniStorage = GameOfGeeM2.CSharp.Common.IIniFileStorage;
using M2Hook = GameOfGeeM2.CSharp.M2Engine.EHookLIB;
using RunGateEncryptUnit = GameOfGeeM2.CSharp.RunGateNewIocp2.EncryptUnitLf;
using RunGateHook = GameOfGeeM2.CSharp.RunGateNewIocp2.EHookLIB;
using RunGateShare = GameOfGeeM2.CSharp.RunGateNewIocp2.GateShare;
using HashEx = GameOfGeeM2.CSharp.Common.TStringHashEx;
using MemIniFileEx = GameOfGeeM2.CSharp.Common.TIniFileEx;
using TCheckDBMsgHeader = GameOfGeeM2.CSharp.RunGateNewIocp2.TCheckDBMsgHeader;
using TDefaultMessage = GameOfGeeM2.CSharp.RunGateNewIocp2.TDefaultMessage;
using TRungateVerifyHeader = GameOfGeeM2.CSharp.RunGateNewIocp2.TRungateVerifyHeader;
using TRungateVerifyData = GameOfGeeM2.CSharp.RunGateNewIocp2.TRungateVerifyData;
using TRungateVerifyData_New = GameOfGeeM2.CSharp.RunGateNewIocp2.TRungateVerifyData_New;
using TClientMagicEx = GameOfGeeM2.CSharp.RunGateNewIocp2.TClientMagic;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

CheckManifestAndCandidates();
CheckSourceContracts();
CheckInstructionHelpers();
CheckEncryptionCandidates();
CheckIniHelpers();
CheckLayoutAndIntervals();
CheckIpSectionSentinel();
CheckLegacyAnsiEncoding();
Console.WriteLine("Wave13 manifest 078 checks passed.");

static void CheckManifestAndCandidates()
{
    var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
    {
        ["RunGate-NewIOCP2\\EHookLIB.pas"] =
            ["CSharpPort\\staged\\M2Engine\\EHookLIB.cs", "CSharpPort\\staged\\RunGate-NewIOCP2\\EHookLIB.cs"],
        ["RunGate-NewIOCP2\\EncryptUnit_LF.pas"] =
            ["CSharpPort\\staged\\Common\\EncryptUnit_LF.cs", "CSharpPort\\staged\\RunGate-NewIOCP2\\EncryptUnit_LF.cs"],
        ["RunGate-NewIOCP2\\GateShare.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\GateShare.cs"],
        ["RunGate-NewIOCP2\\Grobal2_Ex.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\Grobal2_Ex.cs"],
        ["RunGate-NewIOCP2\\IniFilesEx.pas"] = ["CSharpPort\\staged\\Common\\IniFilesEx.cs"]
    };
    var sourceLinks = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["RunGate-NewIOCP2\\EHookLIB.pas"] = "RunGate.EHookLIB.pas",
        ["RunGate-NewIOCP2\\EncryptUnit_LF.pas"] = "RunGate.EncryptUnit_LF.pas",
        ["RunGate-NewIOCP2\\GateShare.pas"] = "GateShare.pas",
        ["RunGate-NewIOCP2\\Grobal2_Ex.pas"] = "Grobal2_Ex.pas",
        ["RunGate-NewIOCP2\\IniFilesEx.pas"] = "IniFilesEx.pas"
    };
    using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    JsonElement task = document.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(item => item.GetProperty("id").GetString() == "078");
    var files = task.GetProperty("files").EnumerateArray().ToArray();
    Check(files.Length == expected.Count, "task 078 has exactly five Delphi units");
    foreach (JsonElement file in files)
    {
        string source = file.GetProperty("source").GetString()!;
        Check(expected.TryGetValue(source, out string[]? candidates), $"manifest source {source} is expected");
        string[] actual = file.GetProperty("stagedCandidates").EnumerateArray().Select(value => value.GetString()!).ToArray();
        Check(actual.SequenceEqual(candidates!), $"manifest candidates for {source} match the audited assignment");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, sourceLinks[source])),
            $"Delphi source {source} is included in the Release validator");
        foreach (string candidate in actual)
        {
            string relative = candidate["CSharpPort\\".Length..].Replace('\\', Path.DirectorySeparatorChar);
            Check(File.Exists(Path.Combine(AppContext.BaseDirectory, "candidates", relative)),
                $"candidate {candidate} is copied into the Release validator");
        }
    }
}

static void CheckSourceContracts()
{
    string runGateHook = ReadSource("RunGate.EHookLIB.pas");
    string runGateEncrypt = ReadSource("RunGate.EncryptUnit_LF.pas");
    string gateShare = ReadSource("GateShare.pas");
    string grobal = ReadSource("Grobal2_Ex.pas");
    string ini = ReadSource("IniFilesEx.pas");
    string m2Hook = ReadCandidate("EHookLIB.cs", "staged/M2Engine");
    string runGateHookCs = ReadCandidate("EHookLIB.cs", "staged/RunGate-NewIOCP2");
    string commonEncryptCs = ReadCandidate("EncryptUnit_LF.cs", "staged/Common");
    string runGateEncryptCs = ReadCandidate("EncryptUnit_LF.cs", "staged/RunGate-NewIOCP2");
    string gateShareCs = ReadCandidate("GateShare.cs", "staged/RunGate-NewIOCP2");
    string grobalCs = ReadCandidate("Grobal2_Ex.cs", "staged/RunGate-NewIOCP2");
    string iniCs = ReadCandidate("IniFilesEx.cs", "staged/Common");

    Check(runGateHook.Contains("function GetAsmSize(Start: Pointer; var Size: Byte): Boolean", StringComparison.Ordinal),
        "RunGate Delphi source declares the instruction-size helper");
    Check(m2Hook.Contains("GetAsmSize(ReadOnlySpan<byte> code", StringComparison.Ordinal)
        && runGateHookCs.Contains("GetAsmSize(ReadOnlySpan<byte> code", StringComparison.Ordinal),
        "both assigned EHookLIB candidates provide bounded-buffer instruction helpers");
    Match sourceTable = Regex.Match(runGateHook,
        @"AsmConst\s*:\s*array\s*\[\s*0\.\.255\s*\]\s*of\s*Byte\s*=\s*\((?<values>.*?)\);",
        RegexOptions.Singleline | RegexOptions.CultureInvariant);
    Check(sourceTable.Success, "RunGate Delphi source defines the x86 opcode-shape table");
    byte[] sourceOpcodes = Regex.Matches(sourceTable.Groups["values"].Value, @"\$([0-9A-Fa-f]{1,2})")
        .Select(match => Convert.ToByte(match.Groups[1].Value, 16)).ToArray();
    Check(sourceOpcodes.Length == 256, "Delphi opcode-shape table contains 256 entries");
    Check(ManagedOpcodeTable(m2Hook).SequenceEqual(sourceOpcodes),
        "M2Engine candidate opcode-shape table matches the assigned Delphi table");
    Check(ManagedOpcodeTable(runGateHookCs).SequenceEqual(sourceOpcodes),
        "RunGate candidate opcode-shape table matches the assigned Delphi table");
    Check(runGateEncrypt.Contains("function EncryBufferA_LF(Buf: PChar; Bufsize: Integer): string", StringComparison.Ordinal)
        && runGateEncrypt.Contains("function DecryBufferA_LF(Src: string): string", StringComparison.Ordinal),
        "RunGate Delphi source declares wrapped and raw encryption overloads");
    Check(commonEncryptCs.Contains("public static class EncryptUnitLf", StringComparison.Ordinal)
        && runGateEncryptCs.Contains("public static class EncryptUnitLf", StringComparison.Ordinal)
        && Regex.IsMatch(commonEncryptCs, @"EncryBufferA_LF\s*\(", RegexOptions.CultureInvariant)
        && Regex.IsMatch(runGateEncryptCs, @"EncryBufferA_LF\s*\(", RegexOptions.CultureInvariant),
        "both assigned encryption candidates expose managed implementations");

    Match init = Regex.Match(gateShare,
        @"InitActionIntervals\s*:\s*array\s*\[\s*TAntiPlugActionMode\s*\]\s+of\s+Word\s*=\s*\((?<values>.*?)\);",
        RegexOptions.Singleline | RegexOptions.CultureInvariant);
    Check(init.Success, "Delphi GateShare declares the per-mode speed interval defaults");
    ushort[] sourceIntervals = Regex.Matches(init.Groups["values"].Value, @"\b\d+\b")
        .Select(match => ushort.Parse(match.Value)).ToArray();
    Match managedInit = Regex.Match(gateShareCs,
        @"ushort\[\]\s+initial\s*=\s*\{(?<values>[^}]+)\}", RegexOptions.CultureInvariant);
    Check(managedInit.Success, "managed GateShare declares its interval defaults");
    ushort[] managedIntervals = Regex.Matches(managedInit.Groups["values"].Value, @"\b\d+\b")
        .Select(match => ushort.Parse(match.Value)).ToArray();
    Check(sourceIntervals.SequenceEqual(managedIntervals), "managed interval defaults equal the Delphi initializer in order");
    Check(Regex.IsMatch(gateShare,
            @"for\s+ActionMode\s*:=\s*Low\(TAntiPlugActionMode\)\s+to\s+High\(TAntiPlugActionMode\)\s+do\s+begin(?:(?!end;).)*?for\s+I\s*:=\s*0\s+to\s+SPEED_INTERVALS_COUNT\s*-\s*1\s+do\s+g_wActionSpeedIntervals\[ActionMode\]\[I\]\s*:=\s*InitActionIntervals\[ActionMode\]",
            RegexOptions.Singleline | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
        "Delphi initializes every interval slot for every action mode");

    Check(grobal.Contains("TDefaultMessage = record", StringComparison.Ordinal)
        && grobal.Contains("TRungateMsgHeader = record", StringComparison.Ordinal)
        && grobal.Contains("TCheckDBMsgHeader = record", StringComparison.Ordinal)
        && grobal.Contains("TRungateVerifyHeader = record", StringComparison.Ordinal),
        "Grobal2_Ex Delphi source declares the core message records");
    Check(grobalCs.Contains("struct TDefaultMessage", StringComparison.Ordinal)
        && grobalCs.Contains("struct TRungateMsgHeader", StringComparison.Ordinal)
        && grobalCs.Contains("struct TCheckDBMsgHeader", StringComparison.Ordinal)
        && grobalCs.Contains("struct TRungateVerifyHeader", StringComparison.Ordinal),
        "Grobal2_Ex candidate provides corresponding managed records");
    Check(grobal.Contains("IP: array[0..14] of Char", StringComparison.Ordinal)
        && grobal.Contains("Key: Char;", StringComparison.Ordinal)
        && grobal.Contains("TRungateVerifyData = packed record", StringComparison.Ordinal)
        && grobal.Contains("TClientMagic = packed record", StringComparison.Ordinal),
        "Delphi source declares Unicode Char fields inside packed verify and client-magic records");
    string project = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "RunGate_LEG.dproj"));
    Check(project.Contains("<ProjectVersion>19.2</ProjectVersion>", StringComparison.Ordinal),
        "RunGate source project is Delphi 10.3 Rio, where Char is Unicode");
    Check(ini.Contains("TMemIniFileEx = class", StringComparison.Ordinal)
        && iniCs.Contains("class TMemIniFileEx", StringComparison.Ordinal)
        && ini.Contains("TStringHashEx = class", StringComparison.Ordinal)
        && iniCs.Contains("class TStringHashEx", StringComparison.Ordinal),
        "IniFilesEx candidate includes the source's memory INI and chained-hash types");
}

static void CheckInstructionHelpers()
{
    byte[] nopRet = [0x90, 0xC3];
    Check(RunGateHook.GetAsmSize(nopRet, out byte size) && size == 1, "RunGate decoder accepts a single-byte NOP");
    Check(RunGateHook.GetFunctionSize(nopRet, (uint)nopRet.Length) == 2, "RunGate function-size helper stops after RET");
    Check(RunGateHook.GetFunctionSize(new byte[] { 0x90, 0x90, 0x90 }, 3) == 1,
        "RunGate function-size helper retains Delphi's initialized result when no RET is found");
    Check(!RunGateHook.GetAsmSize(ReadOnlySpan<byte>.Empty, out _), "RunGate decoder rejects an empty input buffer");
    Check(!RunGateHook.GetAsmSize(new byte[] { 0x0F }, out _), "RunGate decoder rejects a truncated two-byte opcode");
    byte[] jump = RunGateHook.CreateRelativeJump(0x1000, 0x1010);
    Check(jump.Length == 5 && jump[0] == 0xE9
        && BinaryPrimitives.ReadInt32LittleEndian(jump.AsSpan(1)) == 0x0B,
        "RunGate helper creates a checked x86 rel32 jump buffer");

    Check(M2Hook.GetAsmSize(new byte[] { 0x90 }, out byte m2Size) && m2Size == 1,
        "M2Engine candidate decoder accepts a NOP");
}

static void CheckEncryptionCandidates()
{
    byte[] source = Enumerable.Range(0, 20).Select(value => (byte)(value * 7)).ToArray();
    byte[] commonCipher = CommonEncryptUnit.EncryBufferA_LF(source);
    Check(CommonEncryptUnit.DecryBufferA_LF(commonCipher).SequenceEqual(source),
        "Common encryption candidate round-trips a complete 20-byte block");
    byte[] runGateCipher = RunGateEncryptUnit.EncryBufferA_LF(source);
    Check(RunGateEncryptUnit.DecryBufferA_LF(runGateCipher).SequenceEqual(source),
        "RunGate encryption candidate round-trips a complete 20-byte block");
}

static void CheckIniHelpers()
{
    var hash = new HashEx();
    Check(hash.HashOf("abc") == 2043, "INI hash matches rotate-left-two/XOR for an ASCII sample");
    hash.Add("key", 3);
    Check(hash.Modify("key", 7) && hash.ValueOf("key") == 7, "INI chained hash supports update and lookup");

    var storage = new MemoryStorage();
    using (var ini = new MemIniFileEx("memory.ini", storage, System.Text.Encoding.UTF8))
    {
        ini.WriteString("section", "key", "value");
        Check(ini.ReadString("section", "key", "missing") == "value", "memory INI reads its written value");
    }
    Check(storage.Writes == 1 && System.Text.Encoding.UTF8.GetString(storage.Bytes).Contains("key=value", StringComparison.Ordinal),
        "INI disposal flushes through its injected storage boundary");
}

static void CheckLayoutAndIntervals()
{
    Check(Marshal.SizeOf<TDefaultMessage>() == 16, "Delphi default message record occupies sixteen bytes");
    Check(Marshal.SizeOf<TCheckDBMsgHeader>() == 4, "packed DB message header occupies four bytes");
    Check(Marshal.SizeOf<TRungateVerifyHeader>() == 12, "RunGate verify header occupies twelve bytes");
    Check(Marshal.SizeOf<GameOfGeeM2.CSharp.RunGateNewIocp2.TRungateMsgHeader>() == 24,
        "RunGate message header contains the source's eight-byte prefix and default message");
    Check(Marshal.SizeOf<TRungateVerifyData>() == 66,
        "RunGate verify data preserves Delphi Unicode Char IP storage (66 bytes)");
    Check(Marshal.OffsetOf<TRungateVerifyData>(nameof(TRungateVerifyData.HWID)).ToInt32() == 34,
        "RunGate verify HWID starts after thirty Unicode IP bytes");
    Check(Marshal.SizeOf<TRungateVerifyData_New>() == 74,
        "RunGate extended verify data preserves Unicode IP storage (74 bytes)");
    Check(Marshal.SizeOf<TClientMagicEx>() == 167
        && Marshal.OffsetOf<TClientMagicEx>(nameof(TClientMagicEx.Level)).ToInt32() == 2
        && Marshal.OffsetOf<TClientMagicEx>(nameof(TClientMagicEx.CurTrain)).ToInt32() == 4,
        "RunGate client magic matches packed Unicode-Key layout");
    RunGateShare.InitIntervals();
    Check(RunGateShare.ActionSpeedIntervals.Length == Enum.GetValues<RunGateShare.AntiPlugActionMode>().Length,
        "managed GateShare has one interval row per declared action mode");
    Check(RunGateShare.ActionSpeedIntervals.All(row => row.Length == RunGateShare.SPEED_INTERVALS_COUNT),
        "managed GateShare rows have the Delphi interval count");
}

static void CheckIpSectionSentinel()
{
    string path = Path.Combine(Path.GetTempPath(), "rungate-ip-sections-" + Guid.NewGuid().ToString("N") + ".txt");
    try
    {
        File.WriteAllLines(path,
        [
            "1.2.3.4\b1.2.3.8",
            "1.2.3.4\b255.255.255.255",
            "255.255.255.255\b255.255.255.255",
            "1.2.3.8\b1.2.3.4"
        ]);
        RunGateShare.LoadIPSectionList(path);
        Check(RunGateShare.IpSectionList.Count == 1 &&
              RunGateShare.IpSectionList[0].BeginAddress == 0x01020304 &&
              RunGateShare.IpSectionList[0].EndAddress == 0x01020308,
            "LoadIPSectionList accepts ordered ordinary ranges but rejects INADDR_NONE endpoints and reversed ranges");

        string source = ReadSource("GateShare.pas");
        Check(source.Contains("(nBeginaddr <> LongWord(INADDR_NONE)) and (nEndaddr <> LongWord(INADDR_NONE))", StringComparison.Ordinal),
            "Delphi LoadIPSectionList rejects INADDR_NONE from either endpoint");
    }
    finally
    {
        File.Delete(path);
        RunGateShare.IpSectionList.Clear();
    }
}

static void CheckLegacyAnsiEncoding()
{
    if (!OperatingSystem.IsWindows()) return;

    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    int codePage = checked((int)NativeEncoding.GetACP());
    Encoding acp = Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    string value = "中文网关";
    string path = Path.Combine(Path.GetTempPath(), "rungate-ansi-list-" + Guid.NewGuid().ToString("N") + ".txt");
    byte[]? sent = null;
    try
    {
        File.WriteAllBytes(path, acp.GetBytes(value + "\r\n"));
        using var list = new RunGateShare.TSafeStringList();
        list.LoadFromFile(path);
        Check(list.Count == 1 && list[0] == value,
            "GateShare TStringList file reads use the Windows ACP instead of UTF-8 Encoding.Default");

        list.SaveToFile(path);
        Check(File.ReadAllBytes(path).AsSpan().StartsWith(acp.GetBytes(value)),
            "GateShare TStringList file writes use the Windows ACP");

        RunGateShare.GameCenterMessageSender = (_, data) => sent = data;
        RunGateShare.SendGameCenterMsg(1, value);
        Check(sent is not null && sent.AsSpan().SequenceEqual(acp.GetBytes(value + "\0")),
            "WM_COPYDATA message payload is NUL-terminated Windows ACP bytes");

        string source = ReadSource("GateShare.pas");
        Check(source.Contains("sSendMsgAnsi := AnsiString(sSendMsg)", StringComparison.Ordinal),
            "Delphi GameCenter message explicitly narrows Unicode text through AnsiString");
        Check(source.Contains("LoadList.LoadFromFile(sFileName)", StringComparison.Ordinal) &&
              source.Contains("SaveList.SaveToFile(ExtractFilePath(ParamStr(0)) + 'IPSectionList.txt')", StringComparison.Ordinal),
            "Delphi TStringList file operations rely on the process ANSI default encoding");
        string candidate = ReadCandidate("GateShare.cs", "staged/RunGate-NewIOCP2");
        Check(candidate.Contains("GetACP()", StringComparison.Ordinal) &&
              candidate.Contains("Encoding.GetEncoding(codePage", StringComparison.Ordinal) &&
              candidate.Contains("File.ReadAllLines(path, LegacyAnsiEncoding)", StringComparison.Ordinal) &&
              candidate.Contains("LegacyAnsiEncoding.GetBytes(message + '\\0')", StringComparison.Ordinal),
            "GateShare explicitly selects the legacy ACP on Windows");
    }
    finally
    {
        RunGateShare.GameCenterMessageSender = null;
        File.Delete(path);
    }
}

static string ReadSource(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

static string ReadCandidate(string name, string directory) =>
    File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "candidates", directory.Replace('/', Path.DirectorySeparatorChar), name));

static byte[] ManagedOpcodeTable(string source)
{
    Match table = Regex.Match(source,
        @"AsmConst\s*=\s*(?:new\s+byte\s*\[\s*\]\s*)?\{(?<values>.*?)\};",
        RegexOptions.Singleline | RegexOptions.CultureInvariant);
    Check(table.Success, "managed EHookLIB candidate defines an opcode table");
    return Regex.Matches(table.Groups["values"].Value, @"0x([0-9A-Fa-f]{1,2})")
        .Select(match => Convert.ToByte(match.Groups[1].Value, 16)).ToArray();
}

sealed class MemoryStorage : IniStorage
{
    public byte[] Bytes { get; private set; } = [];
    public int Writes { get; private set; }
    public bool Exists(string path) => Bytes.Length != 0;
    public byte[] ReadAllBytes(string path) => Bytes.ToArray();
    public void WriteAllBytes(string path, ReadOnlySpan<byte> bytes) { Bytes = bytes.ToArray(); Writes++; }
}

static class NativeEncoding
{
    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    public static extern uint GetACP();
}
