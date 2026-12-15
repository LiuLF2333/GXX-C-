using System.Buffers.Binary;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>Runtime projection for one Delphi TDxControl.</summary>
public interface IGuiRuntimeControl
{
    GuiControlRecordType ControlType { get; }
    string Name { get; set; }
    int Left { get; set; }
    int Top { get; set; }
    int Width { get; set; }
    int Height { get; set; }
    bool Enabled { get; set; }
    bool Visible { get; set; }
    bool Transparent { get; set; }
    bool EnableFocus { get; set; }
    bool Floating { get; set; }
    int Tag { get; set; }

    /// <summary>The TDxControl image callback inherited from the owner.</summary>
    Delegate? ImageProvider { get; set; }

    void AddChild(IGuiRuntimeControl child);
    void ApplySerializedPayload(ReadOnlyMemory<byte> payload, int guiVersion);
}

public interface IGuiRuntimePageControl : IGuiRuntimeControl
{
    int ActivePageIndex { get; set; }
}

public interface IGuiRuntimeControlFactory
{
    IGuiRuntimeControl Create(GuiControlRecordType type, IGuiRuntimeControl owner);
}

/// <summary>
/// Reads one type-specific record (including its trailing ANSI font/caption strings).
/// It must stop exactly at the next child TGuiHeader, matching LoadComponent.
/// </summary>
public interface IGuiRuntimePayloadReader
{
    ReadOnlyMemory<byte> ReadPayload(Stream stream, GuiControlRecordType type, int guiVersion);
}

/// <summary>Factory registry corresponding to TGuiManage.NewDxControl's case table.</summary>
public sealed class GuiRuntimeControlRegistry : IGuiRuntimeControlFactory
{
    private readonly Dictionary<GuiControlRecordType, Func<IGuiRuntimeControl, IGuiRuntimeControl>> _creators = new();

    // These are precisely the tags constructed by NewDxControl in GuiManage.pas.
    private static readonly GuiControlRecordType[] DelphiSupportedTypes =
    [
        GuiControlRecordType.Form,
        GuiControlRecordType.Button,
        GuiControlRecordType.Edit,
        GuiControlRecordType.Label,
        GuiControlRecordType.Grid,
        GuiControlRecordType.ChatMemo,
        GuiControlRecordType.PopupMenu,
        GuiControlRecordType.ComboBox,
        GuiControlRecordType.PageControl,
        GuiControlRecordType.TabSheet,
        GuiControlRecordType.TreeView,
        GuiControlRecordType.ListView
    ];

    public static IReadOnlyList<GuiControlRecordType> SupportedTypes => DelphiSupportedTypes;

    public void Register(GuiControlRecordType type, Func<IGuiRuntimeControl, IGuiRuntimeControl> creator)
    {
        ArgumentNullException.ThrowIfNull(creator);
        if (!DelphiSupportedTypes.Contains(type))
            throw new ArgumentOutOfRangeException(nameof(type), type, "GuiManage.pas does not construct this tag.");
        if (!_creators.TryAdd(type, creator))
            throw new InvalidOperationException($"A factory for {type} is already registered.");
    }

    public IGuiRuntimeControl Create(GuiControlRecordType type, IGuiRuntimeControl owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        if (!_creators.TryGetValue(type, out var creator))
            throw new NotSupportedException($"No runtime GUI control factory is registered for {type}.");
        var control = creator(owner) ?? throw new InvalidOperationException($"The {type} factory returned null.");
        if (control.ControlType != type)
            throw new InvalidOperationException($"The {type} factory created {control.ControlType}.");
        return control;
    }
}

/// <summary>
/// Recursive runtime loader from GuiManage.pas. It consumes a stream positioned at
/// the first 40-byte TGuiHeader (the caller handles any outer file header). Common
/// properties and payload order match NewDxControl/LoadComponent/LoadSubComponent.
/// </summary>
public sealed class DxGuiManageLoader
{
    public const int ControlHeaderSize = 40;
    public const int DefaultMaximumNameBytes = 65_535;
    public const int DefaultMaximumControls = 100_000;

    private readonly IGuiRuntimeControlFactory _factory;
    private readonly IGuiRuntimePayloadReader _payloadReader;
    private readonly Encoding _ansiEncoding;
    private readonly int _maximumNameBytes;
    private readonly int _maximumControls;

