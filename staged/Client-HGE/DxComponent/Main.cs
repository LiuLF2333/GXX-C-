using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>
/// Port of the GUI editor host in DxComponent/Main.pas. This unit owns selection,
/// background grouping, editor commands and GUI-file framing. HGE/VCL widgets and
/// type-specific packed payloads are supplied through narrow host interfaces because
/// their Delphi runtime types are not present in the managed workspace yet.
/// </summary>
public enum GuiControlType : byte
{
    None = 0, ImageForm = 1, Button = 2, Edit = 3, Label = 4, ImageGrid = 5,
    ScrollBox = 6, ChatMemo = 7, PopupMenu = 8, ComboBox = 9, PageControl = 10,
    TabSheet = 11, TreeView = 12, ListView = 13, Line = 14, ImageFormShape = 15,
    ImageEdit = 16, TrackBar = 17, MainBottomForm = 18, MagicBall = 19,
    SexPanel = 20, GroupAttackProgress = 21, ImageProgress = 22, SwitchButton = 23
}

/// <summary>Integer rectangle matching the custom DirectX control coordinate model.</summary>
public readonly record struct GuiRect(int Left, int Top, int Width, int Height)
{
    public int Right => checked(Left + Width);
    public int Bottom => checked(Top + Height);
    public GuiRect Offset(int x, int y) => this with { Left = checked(Left + x), Top = checked(Top + y) };
}

/// <summary>Managed tree model for one TDxControl and its owned controls.</summary>
public sealed class GuiEditorControl
{
    private readonly List<GuiEditorControl> _children = new();
    public GuiEditorControl(GuiControlType type, string name = "") { Type = type; Name = name; }
    public GuiControlType Type { get; set; }
    public string Name { get; set; }
    public GuiRect Bounds { get; set; }
    /// <summary>Control bounds translated into the root coordinate space.</summary>
    public GuiRect VirtualRect => Parent is null
        ? Bounds
        : Bounds.Offset(Parent.VirtualRect.Left, Parent.VirtualRect.Top);
    public bool Enabled { get; set; } = true;
    public bool Visible { get; set; } = true;
    public bool Transparent { get; set; }
    public bool EnableFocus { get; set; }
    public bool Floating { get; set; }
    public bool OwnerMove { get; set; }
    /// <summary>Win32 TMouseButton set bits (kept as the source's 32-bit set field).</summary>
    public uint MouseEvents { get; set; }
    public int BackgroundId { get; set; }
    public int ReserveIndex { get; set; }
    public byte[] Payload { get; set; } = Array.Empty<byte>();
    public IReadOnlyList<GuiEditorControl> Children => _children;
    public GuiEditorControl? Parent { get; private set; }
    public void Add(GuiEditorControl child)
    {
        ArgumentNullException.ThrowIfNull(child);
        if (ReferenceEquals(child, this) || child.IsAncestorOf(this)) throw new InvalidOperationException("A GUI control cannot own itself or an ancestor.");
        child.Parent?._children.Remove(child);
        child.Parent = this;
        _children.Add(child);
    }
    public bool Remove(GuiEditorControl child)
    {
        if (!_children.Remove(child)) return false;
        child.Parent = null;
        return true;
    }
    private bool IsAncestorOf(GuiEditorControl other)
    {
        for (var current = other.Parent; current is not null; current = current.Parent)
            if (ReferenceEquals(current, this)) return true;
        return false;
    }
    public IEnumerable<GuiEditorControl> DescendantsAndSelf()
    {
        yield return this;
        foreach (var child in _children)
            foreach (var descendant in child.DescendantsAndSelf()) yield return descendant;
    }
}

/// <summary>The exact 56-byte file prefix used by the Delphi GUI editor.</summary>
public sealed record GuiDocumentHeader
{
    public byte ClientVersion { get; set; }
    public ushort GroupCount { get; set; }
    public int GuiVersion { get; set; }
    public int ControlCount { get; set; }
    public double DelphiDate { get; set; }
}

/// <summary>
/// Reads/writes type-specific TGuiImageForm/TGuiEdit/etc. records and trailing font/name
/// strings. The editor's old file format is a sequence of Delphi records whose alignment,
/// enum widths and ANSI encoding depend on the source compiler settings. Keep that byte
/// contract in one adapter and test it against real .GUI samples before binding an app.
/// Implementations must consume/emit exactly one control's type payload.
/// </summary>
public interface IGuiComponentRecordCodec
{
    byte[] ReadPayload(Stream stream, GuiControlType type, Encoding legacyEncoding);
    void WritePayload(Stream stream, GuiControlType type, ReadOnlySpan<byte> payload, Encoding legacyEncoding);
}

