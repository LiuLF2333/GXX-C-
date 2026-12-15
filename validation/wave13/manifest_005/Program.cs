using System.Drawing;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.ComboBox;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void CheckFont(DxComboBoxFont font, int color, string label)
{
    Check(font.Name == string.Empty && font.Size == 9 && font.Style == 0 && font.Bold && font.Color == color,
        $"Delphi TDxCaptionColor defaults for {label}: {font}");
}

// Delphi source: TDxFont.Create (DxControls.pas 772-781) and
// TDxCaptionColor.Create (DxControls.pas 855-884).
var fonts = new DxComboBoxFontSet();
CheckFont(fonts.Up, 0x00FFFFFF, "Up");
CheckFont(fonts.Hot, 0x00FFFFFF, "Hot");
CheckFont(fonts.Down, 0x00FFFFFF, "Down");
CheckFont(fonts.Checked, 0x00FFFFFF, "Checked");
CheckFont(fonts.Disabled, unchecked((int)0x8000000F), "Disabled/clBtnFace");

// Delphi TGuiHeader in DxComponents.pas uses default record alignment: its byte enum
// is followed by 3 bytes of padding, then the integer geometry and flags.
Check(Marshal.SizeOf<GuiControlHeaderLayout>() == 40, "TGuiHeader size is 40 bytes");
Check(Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.Left)).ToInt32() == 4 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.Top)).ToInt32() == 8 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.Width)).ToInt32() == 12 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.Height)).ToInt32() == 16 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.Enabled)).ToInt32() == 20 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.Visible)).ToInt32() == 21 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.Transparent)).ToInt32() == 22 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.EnableFocus)).ToInt32() == 23 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.Floating)).ToInt32() == 24 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.OwnerMove)).ToInt32() == 25 &&
      Marshal.OffsetOf<GuiControlHeaderLayout>(nameof(GuiControlHeaderLayout.MouseEvents)).ToInt32() == 26 &&
      Marshal.SizeOf<ushort>() == sizeof(ushort),
    "TGuiHeader field offsets follow Delphi default alignment");

// DXConsts.pas is the vendor resource-string unit. Every source identifier is retained
// as a C# constant so callers can use its values. This check avoids a handwritten
// omission list drifting as the original resource catalog changes.
string repoRoot = FindRepoRoot(AppContext.BaseDirectory);
string pascal = File.ReadAllText(Path.Combine(repoRoot, "GameOfGeeM2", "Client-HGE", "DxComponent", "DXConsts.pas"));
string csharp = File.ReadAllText(Path.Combine(repoRoot, "GameOfGeeM2", "CSharpPort", "staged", "Client-HGE", "DxComponent", "DXConsts.cs"));
var sourceEntries = System.Text.RegularExpressions.Regex.Matches(pascal,
        @"(?m)^\s*(?<id>S\w+|DX\w+)\s*=\s*'(?<value>(?:''|[^'])*)';")
    .ToDictionary(match => match.Groups["id"].Value,
        match => match.Groups["value"].Value.Replace("''", "'", StringComparison.Ordinal), StringComparer.Ordinal);
var targetEntries = System.Text.RegularExpressions.Regex.Matches(csharp,
        @"public const string (?<id>\w+) = ""(?<value>(?:\\.|[^""\\])*)"";")
    .ToDictionary(match => match.Groups["id"].Value,
        match => System.Text.Json.JsonSerializer.Deserialize<string>("\"" + match.Groups["value"].Value + "\"")!,
        StringComparer.Ordinal);
Check(sourceEntries.Count == targetEntries.Count && sourceEntries.All(entry =>
        targetEntries.TryGetValue(entry.Key, out string? value) && value == entry.Value),
    "DXConsts source identifiers and resource text match exactly");

