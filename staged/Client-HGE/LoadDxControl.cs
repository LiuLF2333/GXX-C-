using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Binary loader foundation for LoadDxControl.pas. The original Delphi unit reads more
/// than twenty versioned VCL/HGE component records. This port preserves the file/header
/// framing and recursive control-tree behavior, and isolates the component payloads behind
/// a strict reader contract until the corresponding Dx* property models are integrated.
/// </summary>
public enum GuiType : byte
{
    None = 0,
    Form = 1,
    Button = 2,
    Edit = 3,
    Label = 4,
    Grid = 5,
    ScrollBox = 6,
    ChatMemo = 7,
    PopupMenu = 8,
    ComboBox = 9,
    PageControl = 10,
    TabSheet = 11,
    TreeView = 12,
    ListView = 13,
    Line = 14,
    FormShape = 15,
    ImageEdit = 16,
    TrackBar = 17,
    MainBottomForm = 18,
    MagicBall = 19,
    SexPanel = 20,
    GroupAttackProgress = 21,
    ImageProgress = 22,
    SwitchButton = 23
}

public sealed class GuiFileHeader
{
    public const int SerializedSize = 56;
    public byte ClientVersion { get; internal set; }
    public ushort GroupCount { get; internal set; }
    public int GuiVersion { get; internal set; }
    public int RootControlCount { get; internal set; }
    public byte[] CreateDateBytes { get; internal set; } = Array.Empty<byte>();
    public IReadOnlyList<string> Groups { get; internal set; } = Array.Empty<string>();
}

/// <summary>The fixed, 40-byte control header found in the legacy .GUI stream.</summary>
public sealed class GuiControlHeader
{
    public const int SerializedSize = 40;
    public GuiType Type { get; internal set; }
    public int Left { get; internal set; }
    public int Top { get; internal set; }
    public int Width { get; internal set; }
    public int Height { get; internal set; }
    public bool Enabled { get; internal set; }
    public bool Visible { get; internal set; }
    public bool Transparent { get; internal set; }
    public bool EnableFocus { get; internal set; }
    public bool Floating { get; internal set; }
    public bool OwnerMove { get; internal set; }
    public uint MouseEvents { get; internal set; }
    public int NameLength { get; internal set; }
    public int Background { get; internal set; }
    public int ChildCount { get; internal set; }
}

/// <summary>Additional control header introduced by the 20160409 file format.</summary>
public sealed class GuiControlHeaderAdd
{
    public const int SerializedSize = 48;
    public int ShowNameLength { get; internal set; }
    public byte ReferenceX { get; internal set; }
    public bool AdjustYByHeight { get; internal set; }
    public bool TopAlignment { get; internal set; }
    public ushort HintTextLength { get; internal set; }
}

public sealed class DxGuiControl
{
    public GuiType Type { get; internal set; }
    public int Left { get; internal set; }
    public int Top { get; internal set; }
    public int Width { get; internal set; }
    public int Height { get; internal set; }
    public bool Enabled { get; internal set; }
    public bool Visible { get; internal set; }
    public bool Transparent { get; internal set; }
    public bool EnableFocus { get; internal set; }
    public bool Floating { get; internal set; }
    public bool OwnerMove { get; internal set; }
    public bool TopAlignment { get; internal set; }
    public bool AdjustYByHeight { get; internal set; }
    public byte ReferenceX { get; internal set; }
    public uint MouseEvents { get; internal set; }
    public int Background { get; internal set; }
    public string Name { get; internal set; } = string.Empty;
    public string ShowName { get; internal set; } = string.Empty;
    public string Hint { get; internal set; } = string.Empty;
    public DxGuiControl? Parent { get; internal set; }
    public IList<DxGuiControl> Children { get; } = new List<DxGuiControl>();
}

public interface IDxGuiControlFactory
{
    /// <summary>Creates the concrete managed/engine control for a serialized GUI kind.</summary>
    DxGuiControl? Create(GuiType type, DxGuiControl? parent);
}

public interface IDxGuiHeaderDecryptor
{
    /// <summary>
    /// Decrypts one control header in place. Delphi uses UnitDes.DecryptDes and a fixed
    /// ANSI key from 20170226 onward; the application should bind its matching UnitDes port.
    /// </summary>
    void Decrypt(Span<byte> header, int guiVersion);
}