/// <summary>Factory for newly-created DirectX controls and their correct defaults.</summary>
public interface IGuiEditorControlFactory
{
    GuiEditorControl Create(GuiControlType type, GuiEditorControl owner);
}

/// <summary>VCL structure/object inspector, renderer, clipboard, forms, and event bridge.</summary>
public interface IGuiEditorHost
{
    void ControlAdded(GuiEditorControl owner, GuiEditorControl control);
    void ControlRemoved(GuiEditorControl control);
    void SelectionChanged(GuiEditorControl? control);
    void ClearInspector();
    void BackgroundChanged(GuiEditorControl? background);
    byte[] ReadClipboard();
    void WriteClipboard(ReadOnlySpan<byte> data);
    void Render(GuiEditorControl background, GuiEditorControl? selection);
    void DispatchKeyDown(ushort key, uint shiftState);
    void DispatchKeyPress(char key);
    void DispatchKeyUp(ushort key, uint shiftState);
    void DispatchMouseDown(int button, uint shiftState, int x, int y);
    void DispatchMouseMove(uint shiftState, int x, int y);
    void DispatchMouseUp(int button, uint shiftState, int x, int y);
}

/// <summary>
/// Byte-compatible GUI record framing used by Main.pas. TGuiHeader is 40 bytes with
/// NameLen at 28 and Background/Count at 32/36; the file prefix is 56 bytes. Delphi
/// strings after these records use the explicitly supplied legacy encoding.
/// </summary>
public sealed class GuiDocumentCodec
{
    public const int FileHeaderSize = 56;
    public const int ControlHeaderSize = 40;
    private readonly IGuiComponentRecordCodec _records;
    private readonly Encoding _encoding;
    private const int MaxNameBytes = 1 << 16;
    private const int MaxControls = 1_000_000;

    public GuiDocumentCodec(IGuiComponentRecordCodec records, Encoding legacyEncoding)
    {
        _records = records ?? throw new ArgumentNullException(nameof(records));
        _encoding = legacyEncoding ?? throw new ArgumentNullException(nameof(legacyEncoding));
    }

    public static GuiDocumentHeader ReadFileHeader(Stream stream)
    {
        var bytes = ReadExactly(stream, FileHeaderSize);
        return new GuiDocumentHeader
        {
            ClientVersion = bytes[36],
            GroupCount = ReadUInt16(bytes, 38),
            GuiVersion = ReadInt32(bytes, 40),
            ControlCount = ReadInt32(bytes, 44),
            DelphiDate = BitConverter.Int64BitsToDouble(ReadInt64(bytes, 48))
        };
    }

    public static void WriteFileHeader(Stream stream, GuiDocumentHeader header)
    {
        var bytes = new byte[FileHeaderSize];
        bytes[36] = header.ClientVersion;
        WriteUInt16(bytes, 38, header.GroupCount);
        WriteInt32(bytes, 40, header.GuiVersion);
        WriteInt32(bytes, 44, header.ControlCount);
        WriteInt64(bytes, 48, BitConverter.DoubleToInt64Bits(header.DelphiDate));
        stream.Write(bytes);
    }

