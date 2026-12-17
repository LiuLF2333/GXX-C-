using System.Text;
using System.IO;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// TList: identity-based pointers, exchange, delete/remove, and shallow assign.
using (PluginTList list = PluginImplement.TListCreate())
using (PluginTList copy = PluginImplement.TListCreate())
{
    PluginImplement.TListAdd(list, 0x11);
    PluginImplement.TListAdd(list, 0x22);
    Check(PluginImplement.TListCount(list) == 2 && PluginImplement.TListGetItem(list, 0) == 0x11,
        "add appends values through the void Delphi export");
    PluginImplement.TListInsert(list, 1, 0x33);
    PluginImplement.TListExchange(list, 0, 2);
    Check(PluginImplement.TListGetItem(list, 0) == 0x22 && PluginImplement.TListGetItem(list, 2) == 0x11, "exchange");
    Check(PluginImplement.TListIndexOf(list, 0x33) == 1, "pointer index");
    PluginImplement.TListCopyTo(list, copy);
    PluginImplement.TListDelete(list, 1);
    PluginImplement.TListRemove(copy, 0x33);
    Check(PluginImplement.TListCount(list) == 2 && PluginImplement.TListCount(copy) == 2, "independent shallow copy");
    PluginImplement.TListClear(list);
    Check(PluginImplement.TListCount(list) == 0 && PluginImplement.TListCount(copy) == 2, "clear independent list");
}

Encoding ansi = new UTF8Encoding(false, true); // injected test encoding; production passes the server ANSI code page.
using (PluginStringList list = PluginImplement.TStringListCreate(ansi))
using (PluginStringList copy = PluginImplement.TStringListCreate(ansi))
{
    PluginImplement.TStringListAddObject(list, "beta", 0xB);
    PluginImplement.TStringListAddObject(list, "Alpha", 0xA);
    PluginImplement.TStringListAdd(list, "alpha");
    Check(PluginImplement.TStringListCount(list) == 3, "unsorted accepts values");
    Check(PluginImplement.TStringListIndexOf(list, "ALPHA") == 1, "default case-insensitive comparison");
    Check(PluginImplement.TStringListIndexOfObject(list, 0xB) == 0, "object identity search");
    PluginImplement.TStringListSetCaseSensitive(list, true);
    Check(PluginImplement.TStringListIndexOf(list, "alpha") == 2 && PluginImplement.TStringListIndexOf(list, "ALPHA") == -1, "case-sensitive comparison");

    PluginImplement.TStringListSetSorted(list, true);
    Check(PluginImplement.TStringListFind(list, "beta", out int betaIndex) && list.GetString(betaIndex) == "beta", "sorted find");
    PluginImplement.TStringListSetDuplicates(list, false);
    int beforeIgnore = list.Count;
    PluginImplement.TStringListAdd(list, "beta");
    Check(list.Count == beforeIgnore, "sorted duplicate ignore");
    PluginImplement.TStringListSetDuplicates(list, true);
    PluginImplement.TStringListAdd(list, "beta");
    Check(list.Count == beforeIgnore + 1, "sorted duplicate accept");
    PluginImplement.TStringListSetSorted(list, false);

    byte[] serialized = list.GetTextBytes();
    PluginImplement.TStringListSetText(copy, serialized);
    Check(copy.Count == list.Count, "text line count");
    Check(copy.GetTextBytes().SequenceEqual(serialized), "text round trip with CRLF and ANSI encoding");

    byte[] shortBuffer = new byte[serialized.Length];
    uint reported = (uint)shortBuffer.Length;
    Check(!PluginImplement.TStringListGetText(list, shortBuffer, ref reported) && reported == serialized.Length, "buffer contract requires NUL space");
    byte[] enough = new byte[serialized.Length + 1];
    reported = (uint)enough.Length;
    Check(PluginImplement.TStringListGetText(list, enough, ref reported) && reported == serialized.Length && enough[^1] == 0, "text copy with trailing NUL");
    reported = (uint)serialized.Length;
    Check(!PluginImplement.TStringListGetText(list, enough, ref reported) && reported == serialized.Length,
        "text copy honors advertised native buffer capacity");

    byte[] itemBuffer = new byte[6];
    reported = (uint)itemBuffer.Length;
    Check(PluginImplement.TStringListGetItem(list, 0, itemBuffer, ref reported) && itemBuffer[reported] == 0, "item copy with trailing NUL");
    PluginImplement.TStringListCopyTo(list, copy);
    Check(copy.Count == list.Count && copy.CaseSensitive == list.CaseSensitive && copy.Sorted == list.Sorted, "string-list Assign copies contents and options");
}

