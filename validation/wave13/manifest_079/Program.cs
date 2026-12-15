using System.Buffers.Binary;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using GameCenterConv = GameOfGeeM2.CSharp.GameCenter.ParadoxConv;
using GameCenterEncoding = GameOfGeeM2.CSharp.GameCenter.ParadoxConv.TEncoding;
using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

var root = AppContext.BaseDirectory;
using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "audit-assignments.json")));
var task = document.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(item => item.GetProperty("id").GetString() == "079");
var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
{
    ["RunGate-NewIOCP2\\MagicIntervalUtils.pas"] = ["CSharpPort\\staged\\M2Engine\\MagicIntervalUtils.cs"],
    ["RunGate-NewIOCP2\\MirClientContext.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\MirClientContext.cs"],
    ["RunGate-NewIOCP2\\ParadoxConv.pas"] = ["CSharpPort\\staged\\GameCenter\\ParadoxConv.cs", "CSharpPort\\staged\\RunGate-NewIOCP2\\ParadoxConv.cs"],
    ["RunGate-NewIOCP2\\ParadoxDataSet.pas"] = ["CSharpPort\\staged\\GameCenter\\ParadoxDataSet.cs", "CSharpPort\\staged\\RunGate-NewIOCP2\\ParadoxDataSet.cs"],
    ["RunGate-NewIOCP2\\RunGatePluginInterface.pas"] = ["CSharpPort\\staged\\RunGate-NewIOCP2\\RunGatePluginInterface.cs"]
};
var files = task.GetProperty("files").EnumerateArray().ToArray();
Check(files.Length == expected.Count, "task 079 contains exactly its five assigned sources");
foreach (var file in files)
{
    string source = file.GetProperty("source").GetString()!;
    string[] candidates = file.GetProperty("stagedCandidates").EnumerateArray()
        .Select(candidate => candidate.GetString()!).ToArray();
    Check(expected.TryGetValue(source, out var expectedCandidates) && candidates.SequenceEqual(expectedCandidates),
        $"task 079 source-to-candidate mapping is exact for {source}");
    Check(File.Exists(Path.Combine(root, Path.GetFileName(source))), $"audited Delphi source is present for {source}");
    foreach (string candidate in candidates)
    {
        string relativeCandidate = candidate["CSharpPort\\staged\\".Length..].Replace('\\', Path.DirectorySeparatorChar);
        string stagedPath = Path.Combine(root, "Candidates", relativeCandidate);
        Check(File.Exists(stagedPath), $"staged candidate exists for {source}: {candidate}");
    }
}

string magicPas = File.ReadAllText(Path.Combine(root, "MagicIntervalUtils.pas"));
string contextPas = File.ReadAllText(Path.Combine(root, "MirClientContext.pas"));
string convPas = File.ReadAllText(Path.Combine(root, "ParadoxConv.pas"));
string dataSetPas = File.ReadAllText(Path.Combine(root, "ParadoxDataSet.pas"));
string pluginPas = File.ReadAllText(Path.Combine(root, "RunGatePluginInterface.pas"));
Check(magicPas.Contains("function TMagicIntervalList.Search", StringComparison.Ordinal) &&
      magicPas.Contains("if not FDuplicates then L := I", StringComparison.Ordinal) &&
      magicPas.Contains("SL.SaveToFile(FileName)", StringComparison.Ordinal),
    "MagicInterval source defines duplicate-sensitive search and text persistence");
Check(contextPas.Contains("if MyGetTickCount > FDelayTick + 50 then", StringComparison.Ordinal) &&
      contextPas.Contains("ClientMsg.dwTimeTick := ClientMsg.dwTimeTick + DelayTime", StringComparison.Ordinal) &&
      contextPas.Contains("function SubStringOccurences", StringComparison.Ordinal),
    "MirClientContext source defines packet gate, delayed tick shift, and substring helper");
Check(convPas.Contains("function Encoding(Source, Dest: TEncoding", StringComparison.Ordinal) &&
      convPas.Contains("function Utf8ToUCS4", StringComparison.Ordinal) &&
      convPas.Contains("{    CP866:", StringComparison.Ordinal) &&
      convPas.Contains("CP866:", StringComparison.Ordinal),
    "ParadoxConv source defines its encoding dispatcher and UTF-8 conversion");
Check(dataSetPas.Contains("TParadoxDataSet = class(TDataSet)", StringComparison.Ordinal) &&
      dataSetPas.Contains("function TParadoxDataSet.GetRecord", StringComparison.Ordinal) &&
      dataSetPas.Contains("function TParadoxDataSet.ReadDataBlock", StringComparison.Ordinal) &&
      dataSetPas.Contains("FCodepage := GetCodepage", StringComparison.Ordinal),
    "ParadoxDataSet source defines dataset record and block access");
