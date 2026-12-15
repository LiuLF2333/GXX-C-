using System.Globalization;
using System.Text;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static byte[] Preamble(Encoding encoding, string text)
{
    byte[] body = encoding.GetBytes(text);
    return [.. encoding.GetPreamble(), .. body];
}

const string iniText = "[Main]\r\nname=値\r\nnumber=0x2A\r\n[Next]\r\nflag=-2\r\n";
foreach ((Encoding encoding, string label) in new (Encoding, string)[]
{
    (new UTF8Encoding(true), "UTF-8"),
    (new UnicodeEncoding(false, true), "UTF-16 LE"),
    (new UnicodeEncoding(true, true), "UTF-16 BE"),
    (new UTF32Encoding(false, true), "UTF-32 LE"),
    (new UTF32Encoding(true, true), "UTF-32 BE")
})
{
    using var bomIni = new TMemoryIniFile(Preamble(encoding, iniText), Encoding.Latin1);
    Check(bomIni.ReadString("Main", "name", "missing") == "値", $"{label} BOM was not detected");
    Check(bomIni.ReadInteger("Main", "number", -1) == 42, $"{label} numeric value was not parsed");
}

using (var absent = new TMemoryIniFile("[main]\nblank=\n"))
{
    Check(absent.LoadOK, "parsed INI should set LoadOK");
    Check(absent.ReadString("missing", "key", "fallback") == "fallback", "missing section default");
    Check(absent.ReadString("main", "missing", "fallback") == "fallback", "missing key default");
    Check(absent.ReadString("main", "blank", "fallback") == "", "empty value differs from absent key");
    Check(absent.ReadString("MAIN", "blank", "fallback") == "", "section lookup should be case insensitive");
    Check(absent.ReadString("main", "BLANK", "fallback") == "fallback", "key lookup should be case sensitive");
}

using (var duplicates = new TMemoryIniFile("[dup]\nk=first\nk=second\n[dup]\nk=third\n"))
{
    Check(duplicates.Sections.Count == 2, "duplicate sections should be retained");
    Check(duplicates.ReadString("dup", "k", "missing") == "first", "duplicate section lookup should follow sorted section search");
    Check(duplicates.ReadString(0, "k", "missing") == "third", "sorted duplicate section order");
    var values = new List<string>();
    duplicates.ReadSection("dup", values);
    Check(values.SequenceEqual(new[] { "first", "second" }), "ReadSection should append values for the looked-up section");
    duplicates.WriteString("dup", "k", "updated");
    Check(duplicates.ReadString("dup", "k", "missing") == "updated", "writing a duplicate key updates only its first match");
    Check(duplicates.ReadString(0, "k", "missing") == "third", "write leaves other duplicate sections unchanged");
}

using (var numbers = new TMemoryIniFile("[n]\ndecimal=-12\nhex=0XFF\ninvalid=wat\nzero=0\n"))
{
    Check(numbers.ReadInteger("n", "decimal", 5) == -12, "signed decimal parse");
    Check(numbers.ReadInteger("n", "hex", 5) == 255, "hex parse");
    Check(numbers.ReadInteger("n", "invalid", 5) == 5, "invalid integer default");
    Check(numbers.ReadInteger("n", "absent", 5) == 5, "absent integer default");
    Check(!numbers.ReadBool("n", "zero", true), "integer-backed boolean false");
    Check(numbers.ReadBool("n", "decimal", false), "nonzero integer-backed boolean true");
    numbers.WriteInteger("n", "new", -17);
    numbers.WriteBool("n", "enabled", true);
    Check(numbers.ReadInteger("n", "new", 0) == -17, "integer write/read");
    Check(numbers.ReadBool("n", "enabled", false), "boolean write/read");
}

using (var times = new TMemoryIniFile("[t]\ntime=6/2/2024 3:04:05 PM\n"))
{
    DateTime expected = DateTime.Parse("6/2/2024 3:04:05 PM", CultureInfo.CurrentCulture);
    Check(times.ReadTime("t", "time", DateTime.MinValue).TimeOfDay == expected.TimeOfDay, "named ReadTime uses locale-aware date-time parsing");
    Check(times.ReadTime(0, "time", DateTime.MinValue).TimeOfDay == expected.TimeOfDay, "indexed ReadTime matches named overload");
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var cp1252 = Encoding.GetEncoding(1252);
byte[] legacyBytes = [.. cp1252.GetBytes("[Main]\nname="), 0x80];
using (var legacy = new TMemoryIniFile(legacyBytes, cp1252))
    Check(legacy.ReadString("Main", "name", "missing") == "€", "configured ANSI encoding");
using (var defaultEncodingProbe = new TMemoryIniFile())
{
    Check(Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage).CodePage ==
          defaultEncodingProbe.LegacyEncoding.CodePage, "default encoding should use the active ANSI code page");
    using var defaultEncoded = new TMemoryIniFile(defaultEncodingProbe.LegacyEncoding.GetBytes("[Main]\nkey=value"));
    Check(defaultEncoded.ReadString("Main", "key", "missing") == "value", "default legacy encoding should parse ANSI bytes");
}

string tempPath = Path.Combine(Path.GetTempPath(), $"memoryini-{Guid.NewGuid():N}.ini");
try
{
    using var saved = new TMemoryIniFile("[LongSection]\nkey=some much longer old value\n");
    saved.SaveToFile(tempPath);
    long firstLength = new FileInfo(tempPath).Length;
    saved.WriteString("LongSection", "key", "x");
    saved.SaveToFile(tempPath);
    byte[] secondBytes = File.ReadAllBytes(tempPath);
    Check(secondBytes.Length < firstLength, "shorter save should truncate the previous file contents");
    Check(!Encoding.Latin1.GetString(secondBytes).Contains("much longer", StringComparison.Ordinal), "trailing old bytes remain after save");

    File.WriteAllBytes(tempPath, Preamble(new UTF8Encoding(true), "[BomFile]\nkey=€\n"));
    saved.LoadFromFile(tempPath);
    Check(saved.LoadOK && saved.ReadString("BomFile", "key", "missing") == "€", "UTF-8 BOM file load");
}
finally
{
    if (File.Exists(tempPath)) File.Delete(tempPath);
}

Console.WriteLine("MemoryIniFiles checks passed.");
