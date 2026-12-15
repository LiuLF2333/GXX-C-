using System.Buffers.Binary;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.MakeGameLogin;

/// <summary>
/// Managed skin byte model reconstructed from MakeGameLogin/DelphiSource/uFrmLoginSkin.pas.
/// Offsets and record sizes are the original 32-bit TSkinData layout.
/// </summary>
public sealed class LoginSkinData : IDisposable
{
    public const int InstanceSize = 0x7F8;
    private static readonly int[] StreamOffsets = BuildStreamOffsets();
    private readonly byte[] _data = new byte[InstanceSize];
    private readonly Dictionary<int, MemoryStream> _streams = new();
    private string _marqueeType = "png";
    private bool _disposed;

    public ReadOnlyMemory<byte> Data => _data;
    public string MarqueeType { get => _marqueeType; set => _marqueeType = value ?? string.Empty; }
    public IReadOnlyDictionary<int, MemoryStream> Streams => _streams;

    public LoginSkinData(bool initializeDefaults = true)
    {
        foreach (int offset in StreamOffsets) _streams.Add(offset, new MemoryStream());
        if (initializeDefaults) InitializeDefaults();
    }

    public byte GetByte(int offset) { ValidateRange(offset, 1); return _data[offset]; }
    public void SetByte(int offset, byte value) { ValidateRange(offset, 1); _data[offset] = value; }
    public int GetInt32(int offset) { ValidateRange(offset, 4); return BinaryPrimitives.ReadInt32LittleEndian(_data.AsSpan(offset, 4)); }
    public void SetInt32(int offset, int value) { ValidateRange(offset, 4); BinaryPrimitives.WriteInt32LittleEndian(_data.AsSpan(offset, 4), value); }
    public MemoryStream GetStream(int offset) => _streams.TryGetValue(offset, out MemoryStream? stream)
        ? stream : throw new ArgumentOutOfRangeException(nameof(offset), "No skin stream exists at this offset.");

    internal Span<byte> GetWritableData()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return _data;
    }

    public void InitializeDefaults()
    {
        Array.Clear(_data);
        _data[4] = 1;
        SetInt32(0x677, 0x004080FF);
        SetInt32(0x67B, 0x0000FF00);
        SetInt32(0x67F, 0x000000FF);

        int[,] bounds =
        {
            {0x395,0x05F,0x01A,0x01A}, {0x3B0,0x05E,0x020,0x020}, {0x157,0x0B6,0x101,0x136},
            {0x156,0x1FB,0x0A2,0x014}, {0x208,0x1FC,0x04E,0x013}, {0x156,0x222,0x030,0x00C},
            {0x18C,0x222,0x0CC,0x00C}, {0x156,0x234,0x030,0x00C}, {0x18A,0x234,0x0CC,0x00C},
            {0x156,0x246,0x030,0x00C}, {0x18A,0x246,0x0CC,0x00C}, {0x273,0x0B6,0x14B,0x165},
            {0x352,0x22D,0x070,0x029}, {0x352,0x082,0x066,0x025}, {0x172,0x082,0x066,0x025},
            {0x2D9,0x262,0x070,0x029}, {0x1EA,0x082,0x066,0x025}, {0x262,0x082,0x066,0x025},
            {0x2DA,0x082,0x066,0x025}, {0x352,0x262,0x070,0x029}, {0x2D9,0x22D,0x070,0x029},
            {0x156,0x25A,0x100,0x014}, {0x260,0x22F,0x070,0x029}
        };
        for (int i = 0; i < 23; i++)
            for (int field = 0; field < 4; field++)
                SetInt32(5 + 0x37 * i + field * 4, bounds[i, field]);

        byte[] template = [0x04, 0xCB, 0xCE, 0xCC, 0xE5, 0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
            0xFF,0x80,0x40,0,0,9,0,0,0];
        for (int i = 0; i < 30; i++)
        {
            int offset = 5 + 0x37 * i;
            template.CopyTo(_data, offset + 0x10);
            _data[offset + 0x2E] = i >= 23 ? (byte)1 : (byte)0;
            if (i is 8 or 10) SetInt32(offset + 0x25, 0x00FFFFFF);
        }

        Array.Clear(_data, 0x7B8, 0x2C);
        SetInt32(0x6C3, 0);
        _data[0x6C7] = 0;
        _data[0x6C8] = 1;
        _data[0x6C9] = 1;
        SetInt32(0x6CA, 0x0E);
        SetInt32(0x6CE, 0x00737373);
        SetInt32(0x6D2, 0x00737373);
        SetInt32(0x6D6, 0x00171717);
        SetInt32(0x6DE, 0);
        SetInt32(0x6DA, 0x000000FF);
        _data[0x6E2] = 0;
        SetInt32(0x6E3, 0x00171717);
        SetInt32(0x6EB, 0);
        SetInt32(0x6E7, 0x000000FF);
        _data[0x6EF] = 0;
        _marqueeType = "png";
        Array.Clear(_data, 0x7E4, 4);
        foreach (MemoryStream stream in _streams.Values) { stream.SetLength(0); stream.Position = 0; }
    }

    /// <summary>
    /// Initializes the original built-in resource images when the host can supply
    /// the executable's RT_RCDATA entries. Missing resources leave those streams
    /// empty, matching the source port's recovery behavior for builds without them.
    /// </summary>
    public void LoadDefaultResources(Func<string, byte[]?> loadResource)
    {
        ArgumentNullException.ThrowIfNull(loadResource);
        Load("MainBG", 0x6F4);
        string[] names = ["Minimize", "Close", "StartRun", "Setting", "HomePage", "AddServer",
            "NewAccount", "ChangePwd", "GetBackPwd", "GameExit", "Cancel"];
        for (int i = 0; i < names.Length; i++)
        {
            Load(names[i] + "0", 0x708 + 16 * i);
            Load(names[i] + "1", 0x70C + 16 * i);
            Load(names[i] + "2", 0x710 + 16 * i);
            if (i >= 2 && i != 9) Load(names[i] + "3", 0x714 + 16 * i);
        }
        Load("Progress0", 0x6F8);
        Load("Progress1", 0x6FC);
        Load("Progress0", 0x700);
        Load("Progress2", 0x704);
        Load("CustomerService0", 0x7E8);
        Load("CustomerService1", 0x7EC);
        Load("CustomerService2", 0x7F0);

        void Load(string name, int offset)
        {
            byte[]? bytes = loadResource(name);
            if (bytes is null) return;
            MemoryStream stream = GetStream(offset);
            stream.SetLength(0);
            stream.Write(bytes);
            stream.Position = 0;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        foreach (MemoryStream stream in _streams.Values) stream.Dispose();
        _streams.Clear();
        _disposed = true;
    }

    private void ValidateRange(int offset, int length)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegative(offset);
        if (offset > _data.Length - length) throw new ArgumentOutOfRangeException(nameof(offset));
    }

    internal static int[] AllStreamOffsets => StreamOffsets;

    private static int[] BuildStreamOffsets()
    {
        var offsets = new List<int> { 0x6F4 };
        for (int i = 0; i < 11; i++)
            offsets.AddRange([0x708 + 16 * i, 0x70C + 16 * i, 0x710 + 16 * i, 0x714 + 16 * i]);
        offsets.AddRange([0x6F8, 0x6FC, 0x700, 0x704, 0x7E8, 0x7EC, 0x7F0, 0x7F4]);
        return offsets.ToArray();
    }
}