Check(pluginPas.Contains("Reserved: array[0..19] of Pointer", StringComparison.Ordinal) &&
      pluginPas.Contains("Reserved: array[0..39] of Pointer", StringComparison.Ordinal) &&
      pluginPas.Contains("Reserved: array[0..69] of Pointer", StringComparison.Ordinal) &&
      pluginPas.Contains("Reserved: array[0..999] of Pointer", StringComparison.Ordinal),
    "plug-in source defines the reserved ABI table sizes");

CheckCandidate("M2Engine/MagicIntervalUtils.cs", "public MagicIntervalEntry? Add(ushort magicId, uint interval)",
    "public virtual bool Search(ushort magicId, out int index)");
CheckCandidate("RunGate-NewIOCP2/MirClientContext.cs", "now <= unchecked(_delayTick + 50U)",
    "_clientMessages.Insert(0, new QueuedClientMessage(");
CheckCandidate("RunGate-NewIOCP2/ParadoxConv.cs", "public static byte[] Utf8ToUCS4(byte[] value)",
    "public static byte[] Encoding(TextEncoding source, TextEncoding destination, byte[] value)");
CheckCandidate("RunGate-NewIOCP2/ParadoxDataSet.cs", "public ParadoxRecord ReadRecord(int recordNumber)",
    "private ParadoxDataBlock ReadDataBlock(int blockNumber)");
CheckCandidate("RunGate-NewIOCP2/RunGatePluginInterface.cs", "public const int AppFuncDefSize = 4892;",
    "public unsafe struct TAppFuncDef");

using (var list = new MagicIntervalList { Duplicates = true })
{
    list.Add(7);
    list.Add(10);
    list.Add(10);
    list.Add(10);
    list.Add(10);
    list.Add(10);
    list.Add(10);
    list.Add(10);
    list.Add(20);
    Check(list.Search(10, out int duplicateIndex) && duplicateIndex == 1,
        "MagicInterval duplicate search returns the first equal key when duplicates are enabled");
    list.Duplicates = false;
    Check(list.Search(10, out duplicateIndex) && duplicateIndex == 4,
        "MagicInterval duplicate search preserves Delphi midpoint behavior when disabled");
    Check(!list.Search(11, out int insertionIndex) && insertionIndex == 8,
        "MagicInterval missing-key search returns the insertion point");
}

var contextHost = new ContextHost();
var context = new TMirClientContext("source-user", contextHost);
var ordinary = new TMirDefaultMessage { Ident = 123 };
var plugin = new TMirDefaultMessage { Ident = 41002 };
Check(!context.EnqueueClientMessage(ordinary, [1], 50, true, 99, true).Enqueued,
    "MirClientContext rejects packets at the delay gate boundary");
var admitted = context.EnqueueClientMessage(ordinary, [1, 2], 51, true, 99, true);
var pluginAdmitted = context.EnqueueClientMessage(plugin, [9], 52, true, 99, true);
Check(admitted.Enqueued && admitted.FloodCount == 1 && pluginAdmitted.Enqueued && pluginAdmitted.FloodCount == 1,
    "MirClientContext admits after the gate and excludes plugin packets from flood counts");
context.DelayClientMessage(new TMirDefaultMessage { Ident = 777 }, [7], 100, 25);
Check(context.TryDequeueClientMessage(out var delayed) && delayed!.IsDelayed && delayed.TimeTick == 125,
    "MirClientContext inserts delayed packets at the head with a shifted tick");
Check(context.TryDequeueClientMessage(out var shifted) && shifted!.TimeTick == 76,
    "MirClientContext shifts previously queued ticks by the delay duration");
Check(MirClientText.SubStringOccurrences("aba", "ababaaba", true) == 2,
    "MirClientContext substring helper counts non-overlapping matches");

Check(ParadoxConv.Encoding(TextEncoding.UTF8, TextEncoding.UCS4,
      [0x41, 0xC2, 0x80, 0xE0, 0xA0, 0x80]).SequenceEqual(
      Convert.FromHexString("000000410000008000000800")),
    "ParadoxConv converts UTF-8 to Delphi big-endian UCS4 bytes");
Check(ParadoxConv.Encoding(TextEncoding.CP866, TextEncoding.UCS4, [0xFF]).Length == 0 &&
      ParadoxConv.Encoding(TextEncoding.UCS4, TextEncoding.UCS4, [0x41]).Length == 0,
    "ParadoxConv retains the Delphi dispatcher's unsupported empty-result cases");
