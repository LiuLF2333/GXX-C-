using System.Text;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var ascii = Encoding.ASCII;
var entries = new[]
{
    new ServerMagicCatalogEntry(0, 1, "Fire"),
    new ServerMagicCatalogEntry(1, 256, "Ice")
};
byte[] encoded = ServerClientCatalogEncoding.EncodeMagicCatalog(entries, ascii);
Check(Convert.ToHexString(encoded) == "483E786D477055655862506B484E786E494F546B4E524961476C",
    "magic catalog byte vector, including numeric decimal fields and trailing slash");

var host = new CatalogHost();
ServerClientCatalogEncoding.SaveMagicList(-20, encoded, ascii, host);
Check(host.MagicEntries.SequenceEqual(new[]
{
    (Id: (ushort)1, Name: "Fire", Attr: (byte)0),
    (Id: (ushort)256, Name: "Ice", Attr: (byte)1)
}), "magic decoding and ignored declared count");
Check(host.Events.SequenceEqual(new[]
{
    "UnloadMagic", "AddMagic:1:Fire:0", "AddMagic:256:Ice:1",
    "Ack:11015:1:0:0:0", "Log:技能数据库读取完成(2)..."
}), "magic side-effect order and acknowledgement");

byte[] stdEncoded = ServerClientCatalogEncoding.EncodeStdItemCatalog(new[] { "A", "B" }, ascii);
Check(Convert.ToHexString(stdEncoded) == "4C4E793E476C", "standard item wire vector");
Check(Convert.ToHexString(ServerClientCatalogEncoding.EncodeStdItemCatalog(new[] { "A" }, ascii)) == "4C4E78",
    "one-byte-name 6-bit padding vector");
Check(ServerClientCatalogEncoding.EncodeStdItemCatalog(Array.Empty<string>(), ascii).Length == 0,
    "empty catalog encodes as empty AnsiString");
host = new CatalogHost();
ServerClientCatalogEncoding.SaveStdItemList(999, stdEncoded, ascii, host);
Check(host.ItemNames.SequenceEqual(new[] { "A", "B" }) && host.Acks.Single().Ident == 11016,
    "standard item decoder and acknowledgement");

// AnsiString code page must be explicit, never inherited from this machine's .NET default.
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var gbk = Encoding.GetEncoding(936);
byte[] chinese = ServerClientCatalogEncoding.EncodeStdItemCatalog(new[] { "火球", "药水" }, gbk);
Check(Convert.ToHexString(chinese) == "6A7B3F43785E7B4E66586A6A476C", "explicit GBK Chinese byte vector");
host = new CatalogHost();
ServerClientCatalogEncoding.SaveStdItemList(0, chinese, gbk, host);
Check(host.ItemNames.SequenceEqual(new[] { "火球", "药水" }), "GBK names decode correctly");

// Width boundaries narrow to Delphi Word/one-byte enum only after positive ID validation.
host = new CatalogHost();
byte[] edge = EDcode.Encode6BitBuf(ascii.GetBytes("257/65536/edge/0/0/stop/1/2/later/"));
ServerClientCatalogEncoding.SaveMagicList(0, edge, ascii, host);
Check(host.MagicEntries.SequenceEqual(new[] { (Id: (ushort)0, Name: "edge", Attr: (byte)1) }),
    "positive ID narrows to Word and attribute narrows to enum storage");
Check(host.Acks.Single().Recog == 1, "malformed later record still acknowledged after partial load");

// GetValidStr3's active AnsiString overload skips repeated slash delimiters when a token exists.
host = new CatalogHost();
ServerClientCatalogEncoding.SaveMagicList(0, EDcode.Encode6BitBuf(ascii.GetBytes("0/1/A//1/2/B/")), ascii, host);
Check(host.MagicEntries.Select(m => m.Name).SequenceEqual(new[] { "A", "B" }), "repeated slash delimiters skipped");