    public IReadOnlyList<GuiEditorControl> ReadDocument(Stream stream, out GuiDocumentHeader header)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanRead || !stream.CanSeek) throw new ArgumentException("GUI documents require a readable, seekable stream.", nameof(stream));
        stream.Position = 0;
        header = ReadFileHeader(stream);
        var groups = new Dictionary<int, GuiEditorControl>();
        var roots = new List<GuiEditorControl>();

        for (var group = 0; group < header.GroupCount; group++)
        {
            var nameLength = ReadInt32(stream);
            if (nameLength < 0 || nameLength > MaxNameBytes) throw new InvalidDataException($"Invalid GUI group name length: {nameLength}.");
            SkipExactly(stream, nameLength);
        }

        var total = 0;
        while (stream.Position < stream.Length)
        {
            var controlHeader = TryReadControlHeader(stream);
            if (controlHeader is null) break;
            if (++total > MaxControls) throw new InvalidDataException("GUI control count exceeds the safety limit.");
            if (!groups.TryGetValue(controlHeader.Value.BackgroundId, out var background))
            {
                background = new GuiEditorControl(GuiControlType.None, $"Background{groups.Count + 1}")
                {
                    ReserveIndex = controlHeader.Value.BackgroundId,
                    BackgroundId = controlHeader.Value.BackgroundId
                };
                groups.Add(controlHeader.Value.BackgroundId, background);
                roots.Add(background);
            }
            ReadControlBody(stream, controlHeader.Value, background, 0, 0, ref total);
        }
        return roots;
    }

    public void WriteDocument(Stream stream, IReadOnlyList<GuiEditorControl> backgrounds,
        byte clientVersion, int guiVersion, double delphiDate)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(backgrounds);
        if (!stream.CanWrite || !stream.CanSeek) throw new ArgumentException("GUI documents require a writable, seekable stream.", nameof(stream));
        if (backgrounds.Count > ushort.MaxValue) throw new InvalidDataException("GUI group count exceeds UInt16.");
        stream.Position = 0;
        // The Main.pas writer leaves GroupCount at zero: group identity is carried in
        // each TGuiHeader.Background field. The reader accepts the optional group-name
        // table for newer external files, but must not advertise names we do not emit.
        var header = new GuiDocumentHeader { ClientVersion = clientVersion, GroupCount = 0, GuiVersion = guiVersion, DelphiDate = delphiDate };
        WriteFileHeader(stream, header);
        var written = new HashSet<GuiEditorControl>(ReferenceEqualityComparer.Instance);
        var count = 0;
        for (var group = 0; group < backgrounds.Count; group++)
        {
            var root = backgrounds[group] ?? throw new InvalidDataException("Null background group.");
            if (!written.Add(root)) throw new InvalidDataException("Background groups must be unique.");
            root.ReserveIndex = group;
            foreach (var child in root.Children)
            {
                WriteControlTree(stream, child, group, written);
                count += CountSerializedControls(child);
            }
        }
        header.ControlCount = count;
        long documentEnd = stream.Position;
        stream.Position = 0;
        WriteFileHeader(stream, header);
        // Main.pas truncates the destination after serialization. Without this,
        // saving a shorter document over an existing stream leaves stale records
        // after the new end of file.
        stream.SetLength(documentEnd);
        stream.Position = documentEnd;
    }

    public byte[] WriteSubtree(GuiEditorControl control, int? backgroundId = null)
    {
        using var stream = new MemoryStream();
        WriteControlTree(stream, control, backgroundId ?? control.BackgroundId,
            new HashSet<GuiEditorControl>(ReferenceEqualityComparer.Instance));
        return stream.ToArray();
    }

    public GuiEditorControl ReadSubtree(Stream stream, GuiEditorControl owner, int offsetX = 0, int offsetY = 0)
    {
        ArgumentNullException.ThrowIfNull(owner);
        var count = 0;
        var head = TryReadControlHeader(stream) ?? throw new InvalidDataException("Clipboard has no GUI control header.");
        return ReadControlBody(stream, head, owner, offsetX, offsetY, ref count);
    }

    private GuiEditorControl ReadControlBody(Stream stream, ControlRecordHeader head, GuiEditorControl owner,
        int offsetX, int offsetY, ref int total)
    {
        var type = (GuiControlType)head.Type;
        if (!Enum.IsDefined(type)) throw new InvalidDataException($"Unsupported GUI control type {head.Type}.");
        var nameBytes = ReadExactly(stream, head.NameLength);
        var name = _encoding.GetString(nameBytes);
        var control = new GuiEditorControl(type, name)
        {
            Bounds = new GuiRect(checked(head.Left + offsetX), checked(head.Top + offsetY), head.Width, head.Height),
            Enabled = head.Enabled,
            Visible = head.Visible,
            Transparent = head.Transparent,
            EnableFocus = head.EnableFocus,
            Floating = head.Floating,
            OwnerMove = head.OwnerMove,
            MouseEvents = head.MouseEvents,
            BackgroundId = head.BackgroundId,
            Payload = _records.ReadPayload(stream, type, _encoding)
        };
        owner.Add(control);
        for (var i = 0; i < head.ChildCount; i++)
        {
            if (++total > MaxControls) throw new InvalidDataException("GUI subtree exceeds the safety limit.");
            var childHeader = TryReadControlHeader(stream) ?? throw new EndOfStreamException("Truncated GUI child control header.");
            ReadControlBody(stream, childHeader, control, 0, 0, ref total);
        }
        return control;
    }

    private void WriteControlTree(Stream stream, GuiEditorControl control, int backgroundId, HashSet<GuiEditorControl> seen)
    {
        if (!seen.Add(control)) throw new InvalidDataException("GUI tree contains a duplicate node or cycle.");
        var name = _encoding.GetBytes(control.Name ?? string.Empty);
        if (name.Length > MaxNameBytes) throw new InvalidDataException("GUI control name is too long.");
        var header = new byte[ControlHeaderSize];
        header[0] = (byte)control.Type;
        WriteInt32(header, 4, control.Bounds.Left);
        WriteInt32(header, 8, control.Bounds.Top);
        WriteInt32(header, 12, control.Bounds.Width);
        WriteInt32(header, 16, control.Bounds.Height);
        header[20] = control.Enabled ? (byte)1 : (byte)0;
        header[21] = control.Visible ? (byte)1 : (byte)0;
        header[22] = control.Transparent ? (byte)1 : (byte)0;
        header[23] = control.EnableFocus ? (byte)1 : (byte)0;
        header[24] = control.Floating ? (byte)1 : (byte)0;
        header[25] = control.OwnerMove ? (byte)1 : (byte)0;
        WriteUInt16(header, 26, checked((ushort)control.MouseEvents));
        WriteInt32(header, 28, name.Length);
        WriteInt32(header, 32, backgroundId);
        var children = SerializedChildren(control).ToArray();
        WriteInt32(header, 36, children.Length);
        stream.Write(header);
        stream.Write(name);
        _records.WritePayload(stream, control.Type, control.Payload, _encoding);
        foreach (var child in children) WriteControlTree(stream, child, backgroundId, seen);
    }

    private static IEnumerable<GuiEditorControl> SerializedChildren(GuiEditorControl control)
    {
        // A combo box owns its popup menu internally, but Main.pas explicitly skips
        // that implementation child when writing the document's control tree.
        foreach (var child in control.Children)
            if (!(control.Type == GuiControlType.ComboBox && child.Type == GuiControlType.PopupMenu))
                yield return child;
    }

    private static int CountSerializedControls(GuiEditorControl control) =>
        1 + SerializedChildren(control).Sum(CountSerializedControls);

    private static ControlRecordHeader? TryReadControlHeader(Stream stream)
    {
        var first = stream.ReadByte();
        if (first < 0) return null;
        var tail = ReadExactly(stream, ControlHeaderSize - 1);
        var bytes = new byte[ControlHeaderSize];
        bytes[0] = (byte)first;
        Buffer.BlockCopy(tail, 0, bytes, 1, tail.Length);
        var nameLength = ReadInt32(bytes, 28);
        var childCount = ReadInt32(bytes, 36);
        if (nameLength < 0 || nameLength > MaxNameBytes) throw new InvalidDataException($"Invalid GUI name length {nameLength}.");
        if (childCount < 0 || childCount > MaxControls) throw new InvalidDataException($"Invalid GUI child count {childCount}.");
        if (bytes[0] > (byte)GuiControlType.SwitchButton) throw new InvalidDataException($"Unknown GUI type {bytes[0]}.");
        return new ControlRecordHeader(bytes[0], ReadInt32(bytes, 4), ReadInt32(bytes, 8), ReadInt32(bytes, 12), ReadInt32(bytes, 16),
            bytes[20] != 0, bytes[21] != 0, bytes[22] != 0, bytes[23] != 0, bytes[24] != 0, bytes[25] != 0,
            ReadUInt16(bytes, 26), nameLength, ReadInt32(bytes, 32), childCount);
    }

    private readonly record struct ControlRecordHeader(byte Type, int Left, int Top, int Width, int Height,
        bool Enabled, bool Visible, bool Transparent, bool EnableFocus, bool Floating, bool OwnerMove,
        uint MouseEvents, int NameLength, int BackgroundId, int ChildCount);

    private static byte[] ReadExactly(Stream stream, int length)
    {
        if (length < 0) throw new InvalidDataException("Negative byte length.");
        var buffer = new byte[length];
        var done = 0;
        while (done < length)
        {
            var read = stream.Read(buffer, done, length - done);
            if (read == 0) throw new EndOfStreamException($"Expected {length} bytes, received {done}.");
            done += read;
        }
        return buffer;
    }
    private static void SkipExactly(Stream stream, int length)
    {
        if (stream.CanSeek)
        {
            if (stream.Position + length > stream.Length) throw new EndOfStreamException();
            stream.Position += length;
            return;
        }
        _ = ReadExactly(stream, length);
    }
    private static int ReadInt32(Stream stream) => ReadInt32(ReadExactly(stream, 4), 0);
    private static int ReadInt32(byte[] b, int o) => unchecked((int)ReadUInt32(b, o));
    private static uint ReadUInt32(byte[] b, int o) => (uint)(b[o] | b[o + 1] << 8 | b[o + 2] << 16 | b[o + 3] << 24);
    private static ushort ReadUInt16(byte[] b, int o) => (ushort)(b[o] | b[o + 1] << 8);
    private static long ReadInt64(byte[] b, int o) => unchecked((long)((ulong)ReadUInt32(b, o) | (ulong)ReadUInt32(b, o + 4) << 32));
    private static void WriteInt32(byte[] b, int o, int v) => WriteUInt32(b, o, unchecked((uint)v));
    private static void WriteUInt16(byte[] b, int o, ushort v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); }
    private static void WriteUInt32(byte[] b, int o, uint v) { b[o] = (byte)v; b[o + 1] = (byte)(v >> 8); b[o + 2] = (byte)(v >> 16); b[o + 3] = (byte)(v >> 24); }
    private static void WriteInt64(byte[] b, int o, long v) { WriteUInt32(b, o, unchecked((uint)v)); WriteUInt32(b, o + 4, unchecked((uint)((ulong)v >> 32))); }
}

