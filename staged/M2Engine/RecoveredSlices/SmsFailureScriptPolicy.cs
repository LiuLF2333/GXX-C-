namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Script effects used by TAliyunSendSMSThread's failed-send branch.</summary>
public interface ISmsFailureScriptHost
{
    void ResetScriptGotoCount();
    void GotoLabel(string label, bool force);
}

/// <summary>
/// Preserves the two Delphi guards around the SMS-failure script effects: an NPC
/// task must have entered the failure branch, and the global FunctionNPC must exist.
/// </summary>
public static class SmsFailureScriptPolicy
{
    public const string FailureLabel = "@MobileVerifyCodeSendFail";

    public static void Apply(
        bool taskHasNpc,
        bool functionNpcAvailable,
        ISmsFailureScriptHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!taskHasNpc || !functionNpcAvailable)
            return;

        host.ResetScriptGotoCount();
        host.GotoLabel(FailureLabel, force: false);
    }
}
