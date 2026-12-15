using System.Drawing;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.Magnetic;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// Main.pas SaveControl/LoadControl record vector from the actual Mir.GUI DLoginDlg.
string repoRoot = FindRepoRoot(AppContext.BaseDirectory);
byte[] guiFile = File.ReadAllBytes(Path.Combine(repoRoot, "GameOfGeeM2", "Client-HGE", "DxComponent", "GUI_Backup", "Mir.GUI"));
byte[] loginName = Encoding.ASCII.GetBytes("DLoginDlg");
int nameOffset = FindBytes(guiFile, loginName);
Check(nameOffset >= GuiDocumentCodec.ControlHeaderSize, "Mir.GUI contains DLoginDlg after a control header");
byte[] expectedHeader = guiFile.AsSpan(nameOffset - GuiDocumentCodec.ControlHeaderSize, GuiDocumentCodec.ControlHeaderSize).ToArray();
Check(BitConverter.ToInt32(expectedHeader, 12) == 800 && BitConverter.ToInt32(expectedHeader, 16) == 600 &&
      BitConverter.ToUInt16(expectedHeader, 26) == 7 && BitConverter.ToInt32(expectedHeader, 28) == 9 &&
      BitConverter.ToInt32(expectedHeader, 32) == 0x0166589C && BitConverter.ToInt32(expectedHeader, 36) == 2,
    "Delphi GUI header vector is stable");
var codec = new GuiDocumentCodec(new EmptyPayloadCodec(), Encoding.ASCII);
var root = new GuiEditorControl(GuiControlType.ImageForm, "DLoginDlg")
{
    Bounds = new GuiRect(0, 0, 800, 600),
    Enabled = true,
    Visible = true,
    MouseEvents = 7,
    BackgroundId = 0x0166589C
};
root.Add(new GuiEditorControl(GuiControlType.Button));
root.Add(new GuiEditorControl(GuiControlType.Edit));
byte[] encoded = codec.WriteSubtree(root);
Check(encoded.AsSpan(0, GuiDocumentCodec.ControlHeaderSize).SequenceEqual(expectedHeader),
    "Main candidate writes the Delphi header bytes");
using (var input = new MemoryStream(expectedHeader.Concat(loginName).Concat(encoded.AsSpan(49).ToArray()).ToArray()))
{
    var owner = new GuiEditorControl(GuiControlType.None);
    GuiEditorControl decoded = codec.ReadSubtree(input, owner);
    Check(decoded.Bounds == new GuiRect(0, 0, 800, 600) && decoded.MouseEvents == 7 &&
          decoded.BackgroundId == 0x0166589C && decoded.Children.Count == 2,
        "Main candidate reads the Delphi header and child count");
}

// Magnetic.pas: strict snap-width comparison and before/after callback behavior.
var magneticHost = new FakeMagneticHost
{
    WorkArea = new MagneticRect(0, 0, 1000, 800),
    Cursor = new MagneticPoint(150, 150)
};
magneticHost.Windows[1] = new MagneticRect(100, 100, 200, 200);
magneticHost.Windows[2] = new MagneticRect(305, 100, 405, 200);
using (var magnetic = new TMagnetic(magneticHost))
{
    Check(magnetic.SnapWidth == 10, "Magnetic default snap width");
    Check(magnetic.AddWindow(1, 0) && magnetic.AddWindow(2, 0), "Magnetic registers valid windows");
    Check(!magnetic.AddWindow(1, 0), "Magnetic rejects duplicate registration");
    var message = new MagneticMessage { Rectangle = magneticHost.Windows[1] };
    Check(magnetic.WindowProc(1, MagneticMessages.WmEnterSizeMove, ref message, out bool handled) && !handled,
        "Magnetic enter-size-move callback stays unhandled");
    magneticHost.Cursor = new MagneticPoint(260, 150);
    message.Rectangle = magneticHost.Windows[1];
    Check(magnetic.WindowProc(1, MagneticMessages.WmMoving, ref message, out handled) && handled &&
          message.Rectangle == new MagneticRect(205, 100, 305, 200),
        "Magnetic moving snaps the nearest edge and marks the message handled");
}

