using System;
using System.Collections.Generic;
using System.Linq;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;

var ini = new FakeIni();
ini.Values[("Setup", "ClientVersion")] = "3";
ini.Values[("Setup", "D3DFormat")] = "true";
ini.Values[("Directory", "0")] = "old-176";
ini.Values[("Directory", "3")] = "serial-dir";
ini.Values[("FileNames", "0")] = "main.wil";
ini.Values[("FileNames", "1")] = "";
var host = new FakeHost(ini);
var model = new ClientLoginDialogModel(host);
model.Load();
Check(model.ModalResult == ClientLoginResult.No && model.RadioIndex == 3, "load defaults/result/version");
Check(model.GamePathText == "serial-dir" && model.D3DChecked && host.D3DFormat, "load settings");
Check(model.SelectVersion(0) && model.GamePathText == "old-176", "version restores its directory");
Check(!model.SelectVersion(6) && model.RadioIndex == 0, "reject stale radio item outside enum");
model.SetD3DFormat(false);
model.GamePathText = "  chosen-dir  ";
model.Confirm();
Check(model.ModalResult == ClientLoginResult.Yes && model.IsClosed, "confirm modal result");
Check(host.MirDataDirectory == "chosen-dir" && host.MirDataDirectories[0] == "chosen-dir", "confirm trims and stores active path");
Check(ini.Values[("Setup", "ClientVersion")] == "0" && ini.Values[("Setup", "D3DFormat")] == "false", "setup keys");
Check(ini.Values[("Directory", "0")] == "chosen-dir" && ini.Values[("Directory", "5")] == "D:\\热血传奇\\", "all directory entries written using loaded defaults");
Check(host.FileNameList.SequenceEqual(new[] { new GuiFileNameEntry("main.wil", 0) }), "file names appended with source section index");

var cancelIni = new FakeIni();
var cancelHost = new FakeHost(cancelIni) { MirDataDirectory = "D:\\Mir" };
cancelHost.MirDataDirectories[3] = "D:\\Mir";
cancelHost.PickerResult = null;
var cancelModel = new ClientLoginDialogModel(cancelHost);
cancelModel.Load();
cancelModel.Browse(new FakeOwner());
Check(cancelModel.IsClosed && cancelModel.ModalResult == ClientLoginResult.No, "browse cancel closes with mrNo");
Check(cancelHost.PickerCaption == "请选择传奇客户端“Legend of mir2”目录" && cancelHost.PickerInitial == "D:\\Mir", "picker caption/initial path");

var layoutHost = new FakeHost(new FakeIni());
using var form = new ClientLoginDialog(layoutHost);
Check(form.ClientSize.Width == 508 && form.ClientSize.Height == 152, "DFM fixed size");
Check(form.VersionButtons.Count == 7 && form.VersionButtons.Take(6).All(x => x.Enabled) && !form.VersionButtons[6].Enabled, "version radio items");
Console.WriteLine("Login dialog compatibility checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException("Failed: " + name);
}

sealed class FakeOwner : System.Windows.Forms.IWin32Window { public nint Handle => 0; }

sealed class FakeIni : IClientConfigIni
{
    public readonly Dictionary<(string Section, string Key), string> Values = new();
    public int ReadInteger(string section, string key, int defaultValue) =>
        Values.TryGetValue((section, key), out var value) && int.TryParse(value, out int parsed) ? parsed : defaultValue;
    public bool ReadBoolean(string section, string key, bool defaultValue) =>
        Values.TryGetValue((section, key), out var value) && bool.TryParse(value, out bool parsed) ? parsed : defaultValue;
    public string ReadString(string section, string key, string defaultValue) => Values.GetValueOrDefault((section, key), defaultValue);
    public IReadOnlyList<string> ReadSection(string section) => Values.Keys.Where(x => x.Section == section).Select(x => x.Key).ToArray();
    public void WriteInteger(string section, string key, int value) => Values[(section, key)] = value.ToString();
    public void WriteBoolean(string section, string key, bool value) => Values[(section, key)] = value ? "true" : "false";
    public void WriteString(string section, string key, string value) => Values[(section, key)] = value;
}

sealed class FakeHost : IClientLoginHost
{
    public FakeHost(FakeIni ini) => Ini = ini;
    public IClientConfigIni Ini { get; }
    public string MirDataDirectory { get; set; } = "D:\\热血传奇\\";
    public GuiClientVersion ClientVersion { get; set; } = GuiClientVersion.CvSerial;
    public bool D3DFormat { get; set; }
    public IList<string> MirDataDirectories { get; } = Enumerable.Repeat("", 6).ToList();
    public IList<GuiFileNameEntry> FileNameList { get; } = new List<GuiFileNameEntry>();
    public string? PickerResult { get; set; } = "picked";
    public string? PickerCaption { get; private set; }
    public string? PickerInitial { get; private set; }
    public bool DirectoryExists(string path) => path.Length != 0;
    public string? SelectClientDirectory(System.Windows.Forms.IWin32Window owner, string caption, string initialDirectory)
    {
        PickerCaption = caption;
        PickerInitial = initialDirectory;
        return PickerResult;
    }
}
