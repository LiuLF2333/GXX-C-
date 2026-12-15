using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

var h = new Host { Values = new(1,2,3,4,5,false,false,false,false,false), Opened = true };
Check(ActionSpeedDefaultsPolicy.RestoreDefaults(h), "confirmed restore succeeds");
Check(h.Values == new ActionSpeedValues(400,800,800,800,900,true,true,true,true,true), "defaults exact");
Check(h.Events.SequenceEqual(new[]{"confirm","opened:false","modified:true","values","refresh","opened:true"}), "source order");
var cancel = new Host { Confirm = false, Values = new(7,8,9,10,11,false,false,false,false,false), Opened = true };
Check(!ActionSpeedDefaultsPolicy.RestoreDefaults(cancel), "cancel aborts");
Check(cancel.Values == new ActionSpeedValues(7,8,9,10,11,false,false,false,false,false) && cancel.Events.SequenceEqual(new[]{"confirm"}), "cancel has no side effects");
Console.WriteLine("ActionSpeedDefaultsPolicy checks passed.");

static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }

sealed class Host : IActionSpeedDefaultsHost
{
    public bool Confirm { get; set; } = true;
    public bool ConfirmRestoreDefaults() { Events.Add("confirm"); return Confirm; }
    public bool Opened { get; set; }
    public bool Modified { get; set; }
    public ActionSpeedValues Values { get; set; }
    public List<string> Events { get; } = [];
    bool IActionSpeedDefaultsHost.Opened { get => Opened; set { Opened = value; Events.Add($"opened:{value.ToString().ToLowerInvariant()}"); } }
    bool IActionSpeedDefaultsHost.Modified { get => Modified; set { Modified = value; Events.Add($"modified:{value.ToString().ToLowerInvariant()}"); } }
    ActionSpeedValues IActionSpeedDefaultsHost.Values { get => Values; set { Values = value; Events.Add("values"); } }
    void IActionSpeedDefaultsHost.RefreshControls() => Events.Add("refresh");
}