/// <summary>
/// Editor logic from Main.pas: nested control creation, background selection,
/// keyboard/mouse forwarding, component clipboard and asynchronous close sequence.
/// This is intentionally a controller/model; the desktop host builds WinForms or
/// HGE-backed windows and binds its structure/object inspectors.
/// </summary>
public sealed class GuiEditorController
{
    private readonly IGuiEditorControlFactory _factory;
    private readonly IGuiEditorHost _host;
    private readonly GuiDocumentCodec _codec;
    private readonly List<GuiEditorControl> _backgrounds = new();
    private int _mouseX, _mouseY, _copyX, _copyY;

    public GuiEditorController(IGuiEditorControlFactory factory, IGuiEditorHost host, GuiDocumentCodec codec)
    { _factory = factory ?? throw new ArgumentNullException(nameof(factory)); _host = host ?? throw new ArgumentNullException(nameof(host)); _codec = codec ?? throw new ArgumentNullException(nameof(codec)); }
    public IReadOnlyList<GuiEditorControl> Backgrounds => _backgrounds;
    public GuiEditorControl? CurrentBackground { get; private set; }
    public GuiEditorControl? SelectedControl { get; private set; }
    public bool CloseRequested { get; private set; }
    public bool IsDisposing { get; private set; }
    public bool CanClose { get; private set; }
    public int MouseX => _mouseX;
    public int MouseY => _mouseY;

