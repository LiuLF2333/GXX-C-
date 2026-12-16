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
    {
        if (!OperatingSystem.IsWindows()) return Encoding.Latin1;
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        // Delphi's unqualified ShortString uses the Windows system ANSI code page,
        // independently of a thread's CurrentCulture.
        return Encoding.GetEncoding(checked((int)GetACP()),
            EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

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
            if (!isFirstResult && _host.IsTerminated)
                break;
            // TPlugClientInfo stores sFileName in a 255-byte Delphi ShortString.
            string shortFileName = ToShortString(file, 255, _legacyEncoding);
            _plugins.Add(new PlugClientInfo(shortFileName, ComputeMd5(shortFileName)));
            // FindFirst does not increment nFileCount; only successful FindNext calls do.
            if (!isFirstResult && ++findNextCount % 100 == 0)
                _host.ProcessMessages();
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
        catch (IOException)
        {
            // The Delphi helper's MD5File finalizes an untouched context when opening fails.
            return Convert.ToHexString(MD5.HashData(ReadOnlySpan<byte>.Empty)).ToLowerInvariant();
        }
        catch (UnauthorizedAccessException)
        {
            return Convert.ToHexString(MD5.HashData(ReadOnlySpan<byte>.Empty)).ToLowerInvariant();
        }
    }

    private static string ToShortString(string value, int maximumBytes, Encoding encoding)
    {
        byte[] bytes = encoding.GetBytes(value);
        if (bytes.Length <= maximumBytes)
            return value;
        return encoding.GetString(bytes.AsSpan(0, maximumBytes));
    }
}

/// <summary>WinForms port of uFrmClientPlugManager.pas.</summary>
public sealed class TFrmClientPlugManager : Form
{
    private readonly IClientPlugManagerHost _host;
    private readonly ClientPlugManifest _manifest;

    public ListBox ListBoxPlugin { get; } = new();
    public Button ButtonRef { get; } = new();
    public ClientPlugManifest Manifest => _manifest;

    public TFrmClientPlugManager(IClientPlugManagerHost host, ClientPlugManifest? manifest = null)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _manifest = manifest ?? new ClientPlugManifest(host);
        Text = "客户端插件管理";
        ClientSize = new System.Drawing.Size(625, 243);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = false;
        MinimizeBox = false;

        ListBoxPlugin.SetBounds(9, 9, 518, 217);
        ListBoxPlugin.IntegralHeight = false;
        ButtonRef.SetBounds(534, 9, 81, 27);
        ButtonRef.Text = "刷新(&R)";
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
