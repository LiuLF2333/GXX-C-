using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.LoginGate;

namespace GameOfGeeM2.CSharp.Launcher;

/// <summary>The Delphi launcher/client version enum; its packed record representation is one byte.</summary>
public enum ClientVersion : byte
{
    V176 = 0,
    V185 = 1,
    Hero = 2,
    Serial = 3,
    MirSequel = 4,
    MirNewUi205 = 5
}

/// <summary>Values serialized into the legacy packed TClientParam record.</summary>
public sealed record ClientLaunchParameters
{
    public uint WindowHandle { get; init; }
    public string GameLoginFileName { get; init; } = "Client.exe";
    public string ServerCaption { get; init; } = "沉默世界";
    public string ServerAddress { get; init; } = "127.0.0.1";
    public int ServerPort { get; init; } = 7000;
    public string UpdateAddress { get; init; } = string.Empty;
    public int UpdatePort { get; init; }
    public string UpdatePassword { get; init; } = string.Empty;
    public uint ClientCrc { get; init; }
    public uint LoginCrc { get; init; }
    public string DomainName { get; init; } = string.Empty;
    public string HomePage { get; init; } = string.Empty;
    public byte MaxClientCount { get; init; } = 3;
    public ushort ScreenWidth { get; init; } = 1024;
    public ushort ScreenHeight { get; init; } = 768;
    public byte BitCount { get; init; } = 16;
    public bool WindowMode { get; init; } = true;
    public bool VSync { get; init; } = true;
    public bool Hardware { get; init; } = true;
    public ClientVersion Version { get; init; } = ClientVersion.Serial;
    public string SemaphoreName { get; init; } = "Mir2ClientRunCount";
    public string MachineId { get; init; } = string.Empty;
    public string ClientDataFile { get; init; } = "ClientData.dat";
    public byte[] ConfigUrlMd5 { get; init; } = new byte[16];
    public string PromotionFlag { get; init; } = string.Empty;
}

/// <summary>
/// Serializes the Win32 Delphi 10.4 packed record. ShortStrings use their length byte
/// followed by CP936 bytes; the Char[1000] member is 1000 UTF-16 code units.
/// </summary>
public static class ClientParamCodec
{
    public const int RecordSize = 3333;
    private static readonly Encoding DefaultAnsi = CreateDefaultAnsi();

    public static byte[] Serialize(ClientLaunchParameters value, Encoding? ansiEncoding = null)
    {
        ArgumentNullException.ThrowIfNull(value);
        ansiEncoding ??= DefaultAnsi;
        if (value.ConfigUrlMd5 is null || value.ConfigUrlMd5.Length != 16)
            throw new ArgumentException("ConfigUrlMd5 must contain exactly 16 bytes.", nameof(value));

        byte[] data = new byte[RecordSize];
        int p = 0;
        WriteUInt32(data, ref p, value.WindowHandle);
        WriteShortString(data, ref p, 256, value.GameLoginFileName, ansiEncoding);
        WriteShortString(data, ref p, 101, value.ServerCaption, ansiEncoding);
        WriteShortString(data, ref p, 101, value.ServerAddress, ansiEncoding);
        WriteInt32(data, ref p, value.ServerPort);
        WriteShortString(data, ref p, 101, value.UpdateAddress, ansiEncoding);
        WriteInt32(data, ref p, value.UpdatePort);
        WriteShortString(data, ref p, 101, value.UpdatePassword, ansiEncoding);
        WriteUInt32(data, ref p, value.ClientCrc);
        WriteUInt32(data, ref p, value.LoginCrc);
        WriteWideChars(data, ref p, 1000, value.DomainName);
        WriteShortString(data, ref p, 256, value.HomePage, ansiEncoding);
        data[p++] = value.MaxClientCount;
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(p), value.ScreenWidth); p += 2;
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(p), value.ScreenHeight); p += 2;
        data[p++] = value.BitCount;
        data[p++] = value.WindowMode ? (byte)1 : (byte)0;
        data[p++] = value.VSync ? (byte)1 : (byte)0;
        data[p++] = value.Hardware ? (byte)1 : (byte)0;
        data[p++] = (byte)value.Version;
        WriteShortString(data, ref p, 41, value.SemaphoreName, ansiEncoding);
        WriteShortString(data, ref p, 33, value.MachineId, ansiEncoding);
        WriteShortString(data, ref p, 256, value.ClientDataFile, ansiEncoding);
        value.ConfigUrlMd5.CopyTo(data, p); p += 16;
        WriteShortString(data, ref p, 41, value.PromotionFlag, ansiEncoding);
        if (p != RecordSize)
            throw new InvalidOperationException($"TClientParam layout mismatch: wrote {p} of {RecordSize} bytes.");
        return data;
    }

    private static void WriteShortString(byte[] buffer, ref int offset, int fieldSize, string value, Encoding encoding)
    {
        byte[] bytes = encoding.GetBytes(value ?? string.Empty);
        int count = Math.Min(bytes.Length, fieldSize - 1);
        buffer[offset] = (byte)count;
        bytes.AsSpan(0, count).CopyTo(buffer.AsSpan(offset + 1, count));
        offset += fieldSize;
    }

    private static void WriteWideChars(byte[] buffer, ref int offset, int charCount, string value)
    {
        int count = Math.Min(value?.Length ?? 0, charCount);
        for (int i = 0; i < count; i++)
            BinaryPrimitives.WriteUInt16LittleEndian(buffer.AsSpan(offset + i * 2), value![i]);
        offset += charCount * 2;
    }

    private static void WriteInt32(byte[] data, ref int offset, int value)
    {
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(offset), value); offset += 4;
    }

    private static void WriteUInt32(byte[] data, ref int offset, uint value)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(offset), value); offset += 4;
    }

    private static Encoding CreateDefaultAnsi()
    {
        // Delphi's ShortString/AnsiString fields use CP_ACP.  Keep the
        // non-Windows fallback at CP936 so portable validators retain the
        // project's historical Chinese test vectors.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : 936;
        return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}

