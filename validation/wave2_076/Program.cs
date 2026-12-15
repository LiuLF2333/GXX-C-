using System.Runtime.CompilerServices;
using GameOfGeeM2.CSharp.MircroServer;

Assert(Enum.GetUnderlyingType(typeof(ShareKind)) == typeof(byte), "ShareKind storage width");
Assert(Unsafe.SizeOf<ShareKind>() == 1, "ShareKind occupies one byte");
Assert((byte)ShareKind.Pak == 0 && (byte)ShareKind.Wzl == 1 && (byte)ShareKind.Wav == 2 &&
       (byte)ShareKind.Map == 3 && (byte)ShareKind.Other == 4, "share kind ordinals");

List<SharedResourceEntry>? shared = null;
Dictionary<string, string>? passwords = null;
UShareData.EnsureShareContainers(ref shared, ref passwords);
Assert(shared is { Count: 0 } && passwords is { Count: 0 }, "null host containers initialized");
UShareData.EnsureShareContainers(ref shared, ref passwords);
Assert(shared is { Count: 0 } && passwords is { Count: 0 }, "existing host containers retained");

shared!.Add(new("c:\\game\\data\\a.pak", ShareKind.Pak));
shared.Add(new("c:\\game\\data\\b.pak", ShareKind.Pak));
shared.Add(new("c:\\game\\wav\\theme.wav", ShareKind.Wav));
passwords!["stale"] = "stale";
var source = new FakeFiles(true,
[
    "c:\\game\\data\\a.pak|cipher-1",
    "C:\\GAME\\DATA\\B.PAK|cipher-2",
    "c:\\game\\data\\a.pak|", // empty password does not replace seed/previous value
    "without-delimiter",
    "first|second|third" // Pos uses the first delimiter and preserves remaining pipes
]);
UShareData.LoadSharePasswords(shared, passwords, "c:\\app\\", source);
Assert(source.LastRequestedPath == "c:\\app\\pak.txt", "literal AppPath + pak.txt concatenation");
Assert(!passwords.ContainsKey("stale"), "dictionary clears before reload");
Assert(passwords["c:\\game\\data\\a.pak"] == "cipher-1", "kind=Pak seed overridden by parsed password");
Assert(passwords["c:\\game\\data\\b.pak"] == "cipher-2", "lowercase head key");
Assert(passwords["first"] == "second|third", "first pipe splitting");
Assert(passwords.Count == 3, "empty/invalid lines ignored and non-Pak kinds excluded");
Assert(UShareData.ShareDictCount(passwords) == 3 && UShareData.ShareDictCount(null) == 0, "dict count helper");

passwords["old"] = "old";
var absent = new FakeFiles(false, []);
UShareData.LoadSharePasswords(shared, passwords, "", absent);
Assert(absent.LastRequestedPath == "pak.txt", "empty app path fallback");
Assert(passwords.Count == 2 && passwords["c:\\game\\data\\a.pak"] == "" && passwords["c:\\game\\data\\b.pak"] == "", "no pak.txt leaves empty-password seeds");

var capture = new CaptureSink();
UShareData.AddSharedResource(capture, "x.map", ShareKind.Map);
Assert(capture.Entry == new SharedResourceEntry("x.map", ShareKind.Map), "sink receives exact path and kind");
Console.WriteLine("uShareData compatibility checks passed.");

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("Failed: " + message);
}

sealed class FakeFiles(bool exists, IReadOnlyList<string> lines) : ISharePasswordFileSource
{
    public string? LastRequestedPath { get; private set; }
    public bool FileExists(string fileName)
    {
        LastRequestedPath = fileName;
        return exists;
    }
    public IReadOnlyList<string> ReadAllLines(string fileName) => lines;
}

sealed class CaptureSink : IShareListSink
{
    public SharedResourceEntry? Entry { get; private set; }
    public void Add(string path, ShareKind kind) => Entry = new(path, kind);
}