public interface IDxGuiComponentPropertyReader
{
    /// <summary>
    /// Reads one control's version-specific serialized property record and applies it to
    /// <paramref name="control"/>. Implementations must consume exactly the bytes belonging
    /// to the component; children are read by the loader after this call.
    /// </summary>
    void ReadProperties(GuiPayloadReader reader, DxGuiControl control, int guiVersion);
}

public sealed class GuiPayloadReader
{
    private readonly BinaryReader _reader;
    private readonly Encoding _encoding;

    internal GuiPayloadReader(BinaryReader reader, Encoding encoding)
    {
        _reader = reader;
        _encoding = encoding;
    }

    public long Position => _reader.BaseStream.Position;
    public long Length => _reader.BaseStream.Length;
    public long Remaining => Length - Position;

    public byte ReadByte() => _reader.ReadByte();
    public bool ReadBoolean() => ReadByte() != 0;
    public ushort ReadUInt16() => _reader.ReadUInt16();
    public int ReadInt32() => _reader.ReadInt32();
    public uint ReadUInt32() => _reader.ReadUInt32();

    public byte[] ReadBytesExactly(int count)
    {
        if (count < 0) throw new InvalidDataException("Negative byte count in .GUI data.");
        var bytes = _reader.ReadBytes(count);
        if (bytes.Length != count) throw new EndOfStreamException("Truncated .GUI component payload.");
        return bytes;
    }

    public string ReadAnsi(int count) => _encoding.GetString(ReadBytesExactly(count));
}

/// <summary>
/// Safe, instance-scoped replacement for the Delphi unit's global pointer-based reader.
/// Header sizes and field order follow DxComponents.pas: file header 56 bytes, control
/// header 40 bytes, and the aligned extension 48 bytes. Component body layouts remain
/// delegated because their record definitions live across the VCL-dependent Dx* units.
/// </summary>
public sealed class DxGuiLoader
{
    public const int HeaderExtensionVersion = 20160409;
    public const int EncryptedHeaderVersion = 20170226;
    private readonly IDxGuiControlFactory _factory;
    private readonly IDxGuiComponentPropertyReader _properties;
    private readonly IDxGuiHeaderDecryptor? _decryptor;
    private readonly Encoding _ansiEncoding;
    private const int MaxControlCount = 100_000;
    private const int MaxStringBytes = 1_048_576;