using (PluginStringList sorted = PluginImplement.TStringListCreate(ansi))
{
    PluginImplement.TStringListAdd(sorted, "alpha");
    PluginImplement.TStringListAdd(sorted, "Beta");
    PluginImplement.TStringListSetSorted(sorted, true);
    Check(sorted.GetString(0) == "alpha" && sorted.GetString(1) == "Beta", "sorted list starts in case-insensitive order");

    PluginImplement.TStringListSetCaseSensitive(sorted, true);
    Check(sorted.GetString(0) == "Beta" && sorted.GetString(1) == "alpha", "changing CaseSensitive resorts an already-sorted list");
    Check(PluginImplement.TStringListFind(sorted, "alpha", out int alphaIndex) && alphaIndex == 1,
        "binary find uses the re-sorted case-sensitive order");

    int sortedCount = sorted.Count;
    bool insertRejected = false;
    try { PluginImplement.TStringListInsertObject(sorted, 1, "middle", 0x22); }
    catch (InvalidOperationException) { insertRejected = true; }
    Check(insertRejected && sorted.Count == sortedCount && sorted.GetString(0) == "Beta" && sorted.GetString(1) == "alpha",
        "InsertObject rejects insertion into a sorted TStringList without changing it");

    PluginImplement.TStringListSetSorted(sorted, false);
    PluginImplement.TStringListInsert(sorted, 1, "middle");
    Check(sorted.GetString(1) == "middle", "Insert remains available in unsorted mode");
}

// TMemoryStream: reads/writes, Delphi seek-origin ordinals, clear, and resize.
using (PluginMemoryStream stream = PluginImplement.TMemoryStreamCreate())
{
    byte[] bytes = { 0, 1, 2, 0xFE, 0xFF };
    Check(PluginImplement.TMemoryStreamWrite(stream, bytes) == bytes.Length, "stream write count");
    Check(PluginImplement.TMemoryStreamGetSize(stream) == bytes.Length, "stream size");
    Check(PluginImplement.TMemoryStreamSeek(stream, 1, 0) == 1, "seek from begin");
    byte[] middle = new byte[2];
    Check(PluginImplement.TMemoryStreamRead(stream, middle) == 2 && middle.SequenceEqual(new byte[] { 1, 2 }), "stream read bytes");
    Check(PluginImplement.TMemoryStreamSeek(stream, -1, 2) == bytes.Length - 1, "seek from end");
    Check(PluginImplement.TMemoryStreamRead(stream, new byte[2]) == 1, "short read at end");
    PluginImplement.TMemoryStreamSetSize(stream, 3);
    Check(PluginImplement.TMemoryStreamGetSize(stream) == 3, "resize stream");
    PluginImplement.TMemoryStreamClear(stream);
    Check(PluginImplement.TMemoryStreamGetSize(stream) == 0 && PluginImplement.TMemoryStreamGetPosition(stream) == 0, "clear stream");
    Check(PluginImplement.TMemoryStreamSeek(stream, 0, 3) == 0 &&
          PluginImplement.TMemoryStreamGetPosition(stream) == 0,
        "ignore invalid Delphi origin ordinal and preserve position");

    string file = Path.Combine(Path.GetTempPath(), $"plugin-implement-{Guid.NewGuid():N}.bin");
    try
    {
        PluginImplement.TMemoryStreamSaveToFile(stream, file);
        using PluginMemoryStream loaded = PluginImplement.TMemoryStreamCreate();
        PluginImplement.TMemoryStreamLoadFromFile(loaded, file);
        Check(PluginImplement.TMemoryStreamGetSize(loaded) == 0, "empty stream file round trip");
        PluginImplement.TMemoryStreamWrite(loaded, new byte[] { 9, 8, 7 });
        nint memory = PluginImplement.TMemoryStreamMemory(loaded);
        Check(memory != 0, "memory helper exposes non-empty stream bytes");
        PluginImplement.TMemoryStreamSaveToFile(loaded, file);
        Check(File.ReadAllBytes(file).SequenceEqual(new byte[] { 9, 8, 7 }), "stream file save bytes");
    }
    finally { if (File.Exists(file)) File.Delete(file); }
}

string textFile = Path.Combine(Path.GetTempPath(), $"plugin-implement-{Guid.NewGuid():N}.txt");
try
{
    File.WriteAllBytes(textFile, ansi.GetBytes("one\r\ntwo\nthree"));
    using PluginStringList loaded = PluginImplement.TStringListCreate(ansi);
    PluginImplement.TStringListLoadFromFile(loaded, textFile);
    Check(loaded.Count == 3 && loaded.GetString(2) == "three", "string-list file load parses CRLF/LF");
    PluginImplement.TStringListSaveToFile(loaded, textFile);
    Check(File.ReadAllBytes(textFile).SequenceEqual(ansi.GetBytes("one\r\ntwo\r\nthree\r\n")), "string-list file save uses CRLF");
}
finally { if (File.Exists(textFile)) File.Delete(textFile); }

Console.WriteLine("PluginImplement collection, ANSI buffer, and stream checks passed.");