Check(GameCenterConv.Encoding(GameCenterEncoding.UTF8, GameCenterEncoding.UCS4,
      [0x41, 0xC2, 0x80]).SequenceEqual(Convert.FromHexString("0000004100000080")),
    "the alternate assigned ParadoxConv candidate converts UTF-8 to Delphi UCS4 bytes");

CheckParadoxDataSet();
CheckPluginLayout();
Console.WriteLine("Wave13 manifest task 079 checks passed.");

void CheckCandidate(string fileName, string firstMarker, string secondMarker)
{
    string candidate = File.ReadAllText(Path.Combine(root, "Candidates", fileName.Replace('/', Path.DirectorySeparatorChar)));
    Check(candidate.Contains(firstMarker, StringComparison.Ordinal) &&
          candidate.Contains(secondMarker, StringComparison.Ordinal),
        $"candidate {fileName} contains its assigned behavior slice");
}

void CheckParadoxDataSet()
{
    string path = Path.Combine(Path.GetTempPath(), "manifest079-paradox-" + Guid.NewGuid().ToString("N") + ".db");
    try
    {
        byte[] file = new byte[8192 + 6 + 8];
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(0), 8);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(2), 8192);
        file[4] = 2;
        file[5] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(6), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(12), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(14), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(33), 2);
        file[57] = 4;
        file[0x58] = 1;
        file[0x59] = 4;
        file[0x5A] = 4;
        file[0x5B] = 4;
        int namesAt = 0x58 + 4 + 4 + 8 + 79;
        "Name"u8.CopyTo(file.AsSpan(namesAt));
        file[namesAt + 4] = 0;
        "Num"u8.CopyTo(file.AsSpan(namesAt + 5));
        file[namesAt + 8] = 0;
        file[namesAt + 9 + 2 * 2] = 0;
        int blockAt = 8192;
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(blockAt), 0);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(blockAt + 2), 1);
        BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(blockAt + 4), 8);
        "AB  "u8.CopyTo(file.AsSpan(blockAt + 6));
        file[blockAt + 10] = 0x80;
        file[blockAt + 13] = 123;
        File.WriteAllBytes(path, file);

        using var table = ParadoxDataSet.Open(path);
        Check(table.RecordCount == 1 && table.Fields.Count == 2,
            "ParadoxDataSet reads the source-style record and field counts");
        Check(table.Codepage == ParadoxConv.GetCodepage(),
            "ParadoxDataSet initializes its memo target codepage from the Delphi-compatible ACP/LANG helper");
        var row = table.ReadRecord(1);
        Check(row.GetString("Name") == "AB  " && Convert.ToInt32(row.GetValue("Num")) == 123,
            "ParadoxDataSet reads alpha and integer field bytes from the data block");
    }
    finally
    {
        if (File.Exists(path))
            File.Delete(path);
    }
}

static void CheckPluginLayout()
{
    Check(Marshal.SizeOf<TListFunc>() == 132 && Marshal.SizeOf<TMemuFunc>() == 152 &&
          Marshal.SizeOf<TClientContextFunc>() == 256 && Marshal.SizeOf<TRunGateFunc>() == 348 &&
          Marshal.SizeOf<TAppFuncDef>() == 4892,
        "RunGate plugin function tables retain Delphi Win32 record sizes");
    Check(Marshal.OffsetOf<TAppFuncDef>(nameof(TAppFuncDef.Menu)).ToInt32() == 136 &&
          Marshal.OffsetOf<TAppFuncDef>(nameof(TAppFuncDef.Context)).ToInt32() == 288 &&
          Marshal.OffsetOf<TAppFuncDef>(nameof(TAppFuncDef.RunGate)).ToInt32() == 544 &&
          Marshal.OffsetOf<TAppFuncDef>(nameof(TAppFuncDef.Reserved)).ToInt32() == 892,
        "RunGate plugin function table offsets match Delphi's packed Win32 pointer layout");
    var notify = typeof(TNotifyEventEx).GetCustomAttribute<UnmanagedFunctionPointerAttribute>();
    Check(notify?.CallingConvention == CallingConvention.StdCall,
        "RunGate plugin callback preserves the source stdcall convention");
}

sealed class ContextHost : IMirClientContextHost
{
    public bool SaveLockStatus => true;
    public int MaximumLockSeconds => 30;
    public bool ShowLockLog => false;
    public string LockMessageTemplate => "locked %d";
    public void SendLockState(bool locked, string? displayedMessage) { }
    public void WriteLockLog(string characterName, int seconds) { }
    public void SendServerData(int contextId, IntPtr socket, int userListIndex, ReadOnlyMemory<byte> packet) { }
}
