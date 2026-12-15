using GameOfGeeM2.CSharp.ClientHge.DxComponent;

Assert(DxShare.PROVERSION == 20100101, "version constant");
Assert(DxShare.g_ClientVersion == GuiClientVersion.CvSerial, "default client version");
Assert(DxShare.g_sMirDataDirectory == @"D:\热血传奇\", "default Mir data path");
Assert(DxShare.g_WPrguseImages is null && DxShare.g_WUIImages is null, "image globals begin null");
Assert(DxShare.g_FileNameList.Count == 0, "initialized shared filename list");
Assert(DxShare.g_MirDataDirectoryList.Length == 6, "array bound follows serialized GUI client-version enum");

DxShare.g_FileNameList.Add("Gui\\Mir.ui");
Assert(DxShare.g_FileNameList[0] == "Gui\\Mir.ui", "shared filename list remains mutable");
DxShare.g_FileNameList.Add("I");
DxShare.g_FileNameList.Add("Gui\\MIR.UI");
System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("tr-TR");
Assert(DxShare.g_FileNameList.IndexOf("gui\\mir.ui") == 0, "filename lookup is case-insensitive and returns the first match");
Assert(DxShare.g_FileNameList.IndexOf("i") == 1, "filename lookup folds ASCII casing under Turkish culture");
Assert(DxShare.g_FileNameList.IndexOf("ı") == -1, "filename lookup does not apply Turkish dotless-i casing");
DxShare.g_FileNameList.Add("É");
Assert(DxShare.g_FileNameList.IndexOf("é") == -1, "filename lookup preserves non-ASCII case distinctions");
Assert(DxShare.g_FileNameList.IndexOf("missing.ui") == -1, "missing filename returns -1");
System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("en-US");
DxShare.SetMirDataDirectory(GuiClientVersion.CvSerial, @"D:\Client\");
Assert(DxShare.GetMirDataDirectory(GuiClientVersion.CvSerial) == @"D:\Client\", "indexed client data directory");
Assert(DxShare.GetMirDataDirectory(GuiClientVersion.Cv176) == string.Empty, "unassigned data paths default empty");

bool rejected = false;
try { DxShare.GetMirDataDirectory((GuiClientVersion)9); }
catch (ArgumentOutOfRangeException) { rejected = true; }
Assert(rejected, "out-of-range client version rejected");

Console.WriteLine("DxComponent Share state checks passed.");

static void Assert(bool condition, string name)
{
    if (!condition)
        throw new InvalidOperationException("Failed: " + name);
}