// A delimiter-only remainder is a nonempty token in the source and is preserved as an item.
host = new CatalogHost();
ServerClientCatalogEncoding.SaveStdItemList(0, EDcode.Encode6BitBuf(ascii.GetBytes("///")), ascii, host);
Check(host.ItemNames.SequenceEqual(new[] { "///" }), "delimiter-only token semantics");

// Invalid encoded input returns a zeroed string of the precomputed decoded length, not an
// empty array: Delphi DecodeString ignores Decode6BitBuf's zero return value.
host = new CatalogHost();
ServerClientCatalogEncoding.SaveStdItemList(0, new byte[] { 0x01, 0x02, 0x03, 0x04 }, ascii, host);
Check(host.ItemNames.Single() == "\0\0\0", "invalid six-bit input retains allocated zero bytes");

// Empty input still unloads the previous catalog and returns an acknowledgement + zero-count log.
host = new CatalogHost();
ServerClientCatalogEncoding.SaveMagicList(1, Array.Empty<byte>(), ascii, host);
Check(host.Events.SequenceEqual(new[] { "UnloadMagic", "Ack:11015:1:0:0:0", "Log:技能数据库读取完成(0)..." }),
    "empty catalog sequence");

// Host exceptions are not caught by these Delphi methods and prevent later response/log calls.
foreach (string point in new[] { "UnloadMagic", "AddMagic", "Ack", "Log" })
{
    host = new CatalogHost { FailOn = point };
    Exception? error = null;
    try { ServerClientCatalogEncoding.SaveMagicList(0, encoded, ascii, host); }
    catch (Exception ex) { error = ex; }
    Check(error is CatalogFailure && host.LastFailure == point, point + " exception propagation");
    Check(host.Events.Last().StartsWith(point, StringComparison.Ordinal), point + " stops later effects");
}

// Encoder fallback exceptions must surface rather than silently alter the wire text.
var strictAscii = Encoding.GetEncoding("us-ascii", EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
bool encoderFailed = false;
try { _ = ServerClientCatalogEncoding.EncodeStdItemCatalog(new[] { "火" }, strictAscii); }
catch (EncoderFallbackException) { encoderFailed = true; }
Check(encoderFailed, "explicit encoder fallback failure propagates");

Console.WriteLine("ServerClient catalog byte vectors, boundaries and exception checks passed.");

sealed class CatalogHost : IServerClientCatalogHost
{
    public List<(ushort Id, string Name, byte Attr)> MagicEntries { get; } = new();
    public List<string> ItemNames { get; } = new();
    public List<DefaultMessage> Acks { get; } = new();
    public List<string> Events { get; } = new();
    public string? FailOn { get; init; }
    public string? LastFailure { get; private set; }
    public int MagicCount => MagicEntries.Count;
    public int StdItemCount => ItemNames.Count;

    public void UnloadMagicList()
    {
        Record("UnloadMagic");
        MagicEntries.Clear();
    }
    public void AddMagic(ushort magicId, string name, byte magicAttrOrdinal)
    {
        Record($"AddMagic:{magicId}:{name}:{magicAttrOrdinal}", "AddMagic");
        MagicEntries.Add((magicId, name, magicAttrOrdinal));
    }
    public void UnloadStdItemList()
    {
        Record("UnloadStdItem");
        ItemNames.Clear();
    }
    public void AddStdItemName(string name)
    {
        Record("AddStdItem:" + name, "AddStdItem");
        ItemNames.Add(name);
    }
    public void SendAcknowledgement(DefaultMessage message)
    {
        Record($"Ack:{message.Ident}:{message.Recog}:{message.Param}:{message.Tag}:{message.Series}", "Ack");
        Acks.Add(message);
    }
    public void WriteLog(string message) => Record("Log:" + message, "Log");

    private void Record(string text, string? point = null)
    {
        Events.Add(text);
        string failurePoint = point ?? text;
        if (FailOn != failurePoint) return;
        LastFailure = failurePoint;
        throw new CatalogFailure(failurePoint + " failed");
    }
}

sealed class CatalogFailure(string message) : Exception(message);