/// <summary>Pure file format functions shared by the editor and file-based checks.</summary>
public static class LoginSkinFile
{
    private static readonly byte[] Guid = [0x40,0xDB,0xAE,0xE6,0x70,0x43,0xF9,0x4B,0x96,0xD5,0x45,0x7D,0x91,0xAC,0x87,0x36];
    private static readonly int[] LegacyOffsets = LoginSkinData.AllStreamOffsets;
    private static readonly Encoding LegacyEncoding = Encoding.Latin1;

    public static uint Crc32(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty) return 0;
        uint crc = 0x24399977;
        foreach (byte value in bytes)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
        }
        return crc ^ 0xFFFFFFFF;
    }

    public static byte[] Save(LoginSkinData skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        using var payload = new MemoryStream();
        payload.Write(skin.Data.Span.Slice(4, 1));
        payload.Write(skin.Data.Span.Slice(5, 0x672));
        payload.Write(skin.Data.Span.Slice(0x677, 0x4C));
        payload.Write(skin.Data.Span.Slice(0x6C3, 0x13));
        payload.Write(skin.Data.Span.Slice(0x6D6, 0x0D));
        payload.Write(skin.Data.Span.Slice(0x6E3, 0x0D));

        byte[] typeBytes = LegacyEncoding.GetBytes(skin.MarqueeType);
        WriteInt32(payload, typeBytes.Length);
        payload.Write(typeBytes);
        WriteStream(payload, skin.GetStream(0x6F4));
        payload.Write(skin.Data.Span.Slice(0x7B8, 44));
        for (int i = 0; i < 11; i++)
            for (int j = 0; j < 4; j++) WriteStream(payload, skin.GetStream(0x708 + 16 * i + 4 * j));
        WriteStream(payload, skin.GetStream(0x6F8));
        WriteStream(payload, skin.GetStream(0x6FC));
        WriteStream(payload, skin.GetStream(0x700));
        WriteStream(payload, skin.GetStream(0x704));
        payload.Write(skin.Data.Span.Slice(0x7E4, 4));
        WriteStream(payload, skin.GetStream(0x7E8));
        WriteStream(payload, skin.GetStream(0x7EC));
        WriteStream(payload, skin.GetStream(0x7F0));
        WriteStream(payload, skin.GetStream(0x7F4));

        if (payload.Length > int.MaxValue) throw new InvalidDataException("Skin payload exceeds supported format length.");
        byte[] result = new byte[checked(28 + (int)payload.Length)];
        Guid.CopyTo(result, 0);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(16, 4), 5);
        BinaryPrimitives.WriteInt32LittleEndian(result.AsSpan(20, 4), (int)payload.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(24, 4), Crc32(payload.GetBuffer().AsSpan(0, (int)payload.Length)));
        payload.GetBuffer().AsSpan(0, (int)payload.Length).CopyTo(result.AsSpan(28));
        return result;
    }

    public static bool TryLoad(ReadOnlySpan<byte> file, LoginSkinData skin)
    {
        ArgumentNullException.ThrowIfNull(skin);
        try
        {
            if (file.Length < 28 || !file[..16].SequenceEqual(Guid)) return false;
            int version = BinaryPrimitives.ReadInt32LittleEndian(file.Slice(16, 4));
            int payloadSize = BinaryPrimitives.ReadInt32LittleEndian(file.Slice(20, 4));
            uint checksum = BinaryPrimitives.ReadUInt32LittleEndian(file.Slice(24, 4));
            if (payloadSize <= 0 || payloadSize > file.Length - 28) return false;
            ReadOnlySpan<byte> payload = file.Slice(28, payloadSize);
            if (Crc32(payload) != checksum) return false;

            using var reader = new MemoryStream(payload.ToArray(), writable: false);
            Span<byte> data = MemoryMarshalHelper.GetWritable(skin);
            ReadExact(reader, data.Slice(4, 1));
            ReadExact(reader, data.Slice(5, 0x672));
            ReadExact(reader, data.Slice(0x677, 0x4C));
            ReadExact(reader, data.Slice(0x6C3, 0x13));
            ReadExact(reader, data.Slice(0x6D6, 0x0D));
            ReadExact(reader, data.Slice(0x6E3, 0x0D));

            skin.MarqueeType = string.Empty;
            if (version > 1)
            {
                int length = ReadInt32(reader);
                if (length < 0 || length > reader.Length - reader.Position) return false;
                byte[] text = new byte[length];
                ReadExact(reader, text);
                skin.MarqueeType = LegacyEncoding.GetString(text);
            }
            ReadStream(reader, skin.GetStream(0x6F4));
            if (version >= 4) ReadExact(reader, data.Slice(0x7B8, 44));
            foreach (int offset in LegacyOffsets.Skip(1).Take(44)) ReadStream(reader, skin.GetStream(offset));
            if (version >= 3)
            {
                ReadStream(reader, skin.GetStream(0x6F8));
                ReadStream(reader, skin.GetStream(0x6FC));
                ReadStream(reader, skin.GetStream(0x700));
                ReadStream(reader, skin.GetStream(0x704));
            }
            if (version >= 5)
            {
                ReadExact(reader, data.Slice(0x7E4, 4));
                ReadStream(reader, skin.GetStream(0x7E8));
                ReadStream(reader, skin.GetStream(0x7EC));
                ReadStream(reader, skin.GetStream(0x7F0));
                ReadStream(reader, skin.GetStream(0x7F4));
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or ArgumentException or OverflowException)
        {
            return false;
        }
    }

    public static bool TryLoadFile(string path, LoginSkinData skin)
    {
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
        try { return TryLoad(File.ReadAllBytes(path), skin); }
        catch (IOException) { return false; }
    }

    public static void SaveFile(string path, LoginSkinData skin) => File.WriteAllBytes(path, Save(skin));

    private static void WriteStream(Stream destination, MemoryStream source)
    {
        long size = source.Length;
        Span<byte> length = stackalloc byte[8];
        BinaryPrimitives.WriteInt64LittleEndian(length, size);
        destination.Write(length);
        if (size > 0)
        {
            source.Position = 0;
            destination.Write(source.GetBuffer().AsSpan(0, checked((int)size)));
            source.Position = size; // TStream.CopyFrom leaves the source at EOF.
        }
    }

    private static void ReadStream(Stream source, MemoryStream destination)
    {
        Span<byte> lengthBytes = stackalloc byte[8];
        ReadExact(source, lengthBytes);
        long length = BinaryPrimitives.ReadInt64LittleEndian(lengthBytes);
        destination.SetLength(0);
        destination.Position = 0;
        // Delphi reads the signed Int64 and only copies when it is positive;
        // non-positive malformed values therefore leave the just-cleared slot empty.
        if (length <= 0) return;
        if (length > int.MaxValue || length > source.Length - source.Position)
            throw new InvalidDataException("Invalid skin stream length.");
        source.CopyToExactly(destination, length);
    }

    private static void WriteInt32(Stream stream, int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, value);
        stream.Write(bytes);
    }

    private static int ReadInt32(Stream stream)
    {
        Span<byte> bytes = stackalloc byte[4]; ReadExact(stream, bytes);
        return BinaryPrimitives.ReadInt32LittleEndian(bytes);
    }

    private static void ReadExact(Stream stream, Span<byte> buffer)
    {
        int read = 0;
        while (read < buffer.Length)
        {
            int count = stream.Read(buffer[read..]);
            if (count == 0) throw new EndOfStreamException();
            read += count;
        }
    }

    private static void ReadExact(Stream stream, byte[] buffer) => ReadExact(stream, buffer.AsSpan());
}

