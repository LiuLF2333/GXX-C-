using System.Buffers.Binary;
using System.Net;
using System.Text;
using GameOfGeeM2.CSharp.LogDataServer;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var ansi = Encoding.GetEncoding(936, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
var search = new TControlSearchInfo
{
    SearchStartDay = 0x01020304,
    SearchEndDay = 0x11121314,
    SearchActions = Enumerable.Range(0, 256).Select(i => i is 0 or 7 or 255).ToArray(),
    SearchWhere = 5,
    SearchObjName = "人物",
    SearchActObjName = "NPC",
    SearchActObjType = 6,
    SearchItemName = "药水",
    SearchItemID = 301
};
var searchBytes = search.Encode(ansi);
Assert(searchBytes.Length == 456, "search size");
Assert(BinaryPrimitives.ReadInt32LittleEndian(searchBytes) == 0x01020304, "search little endian");
Assert(BinaryPrimitives.ReadInt32LittleEndian(searchBytes.AsSpan(4)) == 0x11121314, "search end-day offset");
Assert(searchBytes[8] == 1 && searchBytes[9] == 0 && searchBytes[15] == 1 && searchBytes[263] == 1,
    "packed 256-byte Boolean array offsets");
Assert(BinaryPrimitives.ReadInt32LittleEndian(searchBytes.AsSpan(264)) == 5, "search where offset");
Assert(searchBytes[268] == 4 && ansi.GetString(searchBytes.AsSpan(269, 4)) == "人物", "first ShortString offset and length");
Assert(searchBytes[328] == 3 && ansi.GetString(searchBytes.AsSpan(329, 3)) == "NPC", "second ShortString offset and length");
Assert(BinaryPrimitives.ReadInt32LittleEndian(searchBytes.AsSpan(388)) == 6, "search actor-type offset");
Assert(searchBytes[392] == 4 && ansi.GetString(searchBytes.AsSpan(393, 4)) == "药水", "item ShortString offset and length");
Assert(BinaryPrimitives.ReadInt32LittleEndian(searchBytes.AsSpan(452)) == 301, "search item-id offset");
var decodedSearch = TControlSearchInfo.Decode(searchBytes, ansi);
Assert(decodedSearch.SearchActions[255] && !decodedSearch.SearchActions[1], "search action bit slots");
Assert(decodedSearch.SearchObjName == "人物" && decodedSearch.SearchItemID == 301, "search round trip");
Assert(decodedSearch.Encode(ansi).SequenceEqual(searchBytes), "search byte round trip");

var row = new TControlLogData(7, 8, 9, 0xAABBCCDD, "map", -12, 34, "玩家", TLogActorType.latHero,
    "药水", 56, "怪物", -78, 90, "交易", new DateTime(2020, 3, 4, 5, 6, 7));
var rowBytes = row.Encode(ansi);
Assert(rowBytes.Length == 305, "log data size");
Assert(BinaryPrimitives.ReadInt32LittleEndian(rowBytes) == 7 &&
    BinaryPrimitives.ReadInt32LittleEndian(rowBytes.AsSpan(4)) == 8 &&
    BinaryPrimitives.ReadInt32LittleEndian(rowBytes.AsSpan(8)) == 9, "log row integer prefix offsets");
Assert(BinaryPrimitives.ReadUInt32LittleEndian(rowBytes.AsSpan(12)) == 0xAABBCCDD, "action endian");
Assert(rowBytes[16] == 3 && ansi.GetString(rowBytes.AsSpan(17, 3)) == "map", "map ShortString offset and length");
Assert(BinaryPrimitives.ReadInt32LittleEndian(rowBytes.AsSpan(56)) == -12 &&
    BinaryPrimitives.ReadInt32LittleEndian(rowBytes.AsSpan(60)) == 34, "coordinates offsets");
Assert(rowBytes[64] == 4 && ansi.GetString(rowBytes.AsSpan(65, 4)) == "玩家", "object ShortString offset and length");
Assert(rowBytes[104] == (byte)TLogActorType.latHero, "packed actor enum width");
Assert(rowBytes[105] == 4 && ansi.GetString(rowBytes.AsSpan(106, 4)) == "药水", "item ShortString offset and length");
Assert(BinaryPrimitives.ReadInt32LittleEndian(rowBytes.AsSpan(145)) == 56, "item index offset");
Assert(rowBytes[149] == 4 && ansi.GetString(rowBytes.AsSpan(150, 4)) == "怪物", "actor object ShortString offset and length");
Assert(BinaryPrimitives.ReadInt32LittleEndian(rowBytes.AsSpan(189)) == -78 &&
    BinaryPrimitives.ReadInt32LittleEndian(rowBytes.AsSpan(193)) == 90, "data offsets");
Assert(rowBytes[197] == 4 && ansi.GetString(rowBytes.AsSpan(198, 4)) == "交易", "description ShortString offset and length");
Assert(BinaryPrimitives.ReadInt64LittleEndian(rowBytes.AsSpan(297)) == BitConverter.DoubleToInt64Bits(row.Date.ToOADate()),
    "OLE Automation date at packed-record tail");
var decodedRow = TControlLogData.Decode(rowBytes, ansi);
Assert(decodedRow == row, "log row round trip");
Assert(TControlMsgHeader.Decode(new TControlMsgHeader(LDShare.ControlMsgHeaderIdent, 1004, 305).Encode()) ==
    new TControlMsgHeader(LDShare.ControlMsgHeaderIdent, 1004, 305), "message header");

Assert(LDShare.tick_diff(0xFFFFFFF0, 0x00000010) == 31, "legacy tick wrap boundary");
Assert(LDShare.IntToString(7) == "07" && LDShare.IntToString(-2) == "0-2" && LDShare.IntToString(10) == "10", "legacy integer formatting");
Assert(LDShare.GetLogActorTypeName(TLogActorType.latDummyHero) == "假人英雄", "actor labels");

using var list = new TSafeHashStringList(ansi);
list.Add("AbC");
list.Lock();
try { Assert(list.Count == 1 && list.IndexOf("abc") == 0, "reentrant explicit lock and TStringList case-insensitive lookup"); }
finally { list.UnLock(); }
var temp = Path.Combine(Path.GetTempPath(), $"ldshare-{Guid.NewGuid():N}.txt");
try
{
    list.SaveToFile(temp);
    using var loaded = new TSafeHashStringList(ansi);
    loaded.LoadFromFile(temp);
    Assert(loaded.Count == 1 && loaded[0] == "AbC", "list file round trip");
}
finally { File.Delete(temp); }

var socketFake = new FakeSocket();
LDShareMessages.SendControlMsg(socketFake, 1004, rowBytes);
Assert(socketFake.Data.Length == 317, "control frame size");
Assert(TControlMsgHeader.Decode(socketFake.Data).nLength == 305, "control payload length");
Assert(socketFake.Data.AsSpan(12).SequenceEqual(rowBytes), "control payload bytes");

var copyDataFake = new FakeCopyData();
LDShareMessages.SendGameCenterMsg(copyDataFake, (nint)123, 1000, "中文", ansi);
Assert(copyDataFake.From == ((uint)1000 << 16 | 2), "copydata wParam layout");
Assert(copyDataFake.Payload[^1] == 0 && copyDataFake.Payload.Length == ansi.GetByteCount("中文") + 1, "copydata null terminator");

var emptySocketFake = new FakeSocket();
LDShareMessages.SendControlMsg(emptySocketFake, 1005, ReadOnlySpan<byte>.Empty);
Assert(emptySocketFake.Data.Length == 12 &&
    TControlMsgHeader.Decode(emptySocketFake.Data) == new TControlMsgHeader(LDShare.ControlMsgHeaderIdent, 1005, 0),
    "zero-length control message header");

Console.WriteLine("LDShare layout, encoding, lock-list, and framing checks passed.");

sealed class FakeSocket : IControlMessageSocket
{
    private readonly List<byte> _data = new();
    public byte[] Data => _data.ToArray();
    public int Send(ReadOnlySpan<byte> data)
    {
        var count = Math.Min(17, data.Length); // force partial sends
        _data.AddRange(data[..count].ToArray());
        return count;
    }
}

sealed class FakeCopyData : IGameCenterMessageTransport
{
    public nint Target { get; private set; }
    public uint From { get; private set; }
    public byte[] Payload { get; private set; } = Array.Empty<byte>();
    public void SendCopyData(nint targetWindow, uint from, ReadOnlyMemory<byte> nullTerminatedAnsiText)
    {
        Target = targetWindow;
        From = from;
        Payload = nullTerminatedAnsiText.ToArray();
    }
}
