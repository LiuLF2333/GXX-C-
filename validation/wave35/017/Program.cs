using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using System.Reflection;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.M2Engine.Forms;

string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmClientPlugManager.pas"));
string share = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Share.pas"));
Assert(pas.Contains("ExtractFilePath(Application.ExeName) + 'PlugClient'", StringComparison.Ordinal), "Delphi uses the executable directory as the scan root");
Assert(pas.Contains("RivestFile(PlugClientInfo.sFileName)", StringComparison.Ordinal), "Delphi hashes each stored filename");
Assert(share.Contains("sFileName: string[255]", StringComparison.Ordinal) &&
       share.Contains("sMD5: string[32]", StringComparison.Ordinal), "Delphi plugin record uses packed short-string fields");

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
CultureInfo previousCulture = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ja-JP");
    MethodInfo getAcp = typeof(ClientPlugManifest).GetMethod("GetWindowsAnsiEncoding", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("ANSI encoding helper missing");
    Encoding defaultEncoding = (Encoding)(getAcp.Invoke(null, null)
        ?? throw new InvalidOperationException("ANSI encoding helper returned null"));
    int expectedCodePage = OperatingSystem.IsWindows()
        ? checked((int)GetACP())
        : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
    Assert(defaultEncoding.CodePage == expectedCodePage, "default ShortString encoding follows the system ACP rather than CurrentCulture");
}
finally { CultureInfo.CurrentCulture = previousCulture; }

var root = Path.Combine(Path.GetTempPath(), "client-plug-port-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(Path.Combine(root, "PlugClient"));
try
{
    byte[] a = [0, 1, 2, 253, 254, 255];
    byte[] b = Encoding.UTF8.GetBytes("plugin two\n汉字");
    File.WriteAllBytes(Path.Combine(root, "PlugClient", "a.dll"), a);
    File.WriteAllBytes(Path.Combine(root, "PlugClient", "b.dll"), b);
    File.WriteAllText(Path.Combine(root, "PlugClient", "ignored.txt"), "ignore");

    var host = new TestHost(root);
    var manifest = new ClientPlugManifest(host, Encoding.UTF8);
    manifest.Reload();
    Assert(manifest.Plugins.Count == 2, "DLL enumeration");
    Assert(manifest.Plugins[0].Md5 == Convert.ToHexString(MD5.HashData(File.ReadAllBytes(manifest.Plugins[0].FileName))).ToLowerInvariant(), "MD5 lowercase");
    string joined = string.Join(Environment.NewLine, manifest.Plugins.Select(p => p.Md5));
    Assert(manifest.Md5ListLength == Encoding.UTF8.GetByteCount(joined), "raw length");
    byte[] encoded = Encoding.UTF8.GetBytes(manifest.EncodedMd5List);
    Assert(EDcode.DecodeString(encoded).SequenceEqual(Encoding.UTF8.GetBytes(joined)), "six-bit manifest encoding");
    Assert(manifest.Md5ListCrc == CheckUnit.BufferCrc(encoded, encoded.Length), "encoded CRC");
    Assert(host.ProcessCount == 0, "message pump below 100 FindNext calls");

    RunOnSta(() =>
    {
        var uiHost = new TestHost(root);
        var uiManifest = new ClientPlugManifest(uiHost, Encoding.UTF8);
        uiManifest.Reload();
        using var form = new TFrmClientPlugManager(uiHost, uiManifest);
        Assert(form.Text == "客户端插件管理" && form.ClientSize.Width == 625 && form.ClientSize.Height == 243, "DFM form defaults");
        Assert(form.ListBoxPlugin.Items.Count == 0, "form list starts empty until Open");
        uiHost.OnModal = shown => Assert(shown.ListBoxPlugin.Items.Count == 2, "Open populates current snapshot before modal display");
        form.Open();
        form.RefreshPlugins();
        Assert(uiHost.SendCount == 1 && uiHost.ItemsWhenSent == 2, "refresh notifies engine after rebuilding manifest");
    });

    var emptyRoot = Path.Combine(root, "empty");
    Directory.CreateDirectory(Path.Combine(emptyRoot, "PlugClient"));
    var empty = new ClientPlugManifest(new TestHost(emptyRoot), Encoding.UTF8);
    empty.Reload();
    Assert(empty.Plugins.Count == 0 && empty.EncodedMd5List == "" && empty.Md5ListLength == 0 && empty.Md5ListCrc == 0, "empty manifest resets state");
    Console.WriteLine("Client plug manager compatibility checks passed.");
}
finally
{
    Directory.Delete(root, recursive: true);
}

static void RunOnSta(Action action)
{
    Exception? error = null;
    var thread = new Thread(() => { try { action(); } catch (Exception ex) { error = ex; } });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    if (error is not null) throw error;
}

static void Assert(bool value, string message)
{
    if (!value) throw new InvalidOperationException("Failed: " + message);
}

[System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();

sealed class TestHost(string root) : IClientPlugManagerHost
{
    public string ExecutableDirectory => root;
    public bool IsTerminated => false;
    public int ProcessCount { get; private set; }
    public int SendCount { get; private set; }
    public int ItemsWhenSent { get; private set; }
    public Action<TFrmClientPlugManager>? OnModal { get; set; }
    public IEnumerable<string> EnumerateDllFiles(string directory) => Directory.EnumerateFiles(directory).Where(p => p.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)).Order(StringComparer.Ordinal);
    public void ProcessMessages() => ProcessCount++;
    public void SendPlugClientList() { SendCount++; }
    public DialogResult ShowModal(Form form)
    {
        var manager = (TFrmClientPlugManager)form;
        OnModal?.Invoke(manager);
        ItemsWhenSent = manager.ListBoxPlugin.Items.Count;
        return DialogResult.Cancel;
    }
}