/// <summary>Encodes the two command-line values consumed by Client.dpr.</summary>
public interface ILauncherPayloadCodec
{
    (int Value, string DesKey) CreateRandomKey();
    string EncodeRandomKey(int randomKey);
    string EncodeClientParameters(ReadOnlySpan<byte> record, string desKey);
}

/// <summary>Legacy EncryptUnit/UnitDes, Base64, and EDcode implementation used by Delphi.</summary>
public sealed class LegacyLauncherPayloadCodec : ILauncherPayloadCodec
{
    private const uint NewEncryptKey = 0xC08BE531;
    private const string KeyAlphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz<=>@[\\]";
    private readonly Func<uint> _randomByteValue;

    public LegacyLauncherPayloadCodec(Func<uint>? randomByteValue = null) =>
        _randomByteValue = randomByteValue ?? (() => (uint)Random.Shared.Next(58));

    public string EncodeRandomKey(int randomKey)
    {
        string key = NewEncryptKey.ToString(System.Globalization.CultureInfo.InvariantCulture);
        byte[] encrypted = DesUtils.EncryptDes_New(Encoding.ASCII.GetBytes(randomKey.ToString(System.Globalization.CultureInfo.InvariantCulture)), key);
        return Encoding.ASCII.GetString(GameOfGeeM2.CSharp.Common.EDcode.EncodeString(Base64.Encode(encrypted)));
    }

    public string EncodeClientParameters(ReadOnlySpan<byte> record, string desKey)
    {
        byte[] compressed = GameOfGeeM2.CSharp.Common.EDcode.ZLibCompressBuffer(record);
        if (compressed.Length == 0)
            throw new InvalidOperationException("The Delphi-compatible zlib compressor returned no data.");
        byte[] encrypted = UnitDes.EncryptDes(compressed, desKey);
        return Encoding.ASCII.GetString(GameOfGeeM2.CSharp.Common.EDcode.EncodeString(Base64.Encode(encrypted)));
    }

    public (int Value, string DesKey) CreateRandomKey()
    {
        uint a = _randomByteValue() % 58;
        uint b = _randomByteValue() % 58;
        uint c = _randomByteValue() % 58;
        uint d = _randomByteValue() % 58;
        uint packed = a | (b << 8) | (c << 16) | (d << 24);
        Span<char> chars = stackalloc char[4];
        chars[0] = KeyAlphabet[(int)a];
        chars[1] = KeyAlphabet[(int)b];
        chars[2] = KeyAlphabet[(int)c];
        chars[3] = KeyAlphabet[(int)d];
        return (unchecked((int)packed), new string(chars));
    }
}