    public GuiEditorControl AddBackground(string name = "Background")
    {
        var background = new GuiEditorControl(GuiControlType.None, name) { BackgroundId = _backgrounds.Count, ReserveIndex = _backgrounds.Count };
        _backgrounds.Add(background);
        CurrentBackground = background;
        _host.BackgroundChanged(background);
        return background;
    }

    public GuiEditorControl? CreateControl(GuiControlType type)
    {
        if (type == GuiControlType.None) return null;
        var owner = SelectedControl ?? CurrentBackground;
        if (owner is null || !CanOwnChildren(owner.Type) || (type == GuiControlType.TabSheet && owner.Type != GuiControlType.PageControl)) return null;
        var control = _factory.Create(type, owner);
        owner.Add(control);
        var ownerVirtualRect = owner.VirtualRect;
        control.Bounds = control.Bounds with
        {
            Left = _mouseX - ownerVirtualRect.Left,
            Top = _mouseY - ownerVirtualRect.Top
        };
        if (type == GuiControlType.TabSheet && owner.Type == GuiControlType.PageControl) ActivateTabPage(owner, control);
        Select(control);
        _host.ControlAdded(owner, control);
        return control;
    }

    public void Select(GuiEditorControl? control)
    {
        SelectedControl = control;
        if (control is not null)
        {
            for (var parent = control.Parent; parent is not null; parent = parent.Parent)
                if (parent.Type == GuiControlType.PageControl) ActivateTabPage(parent, control);
            var root = control;
            while (root.Parent is not null) root = root.Parent;
            if (_backgrounds.Contains(root)) CurrentBackground = root;
        }
        _host.SelectionChanged(control);
        _host.BackgroundChanged(CurrentBackground);
    }