internal static class SkinStreamExtensions
{
    public static void CopyToExactly(this Stream source, Stream destination, long count)
    {
        byte[] buffer = new byte[81920];
        while (count > 0)
        {
            int read = source.Read(buffer, 0, (int)Math.Min(buffer.Length, count));
            if (read == 0) throw new EndOfStreamException();
            destination.Write(buffer, 0, read);
            count -= read;
        }
    }
}

internal static class MemoryMarshalHelper
{
    public static Span<byte> GetWritable(LoginSkinData skin)
    {
        // The public model intentionally exposes only read-only bytes. Its exact
        // loader implementation is kept in the same assembly through this bridge.
        return skin.GetWritableData();
    }
}

/// <summary>Host boundary for VCL skin controls and file dialog integration.</summary>
public interface ILoginSkinHost
{
    string? ChooseOpenSkin(string filter, string title);
    string? ChooseSaveSkin(string filter, string title, string defaultExtension);
    void ApplySkinData(LoginSkinData skin);
    void CaptureSkinData(LoginSkinData skin);
    void ShowInformation(string message, string title);
    byte[]? LoadSkinResource(string resourceName);
    Control? CreateEditorSurface(TFrmLoginSkin form, LoginSkinData skin);
}

/// <summary>
/// Core login-skin editor shell. The original form contains 138 VCL controls and
/// JVCL design/inspector surfaces; their live object mapping is supplied by host
/// adapters while the format and open/save actions are kept here.
/// </summary>
public sealed class TFrmLoginSkin : Form
{
    private readonly ILoginSkinHost _host;
    public LoginSkinData SkinData { get; }
    public Button btnOpen { get; } = new() { Text = "打开" };
    public Button btnSaveAs { get; } = new() { Text = "另存为" };