public sealed record LauncherSettings
{
    public string Host { get; init; } = "127.0.0.1";
    public string Port { get; init; } = "7000";
    public int ScreenIndex { get; init; } = 1;
    public string MaxClient { get; init; } = "3";
    public int VersionIndex { get; init; } = 3;
    public bool WindowMode { get; init; } = true;
    public bool VSync { get; init; } = true;
    public string ClientExe { get; init; } = string.Empty;
    public string ServerCaption { get; init; } = "沉默世界";
}

/// <summary>Host boundary for persistence and process/file operations.</summary>
public interface ILauncherHost
{
    LauncherSettings LoadSettings(LauncherSettings defaults);
    void SaveSettings(LauncherSettings settings);
    bool FileExists(string path);
    void StartClient(string executablePath, string workingDirectory, string encryptedRandomKey, string encryptedParameters);
}

public sealed class WindowsLauncherHost : ILauncherHost
{
    private readonly string _iniPath;
    private readonly Encoding _encoding;

    public WindowsLauncherHost(string? iniPath = null, Encoding? encoding = null)
    {
        _iniPath = iniPath ?? Path.ChangeExtension(Application.ExecutablePath, ".ini");
        _encoding = encoding ?? RecoveredSlices.LauncherAnsi.Encoding;
    }

    public LauncherSettings LoadSettings(LauncherSettings defaults)
    {
        if (!File.Exists(_iniPath)) return defaults;
        var values = ParseIni(File.ReadAllLines(_iniPath, _encoding));
        return defaults with
        {
            Host = Get(values, "Login", "Host", defaults.Host),
            Port = ReadInt(values, "Port", ParseInt(defaults.Port, 7000)).ToString(CultureInfo.InvariantCulture),
            ScreenIndex = ReadInt(values, "Screen", defaults.ScreenIndex),
            MaxClient = ReadInt(values, "MaxClient", ParseInt(defaults.MaxClient, 3)).ToString(),
            VersionIndex = ReadInt(values, "Version", defaults.VersionIndex),
            WindowMode = ReadBool(values, "WindowMode", true),
            VSync = ReadBool(values, "VSync", true),
            ClientExe = Get(values, "Login", "ClientExe", defaults.ClientExe),
            ServerCaption = Get(values, "Login", "ServerCaption", defaults.ServerCaption)
        };

        int ReadInt(Dictionary<string, string> ini, string key, int fallback) =>
            ParseDelphiInteger(Get(ini, "Login", key, fallback.ToString()), fallback);
        bool ReadBool(Dictionary<string, string> ini, string key, bool fallback) =>
            ParseBool(Get(ini, "Login", key, fallback ? "1" : "0"), fallback);
    }

    public void SaveSettings(LauncherSettings settings)
    {
        var lines = File.Exists(_iniPath) ? File.ReadAllLines(_iniPath, _encoding).ToList() : new List<string>();
        SetIniValue(lines, "Host", settings.Host);
        SetIniValue(lines, "Port", ParseInt(settings.Port, 7000).ToString());
        SetIniValue(lines, "Screen", settings.ScreenIndex.ToString());
        SetIniValue(lines, "MaxClient", ParseInt(settings.MaxClient, 3).ToString());
        SetIniValue(lines, "Version", settings.VersionIndex.ToString());
        SetIniValue(lines, "WindowMode", settings.WindowMode ? "1" : "0");
        SetIniValue(lines, "VSync", settings.VSync ? "1" : "0");
        SetIniValue(lines, "ClientExe", settings.ClientExe);
        File.WriteAllLines(_iniPath, lines, _encoding);
    }

    public bool FileExists(string path) => File.Exists(path);