    public DxGuiManageLoader(IGuiRuntimeControlFactory factory, IGuiRuntimePayloadReader payloadReader,
        Encoding ansiEncoding, int maximumNameBytes = DefaultMaximumNameBytes,
        int maximumControls = DefaultMaximumControls)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _payloadReader = payloadReader ?? throw new ArgumentNullException(nameof(payloadReader));
        _ansiEncoding = ansiEncoding ?? throw new ArgumentNullException(nameof(ansiEncoding));
        if (maximumNameBytes < 0) throw new ArgumentOutOfRangeException(nameof(maximumNameBytes));
        if (maximumControls <= 0) throw new ArgumentOutOfRangeException(nameof(maximumControls));
        _maximumNameBytes = maximumNameBytes;
        _maximumControls = maximumControls;
    }

    public IReadOnlyList<IGuiRuntimeControl> LoadFromStream(Stream stream, IGuiRuntimeControl background,
        int guiVersion = 0)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentNullException.ThrowIfNull(background);
        if (!stream.CanRead || !stream.CanSeek)
            throw new ArgumentException("GuiManage.pas requires a readable, seekable stream.", nameof(stream));

        var roots = new List<IGuiRuntimeControl>();
        var controlCount = 0;
        while (stream.Position < stream.Length)
        {
            var headerBytes = ReadHeaderOrEnd(stream);
            if (headerBytes is null) break;
            var root = ReadControl(stream, background, headerBytes, guiVersion, ref controlCount);
            roots.Add(root);
        }
        return roots.AsReadOnly();
    }

    private IGuiRuntimeControl ReadControl(Stream stream, IGuiRuntimeControl owner, byte[] header,
        int guiVersion, ref int controlCount)
    {
        if (++controlCount > _maximumControls)
            throw new InvalidDataException("GUI control count exceeds the configured safety limit.");

        var tag = header[0];
        if (!Enum.IsDefined(typeof(GuiControlRecordType), tag))
            throw new InvalidDataException($"Unknown GUI control tag {tag}.");
        var type = (GuiControlRecordType)tag;
        var nameLength = ReadInt32(header, 28);
        var childCount = ReadInt32(header, 36);
        if (nameLength < 0 || nameLength > _maximumNameBytes)
            throw new InvalidDataException($"Invalid GUI control name length {nameLength}.");
        if (childCount < 0 || childCount > _maximumControls - controlCount)
            throw new InvalidDataException($"Invalid GUI child count {childCount}.");

        // Fail before consuming the name or payload. Delphi returns nil for unsupported
        // tags but then leaves the stream inside the record; explicit failure avoids that
        // silent desynchronization while preserving its intentionally limited registry.
        var control = _factory.Create(type, owner);
        // TGuiHeader is laid out with Delphi's default 4-byte alignment: the byte-sized
        // enum is followed by padding and the four Integers begin at offset 4. The final
        // header stays 40 bytes with NameLen/Background/Count at offsets 28/32/36.
        control.Left = ReadInt32(header, 4);
        control.Top = ReadInt32(header, 8);
        control.Width = ReadInt32(header, 12);
        control.Height = ReadInt32(header, 16);
        control.Enabled = header[20] != 0;
        control.Visible = header[21] != 0;
        control.Transparent = header[22] != 0;
        control.EnableFocus = header[23] != 0;
        control.Floating = header[24] != 0;
        control.ImageProvider = owner.ImageProvider;
        control.Tag = tag;
        control.Name = _ansiEncoding.GetString(ReadExactly(stream, nameLength));

        var payload = _payloadReader.ReadPayload(stream, type, guiVersion);
        control.ApplySerializedPayload(payload, guiVersion);
        owner.AddChild(control);

        // LoadComponent sets this while handling a tab sheet, before its children load.
        if (type == GuiControlRecordType.TabSheet && owner is IGuiRuntimePageControl pageControl)
            pageControl.ActivePageIndex = 0;

        for (var childIndex = 0; childIndex < childCount; childIndex++)
        {
            var childHeader = ReadHeaderOrEnd(stream) ??
                throw new EndOfStreamException("GUI stream ended before the declared child controls were read.");
            var child = ReadControl(stream, control, childHeader, guiVersion, ref controlCount);
            // ReadControl attaches to its owner after its payload has been decoded.
            _ = child;
        }

        return control;
    }

    private static byte[]? ReadHeaderOrEnd(Stream stream)
    {
        if (stream.Position >= stream.Length) return null;
        var remaining = stream.Length - stream.Position;
        if (remaining < ControlHeaderSize)
            throw new EndOfStreamException($"Truncated GUI control header ({remaining} of {ControlHeaderSize} bytes remain).");
        return ReadExactly(stream, ControlHeaderSize);
    }

    private static byte[] ReadExactly(Stream stream, int count)
    {
        var result = new byte[count];
        var offset = 0;
        while (offset < result.Length)
        {
            var read = stream.Read(result, offset, result.Length - offset);
            if (read == 0) throw new EndOfStreamException("Unexpected end of GUI stream.");
            offset += read;
        }
        return result;
    }

    private static int ReadInt32(ReadOnlySpan<byte> bytes, int offset) =>
        BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(offset, sizeof(int)));
}