    public DxGuiLoader(
        IDxGuiControlFactory factory,
        IDxGuiComponentPropertyReader properties,
        IDxGuiHeaderDecryptor? decryptor = null,
        Encoding? ansiEncoding = null)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _properties = properties ?? throw new ArgumentNullException(nameof(properties));
        _decryptor = decryptor;
        if (ansiEncoding is null)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            ansiEncoding = Encoding.GetEncoding(CultureInfo.CurrentCulture.TextInfo.ANSICodePage);
        }
        _ansiEncoding = ansiEncoding;
    }

    public GuiFileHeader? LastFileHeader { get; private set; }

    /// <summary>
    /// Loads all serialized top-level controls under <paramref name="background"/> and
    /// returns the legacy file header's declared root count.
    /// </summary>
    public int LoadControlFromMemory(ReadOnlyMemory<byte> data, DxGuiControl? background, string uiName = "")
    {
        using var stream = new MemoryStream(data.ToArray(), writable: false);
        using var binary = new BinaryReader(stream, _ansiEncoding, leaveOpen: true);
        var reader = new GuiPayloadReader(binary, _ansiEncoding);
        var fileHeader = ReadFileHeader(reader);
        LastFileHeader = fileHeader;

        var topLevelCount = 0;
        while (reader.Remaining >= GuiControlHeader.SerializedSize)
        {
            if (++topLevelCount > MaxControlCount)
                throw new InvalidDataException("GUI root control count exceeds the safety limit.");
            ReadControl(reader, background, fileHeader.GuiVersion, uiName, depth: 0);
        }

        return fileHeader.RootControlCount;
    }

    public int LoadControlFromStream(Stream stream, DxGuiControl? background, string uiName = "")
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return LoadControlFromMemory(memory.ToArray(), background, uiName);
    }

    public static void CopyFont(DxGuiFont destination, GuiFontRecord source)
    {
        ArgumentNullException.ThrowIfNull(destination);
        destination.Color = source.Color;
        destination.BackgroundColor = source.BackgroundColor;
        destination.Size = source.Size;
        destination.Bold = source.Bold;
        destination.Style = source.Style;
        destination.NameLength = source.NameLength;
    }

    public static void CopyFont(GuiFontRecord destination, DxGuiFont source)
    {
        ArgumentNullException.ThrowIfNull(source);
        destination.Color = source.Color;
        destination.BackgroundColor = source.BackgroundColor;
        destination.Size = source.Size;
        destination.Bold = source.Bold;
        destination.Style = source.Style;
        destination.NameLength = source.Name?.Length ?? 0;
    }

    private GuiFileHeader ReadFileHeader(GuiPayloadReader reader)
    {
        _ = reader.ReadBytesExactly(36); // Reserved/description bytes.
        var clientVersion = reader.ReadByte();
        _ = reader.ReadByte();
        var groupCount = reader.ReadUInt16();
        var guiVersion = reader.ReadInt32();
        var controlCount = reader.ReadInt32();
        var date = reader.ReadBytesExactly(8); // Delphi TDateTime raw representation.
        if (controlCount < 0 || controlCount > MaxControlCount)
            throw new InvalidDataException($"Invalid root control count: {controlCount}.");

        var groups = new List<string>(guiVersion >= HeaderExtensionVersion ? groupCount : 0);
        if (guiVersion >= HeaderExtensionVersion)
        {
            for (var i = 0; i < groupCount; i++)
            {
                var length = reader.ReadInt32();
                groups.Add(reader.ReadAnsi(ValidateStringLength(length, "group name")));
            }
        }

        return new GuiFileHeader
        {
            ClientVersion = clientVersion,
            GroupCount = groupCount,
            GuiVersion = guiVersion,
            RootControlCount = controlCount,
            CreateDateBytes = date,
            Groups = groups
        };
    }

    private DxGuiControl? ReadControl(GuiPayloadReader reader, DxGuiControl? parent, int version, string uiName, int depth)
    {
        if (depth > 256) throw new InvalidDataException("GUI control nesting exceeds 256 levels.");
        if (reader.Remaining < GuiControlHeader.SerializedSize)
            throw new EndOfStreamException("Truncated .GUI control header.");

        var rawHeader = reader.ReadBytesExactly(GuiControlHeader.SerializedSize);
        if (version >= EncryptedHeaderVersion)
        {
            if (_decryptor is null)
                throw new InvalidOperationException("This .GUI version encrypts control headers; bind the Delphi-compatible UnitDes decryptor.");
            _decryptor.Decrypt(rawHeader, version);
        }

        var header = ParseControlHeader(rawHeader);
        if (header.NameLength < 0 || header.ChildCount < 0 || header.ChildCount > MaxControlCount)
            throw new InvalidDataException("Invalid name length or child count in .GUI control header.");

        var name = reader.ReadAnsi(ValidateStringLength(header.NameLength, "control name"));
        var control = _factory.Create(header.Type, parent)
            ?? throw new InvalidDataException($"No managed Dx control factory is registered for {header.Type}.");
        ApplyHeader(control, header);
        control.Name = name;
        if (depth == 0) control.Visible = false;

        if (version >= HeaderExtensionVersion)
        {
            var extension = ReadHeaderExtension(reader);
            control.ReferenceX = extension.ReferenceX;
            control.AdjustYByHeight = extension.AdjustYByHeight;
            control.TopAlignment = extension.TopAlignment;
            control.ShowName = reader.ReadAnsi(ValidateStringLength(extension.ShowNameLength, "display name"));
            control.Hint = reader.ReadAnsi(extension.HintTextLength);
        }
        if (version <= 20171106) control.TopAlignment = false;

        parent?.Children.Add(control);
        _properties.ReadProperties(reader, control, version);
        for (var i = 0; i < header.ChildCount; i++)
            ReadControl(reader, control, version, uiName, depth + 1);
        return control;
    }

    private static GuiControlHeader ParseControlHeader(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != GuiControlHeader.SerializedSize) throw new ArgumentException("A control header must be 40 bytes.", nameof(bytes));
        var offset = 0;
        var type = (GuiType)bytes[offset++];
        var header = new GuiControlHeader
        {
            Type = type,
            Left = ReadInt32(bytes, ref offset),
            Top = ReadInt32(bytes, ref offset),
            Width = ReadInt32(bytes, ref offset),
            Height = ReadInt32(bytes, ref offset),
            Enabled = ReadBool(bytes, ref offset),
            Visible = ReadBool(bytes, ref offset),
            Transparent = ReadBool(bytes, ref offset),
            EnableFocus = ReadBool(bytes, ref offset),
            Floating = ReadBool(bytes, ref offset),
            OwnerMove = ReadBool(bytes, ref offset)
        };
        // Delphi aligns the set-of-TMouseButton field to four bytes (offset 24).
        offset = 24;
        header.MouseEvents = ReadUInt32(bytes, ref offset);
        header.NameLength = ReadInt32(bytes, ref offset);
        header.Background = ReadInt32(bytes, ref offset);
        header.ChildCount = ReadInt32(bytes, ref offset);
        if (!Enum.IsDefined(typeof(GuiType), type)) throw new InvalidDataException($"Unknown GUI type value {(byte)type}.");
        return header;
    }

    private static GuiControlHeaderAdd ReadHeaderExtension(GuiPayloadReader reader)
    {
        var bytes = reader.ReadBytesExactly(GuiControlHeaderAdd.SerializedSize);
        var offset = 0;
        var showNameLength = ReadInt32(bytes, ref offset);
        var referenceX = bytes[offset++]; // Enums use the Delphi project's one-byte enum setting.
        var adjust = ReadBool(bytes, ref offset);
        var topAlignment = ReadBool(bytes, ref offset);
        offset = 8; // Reserved byte, then the Word is aligned at offset 8.
        var hintLength = ReadUInt16(bytes, ref offset);
        return new GuiControlHeaderAdd
        {
            ShowNameLength = ValidateStringLength(showNameLength, "display name"),
            ReferenceX = referenceX,
            AdjustYByHeight = adjust,
            TopAlignment = topAlignment,
            HintTextLength = hintLength
        };
    }

    private static void ApplyHeader(DxGuiControl control, GuiControlHeader header)
    {
        control.Type = header.Type;
        control.Left = header.Left;
        control.Top = header.Top;
        control.Width = header.Width;
        control.Height = header.Height;
        control.Enabled = header.Enabled;
        control.Visible = header.Visible;
        control.Transparent = header.Transparent;
        control.EnableFocus = header.EnableFocus;
        control.Floating = header.Floating;
        control.OwnerMove = header.OwnerMove;
        control.MouseEvents = header.MouseEvents;
        control.Background = header.Background;
    }

    private static bool ReadBool(ReadOnlySpan<byte> bytes, ref int offset) => bytes[offset++] != 0;
    private static int ReadInt32(ReadOnlySpan<byte> bytes, ref int offset)
    {
        var result = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(offset, 4));
        offset += 4;
        return result;
    }
    private static uint ReadUInt32(ReadOnlySpan<byte> bytes, ref int offset)
    {
        var result = System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(offset, 4));
        offset += 4;
        return result;
    }
    private static ushort ReadUInt16(ReadOnlySpan<byte> bytes, ref int offset)
    {
        var result = System.Buffers.Binary.BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(offset, 2));
        offset += 2;
        return result;
    }
    private static int ValidateStringLength(int length, string field)
    {
        if (length < 0 || length > MaxStringBytes) throw new InvalidDataException($"Invalid {field} length {length}.");
        return length;
    }
}

public sealed class DxGuiFont
{
    public int Color { get; set; }
    public int BackgroundColor { get; set; }
    public int Size { get; set; }
    public bool Bold { get; set; }
    public int Style { get; set; }
    public string? Name { get; set; }
    public int NameLength { get; set; }
}

public sealed class GuiFontRecord
{
    public int Color { get; set; }
    public int BackgroundColor { get; set; }
    public int Size { get; set; }
    public bool Bold { get; set; }
    public int Style { get; set; }
    public int NameLength { get; set; }
}
