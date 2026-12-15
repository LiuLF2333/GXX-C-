using System.Text;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

Check(M2DefinitionConstants.POISON_STONE == 5 && M2DefinitionConstants.STATE_NEW_CURSE == 17, "state constants");
Check((int)TUseItemFrom.uitPetBag == 2 && (int)TCompareType.ctNotEqual == 6, "enum ordinals");
string sourcePascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Definition.pas"));
string sourceProjectConfig = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Server.cfg"));
Check(sourceProjectConfig.Contains("-$Z1", StringComparison.OrdinalIgnoreCase), "Delphi project selects one-byte enums");
Check(sourcePascal.Contains("TVarInfo = packed record", StringComparison.Ordinal) &&
      sourcePascal.Contains("VarType: TVarType;", StringComparison.Ordinal) &&
      sourcePascal.Contains("VarAttr: TVarAttr;", StringComparison.Ordinal), "TVarInfo source declaration");
Check(Enum.GetUnderlyingType(typeof(TVarType)) == typeof(byte) && Enum.GetUnderlyingType(typeof(TVarAttr)) == typeof(byte), "Delphi $Z1 enum backing");
Check(Marshal.SizeOf<TVarInfo>() == 2 &&
      Marshal.OffsetOf<TVarInfo>(nameof(TVarInfo.VarType)).ToInt32() == 0 &&
      Marshal.OffsetOf<TVarInfo>(nameof(TVarInfo.VarAttr)).ToInt32() == 1 &&
      Marshal.SizeOf<TQuestInfo>() == 8, "source-derived record layouts");
Check(Marshal.OffsetOf<TQuestInfo>(nameof(TQuestInfo.nRandRage)).ToInt32() == 4, "quest field offset");
Check(Marshal.SizeOf<TCustomMagicStatus>() == 12 &&
      Marshal.OffsetOf<TCustomMagicStatus>(nameof(TCustomMagicStatus.MagicID)).ToInt32() == 2 &&
      Marshal.OffsetOf<TCustomMagicStatus>(nameof(TCustomMagicStatus.EffectiveTime)).ToInt32() == 4 &&
      Marshal.OffsetOf<TCustomMagicStatus>(nameof(TCustomMagicStatus.StartTick)).ToInt32() == 8,
      "custom magic status layout");
Check(Marshal.SizeOf<TProtectHPInfo>() == 20 && Marshal.OffsetOf<TProtectHPInfo>(nameof(TProtectHPInfo.dwCheckValue)).ToInt32() == 4, "protect HP layout");
Check(Marshal.SizeOf<TKeyItem>() == IntPtr.Size * 2, "native key/item layout");

var list = new TKeyItemList(2);
list.Add(30, 300);
list.Add(10, 100);
list.Add(20, 200);
Check(list.Count == 3 && list[0]!.Value.Key == 10 && list[2]!.Value.Key == 30, "sorted insertion");
Check(list.GetItemByKey(20) == 200 && list.GetItemByKey(99) == 0, "lookup");
list[1]!.Value.Item = 201;
Check(list.GetItemByKey(20) == 201, "indexer exposes mutable stored key-item record");
list.Add(20, 999);
Check(list.Count == 3 && list.GetItemByKey(20) == 201, "duplicate ignored");
list.Duplicates = true;
list.Add(20, 999);
Check(list.Count == 4 && list.IndexOf(20) == 1 && list[1]!.Value.Item == 999, "duplicate accepted/lower bound");
list.Delete(1);
Check(list.GetItemByKey(20) == 201, "delete");
list.Clear();
Check(list.Count == 0, "clear");
list.Count = 2;
Check(list.Count == 2 && list[0] is null && list[1] is null,
    "TList Count growth creates nil PKeyItem slots");
list.Count = 1;
Check(list.Count == 1 && list[0] is null, "Count shrink preserves remaining nil slot");
list.Clear();
list.Add(42, 420);
Check(list.Count == 1 && list[0]!.Value.Key == 42 && list.GetItemByKey(42) == 420,
    "Add allocates writable record after clearing nil slots");

using var text = new MemoryStream(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("第一\r\n第二\n")).ToArray());
var strings = new TStringListEx();
strings.LoadFromStream(text);
Check(strings.Count == 2 && strings[0] == "第一" && strings[1] == "第二", "UTF-8 BOM list");

if (OperatingSystem.IsWindows())
{
    var ansiStrings = new TStringListEx();
    int systemAnsiCodePage = checked((int)Native.GetACP());
    Check(ansiStrings.LegacyEncoding.CodePage == systemAnsiCodePage, "default string-list encoding is Windows ACP");
    if (systemAnsiCodePage == 936)
    {
        using var gbkText = new MemoryStream([0xD6, 0xD0, 0xCE, 0xC4]); // 中文 in GBK, no BOM
        ansiStrings.LoadFromStream(gbkText);
        Check(ansiStrings.Count == 1 && ansiStrings[0] == "中文", "no-BOM Windows ACP text");
    }
    else if (systemAnsiCodePage == 1252)
    {
        using var ansiText = new MemoryStream([0x80]); // € in Windows-1252, not valid UTF-8
        ansiStrings.LoadFromStream(ansiText);
        Check(ansiStrings.Count == 1 && ansiStrings[0] == "€", "no-BOM Windows ACP text");
    }
}

Console.WriteLine("M2Definition checks passed.");

static class Native
{
    [DllImport("kernel32.dll", EntryPoint = "GetACP")]
    internal static extern uint GetACP();
}
