using GameOfGeeM2.CSharp.MicroServer.RecoveredSlices;

var host = new RecordingHost();
SettingsEditedPolicy.OnAnySettingEdited(host);
Check(host.Values.SequenceEqual([true]), "event enables the settings button exactly once");

// There is no value-change comparison: repeated events continue to set true.
SettingsEditedPolicy.OnAnySettingEdited(host);
Check(host.Values.SequenceEqual([true, true]), "repeated event sets enabled true again");

var failure = new RecordingHost { Failure = new InvalidOperationException("setter") };
bool propagated = false;
try { SettingsEditedPolicy.OnAnySettingEdited(failure); }
catch (InvalidOperationException ex) { propagated = ex.Message == "setter"; }
Check(propagated && failure.Values.SequenceEqual([true]), "host exception propagates after attempted setter");

bool nullRejected = false;
try { SettingsEditedPolicy.OnAnySettingEdited(null!); }
catch (ArgumentNullException) { nullRejected = true; }
Check(nullRejected, "host dependency is explicit");

Console.WriteLine("SettingsEditedPolicy checks passed.");

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

sealed class RecordingHost : ISettingsEditedHost
{
    public List<bool> Values { get; } = [];
    public Exception? Failure { get; init; }
    public void SetSettingsButtonEnabled(bool enabled)
    {
        Values.Add(enabled);
        if (Failure is not null) throw Failure;
    }
}