    public bool DeleteSelected()
    {
        if (SelectedControl is null) return false;
        var removed = SelectedControl;
        SelectedControl = null;
        removed.Parent?.Remove(removed);
        _host.ControlRemoved(removed);
        _host.SelectionChanged(null);
        _host.ClearInspector();
        return true;
    }

    public void SelectBackground(GuiEditorControl? background)
    {
        if (background is not null && !_backgrounds.Contains(background)) throw new ArgumentException("Background is not part of this document.", nameof(background));
        SelectedControl = null;
        CurrentBackground = background;
        _host.SelectionChanged(null);
        _host.BackgroundChanged(background);
    }

    public void PointerDown(int button, uint shiftState, int x, int y)
    {
        _mouseX = x; _mouseY = y;
        if (CurrentBackground is not null) _host.DispatchMouseDown(button, shiftState, x, y);
    }
    public void PointerMove(uint shiftState, int x, int y) { _mouseX = x; _mouseY = y; _host.DispatchMouseMove(shiftState, x, y); }
    public void PointerUp(int button, uint shiftState, int x, int y) => _host.DispatchMouseUp(button, shiftState, x, y);
    public void KeyDown(ushort key, uint shiftState) => _host.DispatchKeyDown(key, shiftState);
    public void KeyPress(char key) => _host.DispatchKeyPress(key);
    public void KeyUp(ushort key, uint shiftState) => _host.DispatchKeyUp(key, shiftState);
    public void Render() { if (CurrentBackground is not null && !CloseRequested) _host.Render(CurrentBackground, SelectedControl); }

    public byte[] CopySelected()
    {
        if (SelectedControl is null) return Array.Empty<byte>();
        var virtualRect = SelectedControl.VirtualRect;
        _copyX = virtualRect.Left;
        _copyY = virtualRect.Top;
        // SaveControl writes zero for the copied root Background field.
        var bytes = _codec.WriteSubtree(SelectedControl, backgroundId: 0);
        _host.WriteClipboard(bytes);
        return bytes;
    }

    public GuiEditorControl? PasteIntoSelectionOrBackground()
    {
        var owner = SelectedControl ?? CurrentBackground;
        if (owner is null || !CanPasteChildren(owner.Type)) return null;
        var bytes = _host.ReadClipboard();
        if (bytes.Length == 0) return null;
        using var stream = new MemoryStream(bytes, writable: false);
        var root = _codec.ReadSubtree(stream, owner, _mouseX - _copyX, _mouseY - _copyY);
        foreach (var control in root.DescendantsAndSelf()) _host.ControlAdded(control.Parent!, control);
        Select(root);
        return root;
    }

    public void Load(Stream stream)
    {
        var loaded = _codec.ReadDocument(stream, out _);
        _backgrounds.Clear();
        _backgrounds.AddRange(loaded);
        CurrentBackground = _backgrounds.FirstOrDefault();
        SelectedControl = null;
        _host.SelectionChanged(null);
        _host.BackgroundChanged(CurrentBackground);
        foreach (var background in _backgrounds)
            foreach (var item in background.Children)
                foreach (var child in item.DescendantsAndSelf())
                    if (child.Parent is not null) _host.ControlAdded(child.Parent, child);
    }

    public void Save(Stream stream, byte clientVersion, int guiVersion, DateTimeOffset createTime)
    {
        var delphiDate = createTime.UtcDateTime.ToOADate();
        _codec.WriteDocument(stream, _backgrounds, clientVersion, guiVersion, delphiDate);
    }

    public void BeginClose() { if (IsDisposing) return; CloseRequested = true; IsDisposing = true; CanClose = false; }
    public void CompleteClose() { IsDisposing = false; CanClose = true; }

    private static bool CanOwnChildren(GuiControlType type) => type is not (GuiControlType.Button or GuiControlType.Edit or GuiControlType.Label or GuiControlType.PopupMenu or GuiControlType.ComboBox or GuiControlType.Line);
    private static bool CanPasteChildren(GuiControlType type) => type is not (GuiControlType.Button or GuiControlType.Edit or GuiControlType.Label or GuiControlType.PopupMenu or GuiControlType.ComboBox);
    private static void ActivateTabPage(GuiEditorControl pageControl, GuiEditorControl tab)
    {
        foreach (var page in pageControl.Children)
        {
            page.Visible = ReferenceEquals(page, tab);
        }
    }
}
