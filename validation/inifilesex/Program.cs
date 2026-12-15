using System.Globalization;
using System.Text;
using GameOfGeeM2.CSharp.Common;

var temp = Path.Combine(Path.GetTempPath(), "IniFilesEx-" + Guid.NewGuid().ToString("N") + ".ini");
File.WriteAllText(temp, "; comment\n[ Main ]\n Number = 0x2A \nName=old\nName = new\nFlag=1\n[empty]\n", new UTF8Encoding(false));
try
{
    using var ini = new TMemIniFileEx(temp, encoding: new UTF8Encoding(false));
    Assert(ini.ReadInteger("main", "Number", 0) == 42, "hex integer");
    Assert(ini.ReadString("MAIN", "name", "missing") == "new", "duplicate/hash latest key");
    Assert(ini.ReadBool("main", "flag", false), "boolean");
    Assert(ini.SectionExists("Main"), "section exists");
    Assert(!ini.SectionExists("empty"), "empty section exists only by name, with no keys");
    Assert(ini.ValueExists("main", "NAME"), "case-insensitive ValueExists");

    ini.WriteString("main", "Added", "  spaced  ");
    ini.WriteInteger("main", "Negative", -9);
    ini.WriteFloat("main", "Pi", 3.5);
    Assert(ini.ReadInteger("main", "negative", 0) == -9, "integer roundtrip");
    Assert(Math.Abs(ini.ReadFloat("main", "pi", 0) - 3.5) < 0.0001, "float roundtrip");

    using var source = new MemoryStream(new byte[] { 1, 2, 0xFE, 0xFF });
    source.Position = 1;
    ini.WriteBinaryStream("main", "blob", source);
    Assert(source.Position == 1, "MemoryStream write preserves input position");
    using var target = new MemoryStream();
    target.WriteByte(0x99);
    target.Position = 1;
    Assert(ini.ReadBinaryStream("main", "blob", target) == 3, "binary count");
    Assert(target.Position == 1 && target.ToArray().SequenceEqual(new byte[] { 0x99, 2, 0xFE, 0xFF }), "binary stream data/position");

    using var middle = new MemoryStream();
    middle.Write(Enumerable.Range(1, 10).Select(i => (byte)i).ToArray());
    middle.Position = 2;
    ini.WriteString("main", "middle", "AABBCC");
    Assert(ini.ReadBinaryStream("main", "middle", middle) == 3, "middle-position binary count");
    Assert(middle.Position == 2 && middle.Length == 13, "binary read extends memory stream by decoded byte count at a middle position");
    Assert(middle.ToArray().Take(5).SequenceEqual(new byte[] { 1, 2, 0xAA, 0xBB, 0xCC }), "middle-position binary overwrite");

    ini.UpdateFile();
    using var reloaded = new TMemIniFileEx(temp, encoding: new UTF8Encoding(false));
    Assert(reloaded.ReadString("main", "Added", "") == "spaced", "trimmed INI value parse");
    Assert(reloaded.ReadInteger("main", "Number", 0) == 42, "file save reload");

    var hash = new TStringHashEx(17);
    hash.Add("alpha", 1); hash.Add("alpha", 2);
    Assert(hash.ValueOf("alpha") == 2, "hash duplicate order");
    Assert(hash.Modify("alpha", 3) && hash.ValueOf("alpha") == 3, "hash modify");
    hash.Remove("alpha");
    Assert(hash.ValueOf("alpha") == 1, "hash removes first bucket item");

    var list = new THashedStringListEx();
    list.Add("One=1"); list.Add("Two=2"); list.Add("ONE=3");
    Assert(list.IndexOfName("one") == 2, "hashed list duplicate name latest");
    list.CaseSensitive = true;
    Assert(list.IndexOfName("one") == -1 && list.IndexOfName("ONE") == 2, "case sensitive rebuild");
    Console.WriteLine("IniFilesEx managed compatibility checks passed.");
}
finally
{
    File.Delete(temp);
}

static void Assert(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException("Failed: " + label);
}