var childMagneticHost = new FakeMagneticHost
{
    WorkArea = new MagneticRect(50, 0, 1000, 800),
    Cursor = new MagneticPoint(85, 150)
};
childMagneticHost.Windows[1] = new MagneticRect(65, 100, 165, 200);
childMagneticHost.Windows[2] = new MagneticRect(15, 110, 65, 160);
using (var childMagnetic = new TMagnetic(childMagneticHost))
{
    Check(childMagnetic.AddWindow(1, 0) && childMagnetic.AddWindow(2, 1) &&
          childMagnetic.Windows.Single(window => window.Handle == 2).Glue,
        "Magnetic recognizes the connected child window");
    var message = new MagneticMessage { Rectangle = childMagneticHost.Windows[1] };
    childMagnetic.WindowProc(1, MagneticMessages.WmEnterSizeMove, ref message, out _);
    childMagneticHost.Cursor = new MagneticPoint(115, 150);
    message.Rectangle = childMagneticHost.Windows[1];
    childMagnetic.WindowProc(1, MagneticMessages.WmMoving, ref message, out _);
    Check(message.Rectangle.Left == 95,
        "Magnetic does not snap a dragged child against the Delphi desktop index-zero HWND");
}

// Objects.pas: inspector updates and magnetic hook ordering.
var objectsHost = new FakeObjectsHost();
var objects = new TObjectsDlg(objectsHost, 10, 20);
objects.FormCreate();
var inspectable = new FakeInspectable("TDxButton", "Button1");
objects.AddComponent(inspectable);
objects.AddComponent(inspectable);
Check(objectsHost.ClearCount == 1 && objectsHost.AddedDisplayNames.SequenceEqual(new[] { "TDxButton::Button1" }),
    "Objects adds each changed selection to the inspector once");
var tree = new FakeTreeNode("Button1");
objects.InspectorDataValueChanged(new FakePropertyData("Name", new FakeDxInspectable("Button2", tree)));
Check(tree.Text == "Button2", "Objects mirrors an edited Name into its designer tree node");
var movingMessage = new ObjectWindowMessage(ObjectWindowMessages.WmMoving);
objects.WndProc(ref movingMessage);
Check(objectsHost.Events.SequenceEqual(new[] { "magnetic" }),
    "Objects lets the magnetic hook handle moving before inherited dispatch");
objectsHost.Events.Clear();
var commandMessage = new ObjectWindowMessage(ObjectWindowMessages.WmCommand);
objects.WndProc(ref commandMessage);
Check(objectsHost.Events.SequenceEqual(new[] { "inherited", "magnetic" }),
    "Objects runs inherited command dispatch before the magnetic hook");
objectsHost.Events.Clear();
var positionChangedMessage = new ObjectWindowMessage(ObjectWindowMessages.WmWindowPosChanged);
objects.WndProc(ref positionChangedMessage);
Check(objectsHost.Events.SequenceEqual(new[] { "inherited", "magnetic" }),
    "Objects runs inherited window-position dispatch before the magnetic hook");

// DxComponent/Share.pas static defaults and TStringList-style IndexOf semantics.
Check(DxShare.PROVERSION == 20100101 && DxShare.g_ClientVersion == GuiClientVersion.CvSerial &&
      DxShare.g_sMirDataDirectory == "D:\\热血传奇\\" && DxShare.g_FileNameList.Count == 0,
    "DxShare source defaults and initialized filename list");
DxShare.g_FileNameList.Add("Login.GUI");
Check(DxShare.g_FileNameList.IndexOf("login.gui") == 0, "DxShare filename lookup is case-insensitive");
Check(Enumerable.Range(0, Enum.GetValues<GuiClientVersion>().Length)
        .All(index => DxShare.g_MirDataDirectoryList[index] == string.Empty),
    "DxShare per-version data directories start empty");

// StreamClipbrd.pas byte stream and Common/Share.pas candidate mapping.
var clipboard = new FakeClipboard();
using (var source = new MemoryStream(new byte[] { 1, 2, 3 }))
{
    source.Position = 2;
    StreamClipbrd.CopyStreamToClipboard(7, source, clipboard);
    Check(clipboard.Formats[7].SequenceEqual(new byte[] { 1, 2, 3 }) && source.Position == 0,
        "StreamClipbrd copies from the beginning and resets the source position");
}
Check(GameOfGeeM2.CSharp.Common.Share.MakeIPToInt("1.2.3.4") == 0x04030201 &&
      GameOfGeeM2.CSharp.Common.Share.MakeIntToIP(0x04030201) == "1.2.3.4" &&
      GameOfGeeM2.CSharp.Common.Share.MakeIPToInt("1.nope.3.4") == 0x04030001,
    "Common Share candidate retains its separate Common/Share.pas IP helpers");

