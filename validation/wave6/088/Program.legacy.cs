using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var host = new RecordingHost();
SmsFailureScriptPolicy.Apply(taskHasNpc: false, functionNpcAvailable: true, host);
Check(host.Events.Count == 0, "without queued NPC the Delphi failure branch does not enter its effects");

SmsFailureScriptPolicy.Apply(taskHasNpc: true, functionNpcAvailable: false, host);
Check(host.Events.Count == 0, "nil FunctionNPC skips both reset and GotoLable");

SmsFailureScriptPolicy.Apply(taskHasNpc: true, functionNpcAvailable: true, host);
Check(host.Events.SequenceEqual(new[] { "reset", "goto:@MobileVerifyCodeSendFail:False" }),
    "present FunctionNPC resets script counter before non-forced failure label");

var throwingHost = new RecordingHost { ResetException = new InvalidOperationException("reset") };
try { SmsFailureScriptPolicy.Apply(true, true, throwingHost); }
catch (InvalidOperationException ex) when (ex.Message == "reset") { }
Check(throwingHost.Events.SequenceEqual(new[] { "reset" }), "reset failure propagates and prevents label call");

Console.WriteLine("SMS failure script policy checks passed.");

sealed class RecordingHost : ISmsFailureScriptHost
{
    public List<string> Events { get; } = [];
    public Exception? ResetException { get; init; }

    public void ResetScriptGotoCount()
    {
        Events.Add("reset");
        if (ResetException is not null) throw ResetException;
    }

    public void GotoLabel(string label, bool force) => Events.Add($"goto:{label}:{(force ? "True" : "False")}");
}
