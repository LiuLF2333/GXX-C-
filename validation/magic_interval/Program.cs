using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

using var list = new MagicIntervalList();
Check(list.Count == 0 && list[0] is null && list[-1] is null, "initial state and bounds");
var late = list.Add(120, 500u)!;
var early = list.Add(7, 35u)!;
Check(list.Add(120) is null, "duplicates disabled");
Check(list.Count == 2 && list[0] == early && list[1] == late, "sorted insertion");
Check(ReferenceEquals(list.Find(120), late), "find returns mutable entry");
late.Interval = 650;
Check(list.Find(120)!.Interval == 650, "entry mutation is shared");
Check(!list.Search(50, out int insertion) && insertion == 1, "missing key lower bound");

list.Duplicates = true;
var duplicateA = list.Add(120, 1u)!;
var duplicateB = list.Add(120, 2u)!;
Check(list.Search(120, out int firstMatch) && firstMatch == 1, "duplicate search index");
Check(list[1] == duplicateB && list[2] == duplicateA && list[3] == late,
    "duplicates insert at the lower bound");

string tempDirectory = Path.Combine(Path.GetTempPath(), "magic-interval-check-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(tempDirectory);
string path = Path.Combine(tempDirectory, "interval.ini");
try
{
    list.SaveToFile(path);
    string[] saved = File.ReadAllLines(path);
    Check(saved.SequenceEqual(new[] { "7=35", "120=2", "120=1", "120=650" }), "saved sorted entries");

    using var loaded = new MagicIntervalList();
    loaded.LoadFromFile(path);
    Check(loaded.Count == 2 && loaded.Find(7)!.Interval == 35 && loaded.Find(120)!.Interval == 2,
        "load ignores duplicate ids by default");

    File.WriteAllText(path, "9=$2A\r\n9=99\r\n$10=17\r\n70000=3\r\n-1=4\r\n11=-1\r\n\u001f12\u001f=\u001f8\u001f\r\n\u00A09=5\r\n13=\u00A06\r\nignored\r\n");
    loaded.LoadFromFile(path);
    Check(loaded.Count == 4, "invalid rows skipped, duplicate id ignored, and Delphi control-space trimming applied");
    Check(loaded.Find(9)!.Interval == 42 && loaded.Find(16)!.Interval == 17 &&
          loaded.Find(unchecked((ushort)70000))!.Interval == 3 && loaded.Find(12)!.Interval == 8 &&
          loaded.Find(13) is null, "Delphi integer parsing, Word conversion, and ASCII-only trim preserve NBSP");

    string missing = Path.Combine(tempDirectory, "missing.ini");
    loaded.LoadFromFile(missing);
    Check(loaded.Count == 4, "missing file preserves current list");
}
finally
{
    Directory.Delete(tempDirectory, recursive: true);
}

var lockList = new MagicIntervalList();
lockList.Lock();
lockList.Lock();
lockList.Unlock();
lockList.Unlock();
lockList.Dispose();

Console.WriteLine("MagicIntervalUtils checks passed.");
