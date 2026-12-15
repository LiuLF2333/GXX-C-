using System.Text;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static byte[] Utf8Bom(string text) => [0xEF, 0xBB, 0xBF, .. Encoding.UTF8.GetBytes(text)];

string input = "; comment\r\n" +
    "[ Main ]\r\n" +
    "  First = one ; inline\r\n" +
    "Name=old\r\n" +
    "NAME = new\r\n" +
    "Blank=\r\n" +
    "Quoted=\"left = right ; still quoted\"\r\n" +
    "Caption=雪\r\n" +
    "#tag=hash comment marker is data\r\n" +
    "[main]\r\n" +
    "Name=third\r\n" +
    "[empty]\r\n" +
    "  ; another comment\r\n";
var storage = new RecordingStorage(Utf8Bom(input));
var ini = new TMemIniFileEx("virtual.ini", storage, new UTF8Encoding(false));

var trimIni = new TMemIniFileEx("", new RecordingStorage([]));
trimIni.SetStrings(["[s]", " Key\u00A0 = \u00A0value\u00A0 "]);
Check(trimIni.ReadString("s", "Key\u00A0", "missing") == "\u00A0value\u00A0",
    "SysUtils.Trim removes ASCII control/space but preserves U+00A0 in key and value");

Check(storage.Events.SequenceEqual(["exists", "read"]), "load checks and reads the file once");
Check(ini.ReadSectionsList().SequenceEqual(["Main", "empty"]), "duplicate sections merge and keep the first spelling/order");
Check(ini.ReadString("MAIN", "name", "missing") == "third", "latest duplicate key wins across duplicate sections");
Check(ini.ReadString("main", "first", "missing") == "one ; inline", "trim around equals but preserve inline semicolon");
Check(ini.ReadString("main", "blank", "missing") == string.Empty && ini.ValueExists("main", "BLANK"), "blank value remains a present key");
Check(ini.ReadString("main", "quoted", "missing") == "\"left = right ; still quoted\"", "quotes and embedded delimiters stay literal");
Check(ini.ReadString("main", "caption", "missing") == "雪", "UTF-8 BOM and Unicode text load");
Check(ini.ReadString("main", "#tag", "missing") == "hash comment marker is data", "only semicolon-leading lines are comments");
Check(ini.ReadSectionsList().Contains("empty") && !ini.SectionExists("empty"), "an empty section is listed but SectionExists requires a key");

ini.CaseSensitive = true;
Check(ini.ReadString("Main", "NAME", "missing") == "new", "case-sensitive key lookup distinguishes duplicate spellings");
Check(ini.ReadString("Main", "Name", "missing") == "third", "exact duplicate key lookup returns the last exact match");
Check(ini.ReadString("main", "Name", "missing") == "missing", "case-sensitive section lookup distinguishes casing");
ini.CaseSensitive = false;

ini.WriteString("main", "NAME", "updated");
Check(storage.Events.SequenceEqual(["exists", "read"]), "memory writes do not save implicitly");
ini.UpdateFile();
Check(storage.Events.SequenceEqual(["exists", "read", "write"]), "UpdateFile performs one write after loading");
string saved = new UTF8Encoding(false).GetString(storage.LastWrite!);
Check(storage.LastWrite!.Length < 3 || !storage.LastWrite.AsSpan(0, 3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF }), "configured no-BOM encoding is honored when saving");
Check(saved.Contains("[Main]\r\n", StringComparison.Ordinal) && saved.IndexOf("[Main]", StringComparison.Ordinal) < saved.IndexOf("[empty]", StringComparison.Ordinal), "save keeps section order and original spelling");
Check(saved.Contains("Name=old\r\nNAME=new\r\nBlank=\r\n", StringComparison.Ordinal)
    && saved.Contains("NAME=updated\r\n", StringComparison.Ordinal), "write replaces only the last matching duplicate and retains prior entries");
Check(saved.EndsWith("[empty]\r\n\r\n", StringComparison.Ordinal), "save emits the blank line after the final section");

var autoStorage = new RecordingStorage(Utf8Bom("[s]\r\nkey=value\r\n"));
using (var auto = new TIniFileEx("auto.ini", autoStorage, new UTF8Encoding(false)))
    auto.WriteString("s", "key", "changed");
Check(autoStorage.Events.SequenceEqual(["exists", "read", "write"]), "TIniFileEx flushes during disposal after load and mutation");
Check(new UTF8Encoding(false).GetString(autoStorage.LastWrite!).Contains("key=changed", StringComparison.Ordinal), "dispose flushes the current image");

string absentDirectory = Path.Combine(Path.GetTempPath(), "IniFilesEx-missing-" + Guid.NewGuid().ToString("N"));
var pathIni = new TIniFileEx(Path.Combine(absentDirectory, "nested.ini"), encoding: new UTF8Encoding(false));
pathIni.WriteString("s", "key", "value");
bool missingParentRejected = false;
try { pathIni.Dispose(); }
catch (DirectoryNotFoundException) { missingParentRejected = true; }
Check(missingParentRejected && !Directory.Exists(absentDirectory), "save fails without creating a missing parent directory");

Console.WriteLine("wave14 common_inifiles checks passed");

sealed class RecordingStorage(byte[] initial) : IIniFileStorage
{
    public List<string> Events { get; } = [];
    public byte[]? LastWrite { get; private set; }
    public bool Exists(string path) { Events.Add("exists"); return true; }
    public byte[] ReadAllBytes(string path) { Events.Add("read"); return initial; }
    public void WriteAllBytes(string path, ReadOnlySpan<byte> bytes) { Events.Add("write"); LastWrite = bytes.ToArray(); }
}

static class IniChecks
{
    public static List<string> ReadSectionsList(this TMemIniFileEx ini)
    {
        var sections = new List<string>();
        ini.ReadSections(sections);
        return sections;
    }
}