Console.WriteLine("manifest_010 Release checks passed");

static string FindRepoRoot(string start)
{
    var current = new DirectoryInfo(start);
    while (current is not null)
    {
        if (File.Exists(Path.Combine(current.FullName, "GameOfGeeM2", "Client-HGE", "DxComponent", "GUI_Backup", "Mir.GUI")))
            return current.FullName;
        current = current.Parent;
    }
    throw new DirectoryNotFoundException("Could not locate the Delphi GUI fixture from the validator output directory.");
}

static int FindBytes(byte[] source, byte[] sought)
{
    for (int offset = 0; offset <= source.Length - sought.Length; offset++)
        if (source.AsSpan(offset, sought.Length).SequenceEqual(sought)) return offset;
    return -1;
}

sealed class EmptyPayloadCodec : IGuiComponentRecordCodec
{
    public byte[] ReadPayload(Stream stream, GuiControlType type, Encoding legacyEncoding) => [];
    public void WritePayload(Stream stream, GuiControlType type, ReadOnlySpan<byte> payload, Encoding legacyEncoding) { }
}

sealed class FakeMagneticHost : IMagneticWindowHost
{
    public MagneticRect WorkArea { get; set; }
    public MagneticPoint Cursor { get; set; }
    public Dictionary<nint, MagneticRect> Windows { get; } = new();
    public bool IsWindow(nint handle) => Windows.ContainsKey(handle);
    public bool IsWindowVisible(nint handle) => Windows.ContainsKey(handle);
    public bool IsZoomed(nint handle) => false;
    public MagneticRect GetWindowRect(nint handle) => Windows[handle];
    public MagneticRect GetWorkArea() => WorkArea;
    public MagneticPoint GetCursorPosition() => Cursor;
    public void DeferWindowPositions(IReadOnlyList<MagneticWindowPosition> positions) { }
}

sealed class FakeObjectsHost : IObjectsDialogHost
{
    public ObjectMagneticProcedure? CurrentMagneticProcedure => null;
    public bool HasMagneticWindow => true;
    public List<string> Events { get; } = new();
    public List<string> AddedDisplayNames { get; } = new();
    public int ClearCount { get; private set; }
    public bool TryAddMagneticWindow(nint dialogHandle, nint parentHandle, out ObjectMagneticProcedure? procedure)
    {
        procedure = Magnetic;
        return true;
    }
    public void InspectorClear() => ClearCount++;
    public void InspectorAdd(IInspectableComponent component, string displayName) => AddedDisplayNames.Add(displayName);
    public void CallInheritedWindowProc(ref ObjectWindowMessage message) => Events.Add("inherited");
    public bool InvokeMagneticProcedure(nint handle, ref ObjectWindowMessage message, out bool handled)
    {
        Events.Add("magnetic");
        handled = message.Message == ObjectWindowMessages.WmMoving;
        return true;
    }
    private bool Magnetic(nint handle, ref ObjectWindowMessage message, out bool handled)
    {
        Events.Add("magnetic");
        handled = message.Message == ObjectWindowMessages.WmMoving;
        return true;
    }
}

sealed record FakeInspectable(string ClassName, string Name) : IInspectableComponent;
sealed record FakePropertyData(string Name, object? Instance) : IInspectorPropertyData;
sealed record FakeDxInspectable(string Name, IObjectTreeNode? DataNode) : IDxControlInspectable
{
    public string ClassName => "TDxButton";
}
sealed class FakeTreeNode(string text) : IObjectTreeNode { public string Text { get; set; } = text; }

sealed class FakeClipboard : IClipboardFormatStore
{
    public Dictionary<uint, byte[]> Formats { get; } = new();
    public void Open() { }
    public void Close() { }
    public void Clear() => Formats.Clear();
    public IReadOnlyList<uint> GetFormats() => Formats.Keys.ToArray();
    public string? GetFormatName(uint format) => null;
    public uint RegisterFormat(string formatName) => 0;
    public bool TryGetFormat(uint format, out ReadOnlyMemory<byte> data)
    {
        if (Formats.TryGetValue(format, out byte[]? bytes)) { data = bytes; return true; }
        data = default;
        return false;
    }
    public void SetFormat(uint format, ReadOnlyMemory<byte> data) => Formats[format] = data.ToArray();
}
