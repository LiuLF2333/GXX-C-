using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.SelGate;

sealed class Host : IPacketRuleConfigHost
{
    public PacketRuleSettings Settings { get; } = new();
    public bool ServiceStarted => false;
    public IList<IPacketRuleSession?> Sessions { get; } = new List<IPacketRuleSession?>();
    public IList<PacketRuleEntry> TemporaryBlockList { get; } = new List<PacketRuleEntry>();
    public IList<PacketRuleEntry> PermanentBlockList { get; } = new List<PacketRuleEntry>();
    public IList<IpAddressRange> BlockedIpRanges { get; } = new List<IpAddressRange>();
    public void SaveConfig(int section) { }
    public void SaveBlockIpList() { }
    public void SaveBlockIpAreaList() { }
    public void CloseConnectionsFromIp(int nativeIpAddress) { }
    public bool Confirm(string message, string caption) => true;
    public void ShowMessage(string message, string caption, MessageBoxIcon icon) { }
    public bool TryPrompt(string caption, string prompt, string initialValue, out string value) { value = initialValue; return false; }
}

sealed class DummyOwner : Form { }
sealed class Program
{
    static void Main()
    {
        using var owner = new DummyOwner();
        var host = new Host();
        bool packetCalled = false;
        IWin32Window? seenOwner = null;
        var adapter = new SelGateDialogHostAdapter(host,
            generalFactory: ownerArg => { seenOwner = ownerArg; var f = new Form(); f.Shown += (s, _) => ((Form)s!).Close(); return f; },
            packetFactory: _ => { packetCalled = true; var f = new Form(); f.Shown += (s, _) => ((Form)s!).Close(); return f; });
        adapter.ShowGeneralOptions(owner);
        adapter.ShowPacketRules(owner);
        if (!ReferenceEquals(seenOwner, owner)) throw new Exception("general owner not forwarded");
        if (!packetCalled) throw new Exception("packet dialog factory not called");
        var hooks = adapter.CreateRuntimeHooks();
        if (hooks.ShowGeneralOptions is null || hooks.ShowPacketRules is null) throw new Exception("dialog hooks missing");
        CheckGeneralOptionsUi();
        Console.WriteLine("SelGate dialog composition and DFM UI checks passed");
    }

    private static void CheckGeneralOptionsUi()
    {
        string path = Path.Combine(Path.GetTempPath(), "SelGate.GeneralOptions." + Guid.NewGuid().ToString("N") + ".ini");
        using var config = new TConfigMgr(new SelGateWindowsProfileIniFile(path));
        var type = typeof(TConfigMgr).Assembly.GetType("GameOfGeeM2.CSharp.SelGate.GeneralOptionsDialog", throwOnError: true)!;
        using var dialog = (Form)Activator.CreateInstance(type,
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
            binder: null, args: [config], culture: null)!;

        Check(dialog.ClientSize == new System.Drawing.Size(378, 146), "GeneralConfig DFM client size");
        Check(Find("GroupBox1").Bounds == new System.Drawing.Rectangle(8, 8, 205, 129), "gateway group geometry");
        Check(Find("EditTitle").Bounds == new System.Drawing.Rectangle(256, 10, 113, 20), "title edit geometry: " + Find("EditTitle").Bounds);
        Check(Find("TrackBarLogLevel").Bounds == new System.Drawing.Rectangle(219, 56, 157, 25), "log-level trackbar geometry: " + Find("TrackBarLogLevel").Bounds);
        Check(Find("btnSave").Bounds == new System.Drawing.Rectangle(296, 112, 74, 26), "save button geometry");

        var count = (NumericUpDown)Find("speGateCount");
        var index = (NumericUpDown)Find("speGateIdx");
        var address = (TextBox)Find("EditServerIPaddr");
        var port = (TextBox)Find("EditServerPort");
        var gatePort = (TextBox)Find("EditGatePort");
        var logLevel = (TrackBar)Find("TrackBarLogLevel");
        count.Value = 3;
        index.Value = 2;
        address.Text = "127.0.0.2";
        port.Text = "5100";
        gatePort.Text = "7201";
        logLevel.Value = 7;
        TGameGateList gate = config.GetGameGate(2);
        Check(config.GateCount == 3, "gateway count change updates configuration");
        Check(gate.ServerAddress == "127.0.0.2" && gate.ServerPort == 5100 && gate.GatePort == 7201,
            "selected gateway fields update the matching configuration row");
        Check(config.ShowLogLevel == 7, "trackbar updates log level");

        Control Find(string name) => dialog.Controls.Find(name, searchAllChildren: true).SingleOrDefault()
            ?? throw new InvalidOperationException("Missing GeneralConfig control " + name);
        static void Check(bool condition, string label)
        {
            if (!condition) throw new InvalidOperationException("FAILED: " + label);
        }
    }
}
