using GameOfGeeM2.CSharp.MicroServer.RecoveredSlices;

// The recovered Delphi method has a single statement, `btnSettingOK.Enabled := True`,
// and the DFM hooks the same method to these 16 Change/Click events. Exercise every
// attachment through the current shared C# policy; no control value is consulted.
string[] attachedEvents = [
    "edtServerIPaddr.OnChange", "edtPassword.OnChange", "seUpdateServerPort.OnChange",
    "edtResourcesDir.OnChange", "edtLogDataIP.OnChange", "cbbLogDataFileType.OnChange",
    "cbbLogDataImageType.OnChange", "cbbLogDataIndexType.OnChange", "edtLogDataFilterFile.OnChange",
    "seUpdateGatePort.OnChange", "mmoUpdateGateList.OnChange", "chkHideNoRegUpdateGateLinkLog.OnClick",
    "edtMirClientPath.OnChange", "tbShowLogLevel.OnChange", "chkEnableProtectFile.OnClick",
    "chkProtectFileTriggerAttack.OnClick"
];
var host = new FormStateHost { Enabled = false, UnrelatedControlValue = "unchanged" };
foreach (string eventName in attachedEvents)
{
    host.LastEvent = eventName;
    SettingsEditedPolicy.OnAnySettingEdited(host);
    Check(host.Enabled, $"{eventName} sets btnSettingOK.Enabled true");
}
Check(host.SetterCalls == 16, "one SetEnabled call occurs for every DFM attachment");
Check(host.UnrelatedControlValue == "unchanged", "source method changes no setting value or dirty flag");
Check(host.EventOrder.SequenceEqual(attachedEvents), "event attachment order is preserved by the differential driver");

// The source does not test current Enabled state, so an already-enabled button is set again.
var alreadyEnabled = new FormStateHost { Enabled = true };
SettingsEditedPolicy.OnAnySettingEdited(alreadyEnabled);
Check(alreadyEnabled.SetterCalls == 1 && alreadyEnabled.Enabled, "no equality check suppresses a repeated setter call");

var throwing = new FormStateHost { Failure = new InvalidOperationException("SetEnabled failed") };
bool propagated = false;
try { SettingsEditedPolicy.OnAnySettingEdited(throwing); }
catch (InvalidOperationException ex) when (ex.Message == "SetEnabled failed") { propagated = true; }
Check(propagated && throwing.SetterCalls == 1, "host setter exception propagates after one attempted mutation");
Console.WriteLine("TFrmMain.edtServerIPaddrChange differential checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FormStateHost : ISettingsEditedHost
{
    public bool Enabled { get; set; }
    public string UnrelatedControlValue { get; set; } = string.Empty;
    public Exception? Failure { get; init; }
    public string? LastEvent { get; set; }
    public int SetterCalls { get; private set; }
    public List<string?> EventOrder { get; } = [];
    public void SetSettingsButtonEnabled(bool enabled)
    {
        SetterCalls++;
        EventOrder.Add(LastEvent);
        Enabled = enabled;
        if (Failure is not null) throw Failure;
    }
}
