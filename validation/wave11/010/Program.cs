using System.Buffers.Binary;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.Magnetic;

var host = new EditorHost();
var records = new EmptyRecordCodec();
var codec = new GuiDocumentCodec(records, Encoding.Latin1);
var controller = new GuiEditorController(new ControlFactory(), host, codec);
var background = controller.AddBackground();
background.BackgroundId = 9;
var parent = new GuiEditorControl(GuiControlType.ImageForm, "Parent")
{
    Bounds = new GuiRect(100, 200, 300, 200),
    BackgroundId = 9
};
var selected = new GuiEditorControl(GuiControlType.ImageForm, "Selected")
{
    Bounds = new GuiRect(20, 30, 80, 60),
    BackgroundId = 9
};
background.Add(parent);
parent.Add(selected);
controller.Select(selected);

using (var existingDocument = new MemoryStream(Enumerable.Repeat((byte)0xCC, 256).ToArray(), writable: true))
{
    codec.WriteDocument(existingDocument, Array.Empty<GuiEditorControl>(), clientVersion: 6, guiVersion: 2022, delphiDate: 0);
    Check(existingDocument.Length == GuiDocumentCodec.FileHeaderSize && existingDocument.Position == existingDocument.Length,
        "saving an empty document over a longer stream truncates stale trailing records");
}

Check(selected.VirtualRect.Left == 120 && selected.VirtualRect.Top == 230,
    "virtual rectangle accumulates parent offsets");

var coordinateHost = new EditorHost();
var coordinateController = new GuiEditorController(new ControlFactory(), coordinateHost, codec);
var coordinateBackground = coordinateController.AddBackground();
var coordinateParent = new GuiEditorControl(GuiControlType.ImageForm)
{
    Bounds = new GuiRect(100, 200, 300, 200)
};
var coordinateOwner = new GuiEditorControl(GuiControlType.ImageForm)
{
    Bounds = new GuiRect(20, 30, 100, 80)
};
coordinateBackground.Add(coordinateParent);
coordinateParent.Add(coordinateOwner);
coordinateController.Select(coordinateOwner);
coordinateController.PointerMove(0, 170, 260);
var created = coordinateController.CreateControl(GuiControlType.Button);
Check(created is not null && created.Bounds.Left == 50 && created.Bounds.Top == 30,
    "nested control creation subtracts the owner's ancestor-adjusted virtual origin");

var copied = controller.CopySelected();
Check(BinaryPrimitives.ReadInt32LittleEndian(copied.AsSpan(32, 4)) == 0,
    "clipboard subtree writes zero background id");
Check(host.Clipboard.SequenceEqual(copied), "copy writes subtree to host clipboard");

controller.PointerMove(0, 140, 250);
var pasted = controller.PasteIntoSelectionOrBackground();
Check(pasted is not null && pasted.Bounds.Left == 40 && pasted.Bounds.Top == 50,
    "paste offset is relative to copied virtual position");

Check(controller.DeleteSelected(), "selected control can be deleted");
Check(host.InspectorClearCount == 1, "delete clears the object inspector");

var magneticHost = new MagneticHost();
var firstMagnetic = new TMagnetic(magneticHost);
var currentMagnetic = new TMagnetic(magneticHost);
firstMagnetic.Dispose();
Check(ReferenceEquals(TMagnetic.MagneticWnd, currentMagnetic),
    "disposing an older magnetic instance preserves the current global");
currentMagnetic.Dispose();
Check(TMagnetic.MagneticWnd is null, "disposing the current instance clears the global");

Console.WriteLine("Wave11/010 Main and Magnetic checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class EmptyRecordCodec : IGuiComponentRecordCodec
{
    public byte[] ReadPayload(Stream stream, GuiControlType type, Encoding legacyEncoding) => [];
    public void WritePayload(Stream stream, GuiControlType type, ReadOnlySpan<byte> payload, Encoding legacyEncoding) { }
}

sealed class ControlFactory : IGuiEditorControlFactory
{
    public GuiEditorControl Create(GuiControlType type, GuiEditorControl owner) => new(type);
}

sealed class EditorHost : IGuiEditorHost
{
    public byte[] Clipboard { get; private set; } = [];
    public int InspectorClearCount { get; private set; }

    public void ControlAdded(GuiEditorControl owner, GuiEditorControl control) { }
    public void ControlRemoved(GuiEditorControl control) { }
    public void SelectionChanged(GuiEditorControl? control) { }
    public void ClearInspector() => InspectorClearCount++;
    public void BackgroundChanged(GuiEditorControl? background) { }
    public byte[] ReadClipboard() => Clipboard;
    public void WriteClipboard(ReadOnlySpan<byte> data) => Clipboard = data.ToArray();
    public void Render(GuiEditorControl background, GuiEditorControl? selection) { }
    public void DispatchKeyDown(ushort key, uint shiftState) { }
    public void DispatchKeyPress(char key) { }
    public void DispatchKeyUp(ushort key, uint shiftState) { }
    public void DispatchMouseDown(int button, uint shiftState, int x, int y) { }
    public void DispatchMouseMove(uint shiftState, int x, int y) { }
    public void DispatchMouseUp(int button, uint shiftState, int x, int y) { }
}

sealed class MagneticHost : IMagneticWindowHost
{
    public bool IsWindow(nint handle) => true;
    public bool IsWindowVisible(nint handle) => true;
    public bool IsZoomed(nint handle) => false;
    public MagneticRect GetWindowRect(nint handle) => default;
    public MagneticRect GetWorkArea() => default;
    public MagneticPoint GetCursorPosition() => default;
    public void DeferWindowPositions(IReadOnlyList<MagneticWindowPosition> positions) { }
}
