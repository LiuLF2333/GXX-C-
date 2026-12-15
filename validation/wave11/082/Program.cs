using System.ComponentModel;
using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

ApplicationConfiguration.Initialize();

var services = new FakeServices();
using var form = new SafeFilterForm(services);
var blockedIps = Get<ListBox>(form, "_blockedIps");
var blockedMacs = Get<ListBox>(form, "_blockedMacs");
var temporaryIps = Get<ListBox>(form, "_temporaryIps");
var temporaryMacs = Get<ListBox>(form, "_temporaryMacs");
var sayControl = Get<CheckBox>(form, "_sayControl");
sayControl.Checked = true;
Require(services.SayControlWrites.SequenceEqual([true]), "say-control checkbox updates live service immediately");

services.BlockedIps.Add("192.0.2.1");
blockedIps.Items.Add("192.0.2.1");
blockedIps.SelectedIndex = 0;
Invoke(form, "MoveSelectedIp", blockedIps, true);
Require(services.BlockedIpSaveCount == 1, "moving selected permanent IP saves the blocked-IP file");
Require(services.BlockedIps.Count == 0 && services.TemporaryIps.SequenceEqual(["192.0.2.1"]),
    "moving selected permanent IP updates both service lists");
Require(temporaryIps.Items.Cast<string>().SequenceEqual(["192.0.2.1"]),
    "moving selected permanent IP updates the destination list box");

services.BlockedMacs.AddRange(["AA-BB-CC", "11-22-33"]);
blockedMacs.Items.AddRange(["AA-BB-CC", "11-22-33"]);
blockedMacs.SelectedIndex = 1;
Invoke(form, "MoveSelectedMac", blockedMacs, true);
Require(services.BlockedMacSaveCount == 1, "moving selected permanent MAC saves the blocked-MAC file");
Require(services.BlockedMacs.SequenceEqual(["11-22-33"]) && services.TemporaryMacs.SequenceEqual(["AA-BB-CC"]),
    "moving selected permanent MAC updates both service lists");

blockedMacs.Items.Clear();
services.BlockedMacs.Clear();
services.BlockedMacs.AddRange(["00-00-00", "FF-FF-FF"]);
blockedMacs.Items.AddRange(["00-00-00", "FF-FF-FF"]);
Invoke(form, "MoveAllMacs", blockedMacs, true);
Require(services.BlockedMacSaveCount == 2, "moving all permanent MACs saves the blocked-MAC file");
Require(services.BlockedMacs.Count == 0 && services.TemporaryMacs.SequenceEqual(["AA-BB-CC", "00-00-00", "FF-FF-FF"]),
    "moving all permanent MACs updates both service lists");
Require(blockedMacs.Items.Count == 0 && temporaryMacs.Items.Count == 3,
    "moving all permanent MACs updates both list boxes");

VerifyPopupState(blockedIps, hasItems: false, hasSelection: false, "empty IP list");
blockedIps.Items.Add("198.51.100.4");
VerifyPopupState(blockedIps, hasItems: true, hasSelection: false, "unselected IP list");
blockedIps.SelectedIndex = 0;
VerifyPopupState(blockedIps, hasItems: true, hasSelection: true, "selected IP list");

VerifyPopupState(blockedMacs, hasItems: false, hasSelection: false, "empty MAC list");
blockedMacs.Items.Add("22-22-22");
VerifyPopupState(blockedMacs, hasItems: true, hasSelection: false, "unselected MAC list");
blockedMacs.SelectedIndex = 0;
VerifyPopupState(blockedMacs, hasItems: true, hasSelection: true, "selected MAC list");

Console.WriteLine("Wave11/082 SafeFilter persistence and popup checks passed.");

static void VerifyPopupState(ListBox list, bool hasItems, bool hasSelection, string label)
{
    var menu = list.ContextMenuStrip ?? throw new InvalidOperationException($"{label}: context menu missing");
    MethodInfo onOpening = typeof(ToolStripDropDown).GetMethod("OnOpening",
        BindingFlags.Instance | BindingFlags.NonPublic, null, [typeof(CancelEventArgs)], null)
        ?? throw new InvalidOperationException("Context menu opening dispatcher missing");
    onOpening.Invoke(menu, [new CancelEventArgs()]);

    Require(menu.Items[0].Enabled && menu.Items[2].Enabled, $"{label}: refresh and add remain enabled");
    Require(menu.Items[1].Enabled == hasItems, $"{label}: sort follows item count");
    Require(menu.Items[3].Enabled == hasSelection, $"{label}: delete requires a selection");
    Require(menu.Items[4].Enabled == hasItems, $"{label}: clear follows item count");
    Require(menu.Items[5].Enabled == hasSelection, $"{label}: move-selected requires a selection");
    Require(menu.Items[6].Enabled == hasItems, $"{label}: move-all follows item count");
}

static T Get<T>(SafeFilterForm form, string name) where T : class =>
    (T)(typeof(SafeFilterForm).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(form)
        ?? throw new InvalidOperationException($"missing field {name}"));

static void Invoke(SafeFilterForm form, string method, params object[] args) =>
    typeof(SafeFilterForm).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(form, args);

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeServices : ISafeFilterServices
{
    public List<string> TemporaryIps { get; } = [];
    public List<string> BlockedIps { get; } = [];
    public List<string> TemporaryMacs { get; } = [];
    public List<string> BlockedMacs { get; } = [];
    public int BlockedIpSaveCount { get; private set; }
    public int BlockedMacSaveCount { get; private set; }
    public List<bool> SayControlWrites { get; } = [];

    public void SetSayMessageControl(bool enabled) => SayControlWrites.Add(enabled);
    public SafeFilterState LoadState() => new();
    public void SaveState(SafeFilterState state) { }
    public IReadOnlyList<IOnlineClient> GetOnlineClients() => [];
    public IReadOnlyList<string> GetTemporaryIps() => TemporaryIps.ToArray();
    public IReadOnlyList<string> GetBlockedIps() => BlockedIps.ToArray();
    public IReadOnlyList<string> GetTemporaryMacs() => TemporaryMacs.ToArray();
    public IReadOnlyList<string> GetBlockedMacs() => BlockedMacs.ToArray();
    public void AddTemporaryIp(string address) => TemporaryIps.Add(address);
    public void RemoveTemporaryIp(string address) => TemporaryIps.Remove(address);
    public void ClearTemporaryIps() => TemporaryIps.Clear();
    public void AddBlockedIp(string address) => BlockedIps.Add(address);
    public void RemoveBlockedIp(string address) => BlockedIps.Remove(address);
    public void ClearBlockedIps() => BlockedIps.Clear();
    public void SaveBlockedIps() => BlockedIpSaveCount++;
    public void AddTemporaryMac(string address) => TemporaryMacs.Add(address);
    public void RemoveTemporaryMac(string address) => TemporaryMacs.Remove(address);
    public void ClearTemporaryMacs() => TemporaryMacs.Clear();
    public void AddBlockedMac(string address) => BlockedMacs.Add(address);
    public void RemoveBlockedMac(string address) => BlockedMacs.Remove(address);
    public void ClearBlockedMacs() => BlockedMacs.Clear();
    public void SaveBlockedMacs() => BlockedMacSaveCount++;
    public void AddIpRange(IpRange range) { }
    public void RemoveIpRange(IpRange range) { }
    public void SaveIpRanges() { }
}
