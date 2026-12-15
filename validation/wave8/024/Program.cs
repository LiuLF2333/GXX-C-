using System.Globalization;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.RecoveredSlices;

var filenames = new List<string> { "Gui\\Mir.UI", "Gui\\Other.UI", "gui\\mir.ui" };

Assert(DxShareFileNameIndexPolicy.IndexOfDefaultTStringList(filenames, "Gui\\Mir.UI") == 0,
    "returns first exact match");
Assert(DxShareFileNameIndexPolicy.IndexOfDefaultTStringList(filenames, "gUi\\mIr.uI") == 0,
    "default TStringList lookup is case-insensitive and returns first duplicate");
Assert(DxShareFileNameIndexPolicy.IndexOfDefaultTStringList(filenames, "missing.ui") == -1,
    "missing string returns -1");
CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
Assert(DxShareFileNameIndexPolicy.IndexOfDefaultTStringList(new[] { "I" }, "i") == 0,
    "filename lookup is locale-independent for ASCII casing");
Assert(DxShareFileNameIndexPolicy.IndexOfDefaultTStringList(new[] { "I" }, "ı") == -1,
    "filename lookup does not apply Turkish dotless-i casing");
Assert(DxShareFileNameIndexPolicy.IndexOfDefaultTStringList(new[] { "É" }, "é") == -1,
    "filename lookup preserves non-ASCII case distinctions");
Assert(filenames.Count == 3, "lookup does not mutate the list");

Console.WriteLine("DxShare TStringList index policy checks passed.");

static void Assert(bool condition, string description)
{
    if (!condition)
        throw new InvalidOperationException("Failed: " + description);
}
