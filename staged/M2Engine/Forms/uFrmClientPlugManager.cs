using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.Common;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

public sealed record PlugClientInfo(string FileName, string Md5);

/// <summary>Filesystem and engine callbacks used by the legacy client plug-in manager.</summary>
public interface IClientPlugManagerHost
{
    string ExecutableDirectory { get; }
    bool IsTerminated { get; }
    IEnumerable<string> EnumerateDllFiles(string directory);
    void ProcessMessages();
    void SendPlugClientList();
    DialogResult ShowModal(Form form);
}

public sealed class ClientPlugManagerHost : IClientPlugManagerHost
{
    private readonly Action _sendPlugClientList;
    private readonly Func<bool> _isTerminated;
    public string ExecutableDirectory { get; }
    public bool IsTerminated => _isTerminated();

    public ClientPlugManagerHost(
        Action sendPlugClientList,
        string? executablePath = null,
        Func<bool>? isTerminated = null)
    {
        _sendPlugClientList = sendPlugClientList ?? throw new ArgumentNullException(nameof(sendPlugClientList));
        _isTerminated = isTerminated ?? (() => false);
        ExecutableDirectory = Path.GetDirectoryName(executablePath ?? Environment.ProcessPath)
            ?? AppContext.BaseDirectory;
    }

    public IEnumerable<string> EnumerateDllFiles(string directory) =>
        Directory.EnumerateFiles(directory, "*.dll", SearchOption.TopDirectoryOnly);

    public void ProcessMessages() => Application.DoEvents();
    public void SendPlugClientList() => _sendPlugClientList();
    public DialogResult ShowModal(Form form) => form.ShowDialog();
}

/// <summary>
/// Ports LoadPlugClientFiles: immediate PlugClient/*.dll enumeration, lowercase
/// MD5 text, newline-delimited manifest, legacy six-bit encoding and BufferCrc.
/// </summary>
public sealed class ClientPlugManifest
{
    private readonly IClientPlugManagerHost _host;
    private readonly Encoding _legacyEncoding;
    private readonly List<PlugClientInfo> _plugins = new();

    public IReadOnlyList<PlugClientInfo> Plugins => _plugins;
    public string EncodedMd5List { get; private set; } = string.Empty;
    public int Md5ListLength { get; private set; }
    public uint Md5ListCrc { get; private set; }

    public ClientPlugManifest(IClientPlugManagerHost host, Encoding? legacyEncoding = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        if (legacyEncoding is null)
        {
            _legacyEncoding = GetWindowsAnsiEncoding();
        }
        else
        {
            _legacyEncoding = legacyEncoding;
        }
    }

    internal static Encoding GetWindowsAnsiEncoding()
        => ClientPlugShortStringPolicy.GetWindowsAnsiEncoding();

    public void Reload()
    {
        _plugins.Clear();
        EncodedMd5List = string.Empty;
        Md5ListLength = 0;
        Md5ListCrc = 0;

        string directory = Path.Combine(_host.ExecutableDirectory, "PlugClient");
        Directory.CreateDirectory(directory);
        int findNextCount = 0;
        bool isFirstResult = true;
        foreach (string file in _host.EnumerateDllFiles(directory))
        {
            if (!isFirstResult)
            {
                if (_host.IsTerminated)
                    break;

                // FindNext increments the count and may pump before the current result is stored.
                findNextCount = unchecked(findNextCount + 1);
                if (findNextCount % 100 == 0)
                    _host.ProcessMessages();
            }

            // TPlugClientInfo stores sFileName in a 255-byte Delphi ShortString.
            string shortFileName = ToShortString(
                file, ClientPlugShortStringPolicy.FileNameCapacityBytes, _legacyEncoding);
            _plugins.Add(new PlugClientInfo(shortFileName, ComputeMd5(shortFileName)));
            isFirstResult = false;
        }

        if (_plugins.Count == 0)
            return;

        string joined = string.Join(Environment.NewLine, _plugins.Select(p => p.Md5));
        byte[] raw = _legacyEncoding.GetBytes(joined);
        Md5ListLength = raw.Length;
        byte[] encoded = EDcode.EncodeString(raw);
        EncodedMd5List = _legacyEncoding.GetString(encoded);
        Md5ListCrc = CheckUnit.BufferCrc(encoded, encoded.Length);
    }

    private static string ComputeMd5(string fileName)
    {
        try
        {
            using var stream = new FileStream(fileName, FileMode.Open, FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete);
            return Convert.ToHexString(MD5.HashData(stream)).ToLowerInvariant();
        }
        catch (Exception exception) when (exception is IOException
            or UnauthorizedAccessException
            or ArgumentException
            or NotSupportedException
            or System.Security.SecurityException)
        {
            // The Delphi helper's MD5File finalizes an untouched context when opening fails.
            return Convert.ToHexString(MD5.HashData(ReadOnlySpan<byte>.Empty)).ToLowerInvariant();
        }
    }

    internal static string ToShortString(string? value, int maximumBytes, Encoding encoding)
        => ClientPlugShortStringPolicy.Fit(value, maximumBytes, encoding);
}

/// <summary>
/// Delphi ShortString assignment in the active Windows ANSI code page. Conversion
/// uses Win32 flags-zero best fit, caps the stored payload in bytes, and decodes
/// the retained bytes again; an incomplete trailing DBCS sequence becomes '?'.
/// </summary>
internal static class ClientPlugShortStringPolicy
{
    internal const int FileNameCapacityBytes = 255;

