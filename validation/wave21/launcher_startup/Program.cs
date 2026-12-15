using System.Collections.Generic;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.Launcher;
using GameOfGeeM2.CSharp.Launcher.RecoveredSlices;

var events = new List<string>();
var life = new FakeLifetime(events);
var host = new FakeHost();
var codec = new FakeCodec();
var composition = new LauncherStartupComposition(life, () => { events.Add("host"); return host; }, () => { events.Add("codec"); return codec; }, formFactory: (h, c) => { if (!ReferenceEquals(h, host) || !ReferenceEquals(c, codec)) throw new Exception("factory dependencies mismatch"); events.Add("form"); return new Form(); });
if (composition.Run() != 0) throw new Exception("unexpected exit code");
string actual = string.Join(",", events);
if (actual != "initialize,host,codec,form,run") throw new Exception("startup order mismatch: " + actual);
Console.WriteLine("Launcher startup composition checks passed");

sealed class FakeLifetime(List<string> events) : ILauncherApplicationLifetime
{
    public void Initialize(string title) { if (title != "Client.exe 启动器") throw new Exception("title mismatch"); events.Add("initialize"); }
    public void Run(Form mainForm) { if (mainForm.IsDisposed) throw new Exception("disposed before run"); events.Add("run"); }
}
sealed class FakeHost : ILauncherHost
{
    public LauncherSettings LoadSettings(LauncherSettings defaults) => defaults;
    public void SaveSettings(LauncherSettings settings) { }
    public bool FileExists(string path) => false;
    public void StartClient(string executablePath, string workingDirectory, string encryptedRandomKey, string encryptedParameters) { }
}
sealed class FakeCodec : ILauncherPayloadCodec
{
    public (int Value, string DesKey) CreateRandomKey() => (1, "ABCD");
    public string EncodeRandomKey(int randomKey) => "";
    public string EncodeClientParameters(ReadOnlySpan<byte> record, string desKey) => "";
}