    public void StartClient(string executablePath, string workingDirectory, string encryptedRandomKey, string encryptedParameters)
    {
        var start = new ProcessStartInfo(executablePath)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false
        };
        start.ArgumentList.Add(encryptedRandomKey);
        start.ArgumentList.Add(encryptedParameters);
        _ = Process.Start(start) ?? throw new InvalidOperationException("Windows did not create the client process.");
    }

    private static Dictionary<string, string> ParseIni(IEnumerable<string> lines)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string section = string.Empty;
        foreach (string raw in lines)
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] is ';' or '#') continue;
            if (line[0] == '[' && line[^1] == ']') { section = line[1..^1]; continue; }
            int equal = line.IndexOf('=');
            if (equal > 0) result[IniKey(section, line[..equal].Trim())] = line[(equal + 1)..].Trim();
        }
        return result;
    }

    private static void SetIniValue(List<string> lines, string key, string value)
    {
        int sectionStart = -1;
        int sectionEnd = lines.Count;
        for (int i = 0; i < lines.Count; i++)
        {
            string line = lines[i].Trim();
            if (line.Length > 2 && line[0] == '[' && line[^1] == ']')
            {
                if (sectionStart >= 0) { sectionEnd = i; break; }
                if (line[1..^1].Equals("Login", StringComparison.OrdinalIgnoreCase)) sectionStart = i;
            }
            else if (sectionStart >= 0)
            {
                int equal = line.IndexOf('=');
                if (equal > 0 && line[..equal].Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                {
                    lines[i] = key + "=" + value;
                    return;
                }
            }
        }

        if (sectionStart < 0)
        {
            if (lines.Count > 0 && lines[^1].Length != 0) lines.Add(string.Empty);
            lines.Add("[Login]");
            sectionStart = lines.Count - 1;
            sectionEnd = lines.Count;
        }
        lines.Insert(sectionEnd, key + "=" + value);
    }

    private static string Get(Dictionary<string, string> values, string section, string key, string fallback) =>
        values.TryGetValue(IniKey(section, key), out string? value) ? value : fallback;

    private static string IniKey(string section, string key) => section + "\0" + key;

    private static int ParseInt(string value, int fallback) => ParseDelphiInteger(value, fallback);
    private static int ParseDelphiInteger(string value, int fallback)
    {
        string text = value.Trim();
        bool negative = text.StartsWith("-", StringComparison.Ordinal);
        if (negative || text.StartsWith("+", StringComparison.Ordinal)) text = text[1..];
        if (text.StartsWith("$", StringComparison.Ordinal) &&
            int.TryParse(text[1..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int hex))
            return negative ? unchecked(-hex) : hex;
        return int.TryParse((negative ? "-" : string.Empty) + text,
            NumberStyles.Integer, CultureInfo.CurrentCulture, out int number) ? number : fallback;
    }
    private static bool ParseBool(string value, bool fallback) => value.Trim() switch
    {
        "1" => true,
        "0" => false,
        _ when bool.TryParse(value, out bool result) => result,
        _ => fallback
    };
}

/// <summary>WinForms equivalent of Launcher/uLauncherMain.pas.</summary>
[System.ComponentModel.DesignerCategory("Form")]
public sealed partial class LauncherForm : Form
{
    private static readonly string[] ScreenModes = ["800x600", "1024x768", "1280x720", "1280x800", "1440x900", "1600x900", "1920x1080"];
    private static readonly string[] VersionNames = ["176", "185", "英雄版", "连击版", "传奇续章", "外传/新UI"];
    private readonly ILauncherHost _host;
    private readonly ILauncherPayloadCodec _payloadCodec;
    private LauncherSettings _settings = new();

    /// <summary>Design-time constructor; creates the editable visual tree only.</summary>
    public LauncherForm()
    {
        _host = null!;
        _payloadCodec = null!;
        InitializeComponent();
    }

    public LauncherForm(ILauncherHost host, ILauncherPayloadCodec payloadCodec)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _payloadCodec = payloadCodec ?? throw new ArgumentNullException(nameof(payloadCodec));
        InitializeComponent();
        _browseButton.Click += BrowseClient;
        _launchButton.Click += LaunchClient;

        _settings = _host.LoadSettings(new LauncherSettings { ClientExe = _clientBox.Text });
        ApplySettings(_settings);
        Log("Client.exe 启动器已就绪。");
        Log("说明：Client.exe 必须由本启动器拉起，直接双击不会显示界面。");
    }

    protected override void WndProc(ref Message m)
    {
        const int WmCopyData = 0x004A;
        if (m.Msg == WmCopyData)
        {
            int ident = RecoveredSlices.LauncherCopyDataPolicy.ExtractIdentifier(m.WParam);
            string message = RecoveredSlices.LauncherCopyDataPolicy.Decode(m.LParam);
            Log($"客户端消息 ident={ident} {message}");
            m.Result = IntPtr.Zero;
            return;
        }
        base.WndProc(ref m);
    }

    private void ApplySettings(LauncherSettings settings)
    {
        _hostBox.Text = settings.Host; _portBox.Text = settings.Port;
        _screenBox.SelectedIndex = InRange(settings.ScreenIndex, ScreenModes.Length) ? settings.ScreenIndex : 1;
        _multiBox.Text = settings.MaxClient;
        _versionBox.SelectedIndex = InRange(settings.VersionIndex, VersionNames.Length) ? settings.VersionIndex : 3;
        _windowCheck.Checked = settings.WindowMode; _vsyncCheck.Checked = settings.VSync;
        _clientBox.Text = settings.ClientExe;
    }

    private LauncherSettings ReadSettings() => _settings with
    {
        Host = _hostBox.Text, Port = _portBox.Text, ScreenIndex = _screenBox.SelectedIndex,
        MaxClient = _multiBox.Text, VersionIndex = _versionBox.SelectedIndex,
        WindowMode = _windowCheck.Checked, VSync = _vsyncCheck.Checked, ClientExe = _clientBox.Text
    };

    private void LaunchClient(object? sender, EventArgs e)
    {
        string exePath = _clientBox.Text.Trim();
        if (!_host.FileExists(exePath))
        {
            MessageBox.Show(this, $"找不到客户端文件：{exePath}\r\n请把本启动器放在 Client.exe 同目录，或用[浏览...]指定路径。", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        int port = ParseInt(_portBox.Text, 7000);
        if (port <= 0 || port > 65535)
        {
            MessageBox.Show(this, $"登录端口不正确：{_portBox.Text}", Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        (ushort width, ushort height) = ParseScreen(_screenBox.SelectedItem?.ToString());
        _settings = ReadSettings();
        _host.SaveSettings(_settings);
        int maxClients = Math.Clamp(ParseInt(_multiBox.Text, 3), 1, 30);
        uint handle = unchecked((uint)Handle.ToInt64());
        var parameters = new ClientLaunchParameters
        {
            WindowHandle = handle, ServerCaption = _settings.ServerCaption, ServerAddress = _hostBox.Text.Trim(),
            ServerPort = port, MaxClientCount = (byte)maxClients, ScreenWidth = width, ScreenHeight = height,
            WindowMode = _windowCheck.Checked, VSync = _vsyncCheck.Checked,
            Version = (ClientVersion)_versionBox.SelectedIndex
        };

        try
        {
            byte[] record = ClientParamCodec.Serialize(parameters);
            var key = _payloadCodec.CreateRandomKey();
            string first = _payloadCodec.EncodeRandomKey(key.Value);
            string second = _payloadCodec.EncodeClientParameters(record, key.DesKey);
            _host.StartClient(exePath, Path.GetDirectoryName(exePath) ?? AppContext.BaseDirectory, first, second);
            string mode = parameters.WindowMode ? "窗口" : "全屏";
            Log($"已启动：{Path.GetFileName(exePath)}  {parameters.ServerAddress}:{port}  {width}x{height}  {mode}  多开={maxClients}");
            Log($"参数块 {record.Length} 字节");
            Log("若客户端没有出现窗口，请把 沉默世界\\debug\\年-月\\日.txt 发给开发者。");
        }
        catch (Exception ex)
        {
            Log("启动失败：" + ex.Message);
            MessageBox.Show(this, "启动 Client.exe 失败：" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void BrowseClient(object? sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog { Title = "选择 Client.exe", Filter = "Client.exe|Client.exe|可执行文件(*.exe)|*.exe", FileName = _clientBox.Text };
        if (dialog.ShowDialog(this) == DialogResult.OK) _clientBox.Text = dialog.FileName;
    }

    private void Log(string message)
    {
        _log.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
        _log.SelectionStart = _log.TextLength; _log.ScrollToCaret();
    }

    private static bool InRange(int value, int count) => value >= 0 && value < count;
    private static int ParseInt(string value, int fallback) => ParseDelphiInteger(value, fallback);
    private static int ParseDelphiInteger(string value, int fallback)
    {
        string text = value.Trim();
        bool negative = text.StartsWith("-", StringComparison.Ordinal);
        if (negative || text.StartsWith("+", StringComparison.Ordinal)) text = text[1..];
        if (text.StartsWith("$", StringComparison.Ordinal) &&
            int.TryParse(text[1..], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int hex))
            return negative ? unchecked(-hex) : hex;
        return int.TryParse((negative ? "-" : string.Empty) + text,
            NumberStyles.Integer, CultureInfo.CurrentCulture, out int number) ? number : fallback;
    }

    private static (ushort Width, ushort Height) ParseScreen(string? text)
    {
        if (text is not null)
        {
            string[] parts = text.Split('x');
            if (parts.Length == 2 && ushort.TryParse(parts[0], out ushort width) && ushort.TryParse(parts[1], out ushort height))
                return (width, height);
        }
        return (1024, 768);
    }

}