    internal static Encoding GetWindowsAnsiEncoding()
    {
        if (!OperatingSystem.IsWindows())
            return Encoding.Latin1;

        uint activeCodePage;
        try
        {
            activeCodePage = GetACP();
        }
        catch (Exception exception) when (exception is DllNotFoundException
            or EntryPointNotFoundException
            or BadImageFormatException)
        {
            return Encoding.Latin1;
        }

        return ResolveWindowsAnsiEncoding(activeCodePage);
    }

    internal static Encoding ResolveWindowsAnsiEncoding(uint activeCodePage)
    {
        if (activeCodePage <= int.MaxValue &&
            TryCreateAnsiEncoding(checked((int)activeCodePage), out Encoding encoding))
        {
            return encoding;
        }

        return Encoding.Latin1;
    }

    internal static bool TryCreateAnsiEncoding(int codePage, out Encoding encoding)
    {
        encoding = Encoding.Latin1;
        if (codePage is <= 0 or > ushort.MaxValue)
            return false;

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        try
        {
            encoding = Encoding.GetEncoding(
                codePage, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    internal static string Fit(string? value, int maximumBytes, Encoding encoding)
    {
        ArgumentNullException.ThrowIfNull(encoding);
        ArgumentOutOfRangeException.ThrowIfNegative(maximumBytes);

        string text = value ?? string.Empty;
        if (text.Length == 0 || maximumBytes == 0)
            return string.Empty;

        // _UStrToString first bounds the UTF-16 source to MaxLen code units.
        string source = text.Length <= maximumBytes ? text : text.Substring(0, maximumBytes);
        byte[] bytes;
        if (OperatingSystem.IsWindows() &&
            encoding.CodePage > 0 &&
            TryEncodeWindowsAnsi(source, encoding.CodePage, out byte[] nativeBytes))
        {
            bytes = nativeBytes;
        }
        else
        {
            bytes = encoding.GetBytes(source);
        }

        return encoding.GetString(bytes, 0, Math.Min(bytes.Length, maximumBytes));
    }

    private static bool TryEncodeWindowsAnsi(string source, int codePage, out byte[] bytes)
    {
        uint nativeCodePage = checked((uint)codePage);
        int required = WideCharToMultiByte(
            nativeCodePage, 0, source, source.Length, null, 0, IntPtr.Zero, IntPtr.Zero);
        if (required <= 0)
        {
            bytes = Array.Empty<byte>();
            return false;
        }

        byte[] buffer = new byte[required];
        int written = WideCharToMultiByte(
            nativeCodePage, 0, source, source.Length, buffer, buffer.Length, IntPtr.Zero, IntPtr.Zero);
        if (written != required)
        {
            bytes = Array.Empty<byte>();
            return false;
        }

        bytes = buffer;
        return true;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    [System.Runtime.InteropServices.DllImport(
        "kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode, ExactSpelling = true)]
    private static extern int WideCharToMultiByte(
        uint codePage,
        uint flags,
        string wideChars,
        int wideCharCount,
        [System.Runtime.InteropServices.Out] byte[]? multiBytes,
        int multiByteCount,
        IntPtr defaultChar,
        IntPtr usedDefaultChar);
}

/// <summary>WinForms port of uFrmClientPlugManager.pas.</summary>
public sealed class TFrmClientPlugManager : Form
{
    private readonly IClientPlugManagerHost _host;
    private readonly ClientPlugManifest _manifest;

    public ListBox ListBoxPlugin { get; }
    public Button ButtonRef { get; }
    public ClientPlugManifest Manifest => _manifest;

    public TFrmClientPlugManager(IClientPlugManagerHost host, ClientPlugManifest? manifest = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _manifest = manifest ?? new ClientPlugManifest(host);
        Name = "FrmClientPlugManager";
        Text = "客户端插件管理";
        BackColor = System.Drawing.SystemColors.Control;
        ForeColor = System.Drawing.SystemColors.WindowText;
        AutoScaleMode = AutoScaleMode.None;
        Font = new System.Drawing.Font(
            "Tahoma", 8.25f, System.Drawing.FontStyle.Regular, System.Drawing.GraphicsUnit.Point);
        ClientSize = new System.Drawing.Size(625, 243);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;

        ListBoxPlugin = new ListBox
        {
            Name = "ListBoxPlugin",
            Font = Font,
            Enabled = true,
            Visible = true,
            TabIndex = 0,
            IntegralHeight = false,
            ItemHeight = 13
        };
        ListBoxPlugin.SetBounds(9, 9, 518, 217);
        ButtonRef = new Button
        {
            Name = "ButtonRef",
            Font = Font,
            Text = "刷新(&R)",
            Enabled = true,
            Visible = true,
            TabIndex = 1
        };
        ButtonRef.SetBounds(534, 9, 81, 27);
        ButtonRef.Click += (_, _) => RefreshPlugins();
        Controls.Add(ListBoxPlugin);
        Controls.Add(ButtonRef);
    }

    public DialogResult Open()
    {
        PopulateList();
        return _host.ShowModal(this);
    }

    public void RefreshPlugins()
    {
        _manifest.Reload();
        PopulateList();
        _host.SendPlugClientList();
    }

    private void PopulateList()
    {
        ListBoxPlugin.BeginUpdate();
        try
        {
            ListBoxPlugin.Items.Clear();
            foreach (PlugClientInfo item in _manifest.Plugins)
                ListBoxPlugin.Items.Add(item.FileName);
        }
        finally
        {
            ListBoxPlugin.EndUpdate();
        }
    }
}