// DxComponents.pas declares TMouseButton as a single button value in mouse callbacks,
// distinct from TMouseEvents (the set serialized in TGuiHeader). The list-view mouse
// down callback also carries Button; mouse move does not. Keep the C# public delegates
// source-shaped so event adapters do not accidentally pass a flags set or omit Button.
static Type[] Parameters(Type delegateType) => delegateType.GetMethod("Invoke")!.GetParameters()
    .Select(parameter => parameter.ParameterType).ToArray();
Type[] guiMouseParameters = Parameters(typeof(GuiMouseEvent));
Type[] gridSelectParameters = Parameters(typeof(GridSelectEvent));
Type[] listDownParameters = Parameters(typeof(ListItemMouseDownEvent));
Type[] listMoveParameters = Parameters(typeof(ListItemMouseMoveEvent));
Type[] getImageParameters = Parameters(typeof(GetGuiImageEvent));
Check(guiMouseParameters[1] == typeof(GuiMouseButton) &&
      gridSelectParameters[3] == typeof(GuiMouseButton) &&
      listDownParameters[1] == typeof(GuiMouseButton) &&
      listMoveParameters[1] == typeof(GuiShiftState) &&
      listDownParameters.Length == listMoveParameters.Length + 1,
    "mouse event delegates distinguish a TMouseButton value from the set-valued TMouseEvents");
Check(getImageParameters[2] == typeof(object).MakeByRefType(),
    "TOnGetImage passes its TObject image var parameter by reference");
string dxComponentsSource = File.ReadAllText(Path.Combine(repoRoot, "GameOfGeeM2", "Client-HGE", "DxComponent", "DxComponents.pas"));
Check(dxComponentsSource.Contains("TMouseEvent = procedure(Sender:TObject; Button:TMouseButton; Shift:TShiftState; X, Y:Integer)", StringComparison.Ordinal) &&
      dxComponentsSource.Contains("TOnListItemMouseDown = procedure(Sender:TObject; Button:TMouseButton; Shift:TShiftState; X, Y:Integer; ARow, ACol:Integer; ListItem:TObject; ViewItem:Pointer; Select:Boolean)", StringComparison.Ordinal) &&
      dxComponentsSource.Contains("TOnListItemMouseMove = procedure(Sender:TObject; Shift:TShiftState; X, Y:Integer; ARow, ACol:Integer; ListItem:TObject; ViewItem:Pointer; Select:Boolean)", StringComparison.Ordinal) &&
      dxComponentsSource.Contains("TOnGetImage = procedure(Sender:TObject; ImageType:TImageType; var AImage:TObject)", StringComparison.Ordinal),
    "mouse and image delegate signatures remain anchored to DxComponents.pas");

// Direct binary evidence from GUI_Backup/Mir.GUI: the 40-byte header immediately
// before DLoginDlg has width=800 at offset 12, height=600 at offset 16, mouse mask
// 7 at bytes 26..27, NameLen=9 at 28, background at 32, and child count at 36.
byte[] mirFile = File.ReadAllBytes(Path.Combine(repoRoot, "GameOfGeeM2", "Client-HGE", "DxComponent", "GUI_Backup", "Mir.GUI"));
byte[] loginName = System.Text.Encoding.ASCII.GetBytes("DLoginDlg");
int loginNameOffset = FindBytes(mirFile, loginName);
Check(loginNameOffset >= 40, "Mir.GUI contains the real DLoginDlg record name");
byte[] mirHeader = mirFile.AsSpan(loginNameOffset - 40, 40).ToArray();
Check(BitConverter.ToInt32(mirHeader, 12) == 800 && BitConverter.ToInt32(mirHeader, 16) == 600 &&
      BitConverter.ToUInt16(mirHeader, 26) == 7 && BitConverter.ToInt32(mirHeader, 28) == 9 &&
      BitConverter.ToInt32(mirHeader, 32) == 0x0166589C && BitConverter.ToInt32(mirHeader, 36) == 2,
    "known Delphi Mir.GUI DLoginDlg header vector");

