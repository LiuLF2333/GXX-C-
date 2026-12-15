using System.Text;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

string delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LoginDlg.pas"), Encoding.UTF8);
Check(delphi.Contains("g_sMirDataDirectory := Trim(EditGamePath.Text)", StringComparison.Ordinal),
    "Delphi commits the path using SysUtils.Trim");

Check(Wave9_019_LoginDlgPathTrimPolicy.Trim(" \t\r\n\0C:\\Mir\0 \r\n") == "C:\\Mir",
    "Delphi removes edge control characters through U+0020");
Check(Wave9_019_LoginDlgPathTrimPolicy.Trim("\u00A0C:\\Mir\u00A0") == "\u00A0C:\\Mir\u00A0",
    "Delphi retains NBSP path characters");
Check(Wave9_019_LoginDlgPathTrimPolicy.Trim("\u2003C:\\Mir\u2003") == "\u2003C:\\Mir\u2003",
    "Delphi retains em-space path characters");
Check(Wave9_019_LoginDlgPathTrimPolicy.Trim(" \r\n") == string.Empty, "ASCII/control-only path becomes empty");
Check(Wave9_019_LoginDlgPathTrimPolicy.Trim("C:\\Mir") == "C:\\Mir", "ordinary path is unchanged");

var host = new TrimCheckHost();
var model = new ClientLoginDialogModel(host);
model.Load();
model.GamePathText = " \0\t\u00A0C:\\Mir\u2003\u001f ";
model.Confirm();
Check(host.MirDataDirectory == "\u00A0C:\\Mir\u2003",
    "production Confirm uses Delphi edge trimming and preserves Unicode edge spaces");
Check(host.MirDataDirectories[0] == "\u00A0C:\\Mir\u2003" &&
      host.Ini.Values[("Directory", "0")] == "\u00A0C:\\Mir\u2003",
    "production Confirm stores the trimmed path in the active directory entry");

Console.WriteLine("Wave9/019 LoginDlg path trim checks passed.");

public enum GuiClientVersion : byte { Cv176, Cv185, CvHero, CvCombo, CvSerial, CvOther }

sealed class TrimCheckIni : IClientConfigIni
{
    public Dictionary<(string Section, string Key), string> Values { get; } = new();
    public int ReadInteger(string section, string key, int defaultValue) => defaultValue;
    public bool ReadBoolean(string section, string key, bool defaultValue) => defaultValue;
    public string ReadString(string section, string key, string defaultValue) => Values.GetValueOrDefault((section, key), defaultValue);
    public IReadOnlyList<string> ReadSection(string section) => Array.Empty<string>();
    public void WriteInteger(string section, string key, int value) => Values[(section, key)] = value.ToString();
    public void WriteBoolean(string section, string key, bool value) => Values[(section, key)] = value.ToString();
    public void WriteString(string section, string key, string value) => Values[(section, key)] = value;
}

sealed class TrimCheckHost : IClientLoginHost
{
    public TrimCheckIni Ini { get; } = new();
    IClientConfigIni IClientLoginHost.Ini => Ini;
    public string MirDataDirectory { get; set; } = "C:\\Mir";
    public GuiClientVersion ClientVersion { get; set; }
    public bool D3DFormat { get; set; }
    public IList<string> MirDataDirectories { get; } = Enumerable.Repeat(string.Empty, 6).ToList();
    public IList<GuiFileNameEntry> FileNameList { get; } = new List<GuiFileNameEntry>();
    public bool DirectoryExists(string path) => true;
    public string? SelectClientDirectory(System.Windows.Forms.IWin32Window owner, string caption, string initialDirectory) => null;
}
