using System.Reflection;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static string FindRoot()
{
    var current = new DirectoryInfo(AppContext.BaseDirectory);
    while (current is not null)
    {
        if (File.Exists(Path.Combine(current.FullName, "GameOfGeeM2", "Client-HGE", "DxComponent", "DxComponents.pas")))
            return current.FullName;
        current = current.Parent;
    }
    throw new DirectoryNotFoundException("GameOfGeeM2 root not found");
}

var root = FindRoot();
var pascal = File.ReadAllText(Path.Combine(root, "GameOfGeeM2", "Client-HGE", "DxComponent", "DxComponents.pas"));

// The serialized Delphi enums are ordinal contracts. Keep explicit checks here so a
// future rename/reordering cannot silently change GUI file interpretation.
Check(Enum.GetUnderlyingType(typeof(GuiClientVersion)) == typeof(byte), "GuiClientVersion must be byte-sized");
Check(Enum.GetUnderlyingType(typeof(GuiControlRecordType)) == typeof(byte), "GuiControlRecordType must be byte-sized");
Check(Enum.GetUnderlyingType(typeof(ImageType)) == typeof(int), "TImageType uses Delphi's default 4-byte enum");
Check(Enum.GetValues<GuiControlRecordType>().Length == 24 && (byte)GuiControlRecordType.SwitchButton == 23,
    "TGuiType ordinal table");
Check(Enum.GetValues<ImageType>().Length == 25 && (int)ImageType.MobilePak == 24,
    "TImageType ordinal table");
Check(Enum.GetValues<AlignEx>().Length == 10 && (int)AlignEx.BottomRight == 9,
    "TAlignEx ordinal table");
Check(Enum.GetValues<GuiMouseButton>().Length == 5 && (uint)GuiMouseButton.Extra2 == 4,
    "TMouseButton ordinal table");

Check(pascal.Contains("TImageType = (Prguse_wil, Prguse2_wil, Prguse3_wil, ChrSel_wil", StringComparison.Ordinal),
    "Pascal image enum anchor");
Check(pascal.Contains("TGuiType = (t_None, t_Form, t_Button, t_Edit, t_Label, t_Grid", StringComparison.Ordinal),
    "Pascal GUI enum anchor");
Check(pascal.Contains("TAlignEx = (alxNone, alxTop, alxBottom, alxLeft, alxRight, alxClient, alxTopLeft, alxTopRight, alxBottomLeft, alxBottomRight)", StringComparison.Ordinal),
    "Pascal alignment enum anchor");

var invoke = typeof(GetGuiImageEvent).GetMethod("Invoke")!;
var parameters = invoke.GetParameters();
Check(parameters.Length == 3 && parameters[2].ParameterType == typeof(object).MakeByRefType(),
    "TOnGetImage var TObject ABI");
Check(Marshal.SizeOf<GuiFileHeaderLayout>() == 56 && Marshal.SizeOf<GuiControlHeaderLayout>() == 40,
    "GUI file/control header sizes");
Check(Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.MouseEvents)).ToInt32() == 26,
    "TGuiHeader MouseEvents offset");

Console.WriteLine("Wave23 DxComponents ABI checks passed");