var codec = new GuiDocumentCodec(new EmptyPayloadCodec(), System.Text.Encoding.ASCII);
var sourceRoot = new GuiEditorControl(GuiControlType.ImageForm, "DLoginDlg")
{
    Bounds = new GuiRect(0, 0, 800, 600),
    Enabled = true,
    Visible = true,
    MouseEvents = 7,
    BackgroundId = 0x0166589C
};
sourceRoot.Add(new GuiEditorControl(GuiControlType.Button));
sourceRoot.Add(new GuiEditorControl(GuiControlType.Edit));
byte[] serialized = codec.WriteSubtree(sourceRoot);
Check(serialized.AsSpan(0, 40).SequenceEqual(mirHeader),
    "Main writer reproduces real Delphi Mir.GUI DLoginDlg header bytes");
using var sourceRecord = new MemoryStream(mirHeader.Concat(System.Text.Encoding.ASCII.GetBytes("DLoginDlg"))
    .Concat(serialized.AsSpan(49).ToArray()).ToArray());
var decodedOwner = new GuiEditorControl(GuiControlType.None);
GuiEditorControl decoded = codec.ReadSubtree(sourceRecord, decodedOwner);
Check(decoded.Bounds == new GuiRect(0, 0, 800, 600) && decoded.Enabled && decoded.Visible &&
      decoded.MouseEvents == 7 && decoded.BackgroundId == 0x0166589C && decoded.Children.Count == 2,
    "Main reader preserves real Delphi TGuiHeader fields and child tree");

var viewport = Wave9_044_DxComboBoxTextViewportPolicy.Get(new Rectangle(10, 20, 100, 30), true);
Check(viewport == new Rectangle(14, 20, 82, 30), "combo text viewport with button matches Delphi insets");
viewport = Wave9_044_DxComboBoxTextViewportPolicy.Get(new Rectangle(10, 20, 100, 30), false);
Check(viewport == new Rectangle(14, 20, 92, 30), "combo text viewport without button matches Delphi insets");

Check(GuiRectangleOperations.PointInRect(new Point(10, 20), new Rectangle(10, 20, 5, 5)) &&
      GuiRectangleOperations.PointInRect(new Point(15, 25), new Rectangle(10, 20, 5, 5)) &&
      !GuiRectangleOperations.PointInRect(new Point(16, 25), new Rectangle(10, 20, 5, 5)),
    "DxComponents PointInRect keeps Delphi inclusive right/bottom boundaries");
Check(GuiRectangleOperations.RectInRect(new Rectangle(11, 21, 2, 2), new Rectangle(10, 20, 5, 5)) &&
      !GuiRectangleOperations.OverlapRect(new Rectangle(10, 20, 5, 5), new Rectangle(15, 20, 3, 3)),
    "DxComponents rectangle containment and touching-edge overlap match Delphi");

Console.WriteLine("manifest_005 Release checks passed");

static string FindRepoRoot(string start)
{
    var current = new DirectoryInfo(start);
    while (current is not null)
    {
        if (File.Exists(Path.Combine(current.FullName, "GameOfGeeM2", "Client-HGE", "DxComponent", "DXConsts.pas")))
            return current.FullName;
        current = current.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 Pascal source from the validator output directory.");
}

static int FindBytes(byte[] source, byte[] sought)
{
    for (int offset = 0; offset <= source.Length - sought.Length; offset++)
        if (source.AsSpan(offset, sought.Length).SequenceEqual(sought)) return offset;
    return -1;
}

sealed class EmptyPayloadCodec : IGuiComponentRecordCodec
{
    public byte[] ReadPayload(Stream stream, GuiControlType type, System.Text.Encoding legacyEncoding) => [];
    public void WritePayload(Stream stream, GuiControlType type, ReadOnlySpan<byte> payload,
        System.Text.Encoding legacyEncoding) { }
}
