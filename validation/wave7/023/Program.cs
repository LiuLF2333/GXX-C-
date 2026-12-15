using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new RecordingHost { Checked = true };
UpdateGateLinkEnablePolicy.OnClick(host);
Assert(host.Events.SequenceEqual(new[] { "settings:True", "read-checked:True", "list:False" }),
    "checked=true must enable settings first, then read and disable the list");

host = new RecordingHost { Checked = false };
UpdateGateLinkEnablePolicy.OnClick(host);
Assert(host.Events.SequenceEqual(new[] { "settings:True", "read-checked:False", "list:True" }),
    "checked=false must enable settings first, then read and enable the list");

bool hostCheckedDuringWrite = false;
host = new RecordingHost { Checked = false, OnSetSettings = () => hostCheckedDuringWrite = true };
UpdateGateLinkEnablePolicy.OnClick(host);
Assert(hostCheckedDuringWrite && host.Events.SequenceEqual(new[] { "settings:True", "read-checked:False", "list:True" }),
    "checked state is read after the settings-button write, as in Delphi statement order");

host = new RecordingHost { OnSetSettings = () => throw new InvalidOperationException("settings") };
Expect<InvalidOperationException>(() => UpdateGateLinkEnablePolicy.OnClick(host), "first setter exception propagates");
Assert(host.Events.SequenceEqual(new[] { "settings:True" }), "first setter failure prevents checked read and second setter");

host = new RecordingHost { Checked = true, OnSetList = () => throw new InvalidOperationException("list") };
Expect<InvalidOperationException>(() => UpdateGateLinkEnablePolicy.OnClick(host), "list setter exception propagates");
Assert(host.Events.SequenceEqual(new[] { "settings:True", "read-checked:True", "list:False" }),
    "second setter exception occurs after both preceding operations");

Console.WriteLine("UpdateGateLinkEnablePolicy checks passed.");

static void Assert(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

static void Expect<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(message);
}

sealed class RecordingHost : IUpdateGateLinkEnableHost
{
    public bool Checked { get; set; }
    public Action? OnSetSettings { get; set; }
    public Action? OnSetList { get; set; }
    public List<string> Events { get; } = [];
    public void SetSettingsButtonEnabled(bool enabled) { Events.Add($"settings:{enabled}"); OnSetSettings?.Invoke(); }
    public bool GetAllowAllUpdateGateLinkChecked() { Events.Add($"read-checked:{Checked}"); return Checked; }
    public void SetUpdateGateListEnabled(bool enabled) { Events.Add($"list:{enabled}"); OnSetList?.Invoke(); }
}