    public TFrmLoginSkin(ILoginSkinHost host, LoginSkinData? skinData = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        SkinData = skinData ?? new LoginSkinData();
        Text = "FrmLoginSkin";
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1184, 790);
        Font = new Font("SimSun", 9f, FontStyle.Regular, GraphicsUnit.Point);
        if (skinData is null) SkinData.LoadDefaultResources(host.LoadSkinResource);
        var left = new Panel { Dock = DockStyle.Left, Width = 200, MinimumSize = new Size(200, 0) };
        var tools = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42 };
        btnOpen.SetBounds(20, 7, 70, 25);
        btnSaveAs.SetBounds(108, 7, 84, 25);
        btnOpen.Click += btnOpenClick;
        btnSaveAs.Click += btnSaveAsClick;
        tools.Controls.AddRange([btnOpen, btnSaveAs]);
        left.Controls.Add(tools);
        Controls.Add(left);
        Control? editorSurface = host.CreateEditorSurface(this, SkinData);
        if (editorSurface is not null)
        {
            editorSurface.Dock = DockStyle.Fill;
            Controls.Add(editorSurface);
        }
        FormClosed += (_, _) => { if (skinData is null) SkinData.Dispose(); };
    }

    public void btnOpenClick(object? sender, EventArgs e)
    {
        string? path = _host.ChooseOpenSkin("皮肤文件(*.gxxskin, *.geeskin, *.v8skin)|*.gxxskin;*.geeskin;*.v8skin", "");
        if (string.IsNullOrEmpty(path)) return;
        if (!LoginSkinFile.TryLoadFile(path, SkinData))
        {
            _host.ShowInformation("无法读取登录器皮肤文件", "信息");
            return;
        }
        _host.ApplySkinData(SkinData);
    }

    public void btnSaveAsClick(object? sender, EventArgs e)
    {
        string? path = _host.ChooseSaveSkin("皮肤文件(*.gxxskin)|*.gxxskin", "", "geeskin");
        if (string.IsNullOrEmpty(path)) return;
        _host.CaptureSkinData(SkinData);
        string target = Path.ChangeExtension(path, ".gxxskin");
        LoginSkinFile.SaveFile(target, SkinData);
    }
}
