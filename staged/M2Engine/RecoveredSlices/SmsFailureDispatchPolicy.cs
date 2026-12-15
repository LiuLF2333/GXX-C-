namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Runtime operations reached by the Delphi SMS request-failure branch.</summary>
public interface ISmsFailureDispatchHost
{
    void Log(string message);
    void ResetScriptGotoCount(object player);
    void RunSendFailureScript(object player, string label);
}

/// <summary>
/// Preserves the two independent Delphi guards in DoExecuteLoop: an NPC task
/// enables diagnostics, while the global function-NPC enables script dispatch.
/// </summary>
public static class SmsFailureDispatchPolicy
{
    public const string FailureLabel = "@MobileVerifyCodeSendFail";

    public static void Dispatch(
        bool taskNpcExists,
        bool functionNpcExists,
        object player,
        string failureDetails,
        string requestTrace,
        ISmsFailureDispatchHost host)
    {
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(failureDetails);
        ArgumentNullException.ThrowIfNull(requestTrace);
        ArgumentNullException.ThrowIfNull(host);

        if (!taskNpcExists) return;

        host.Log(failureDetails);
        host.Log(requestTrace);

        if (!functionNpcExists) return;

        host.ResetScriptGotoCount(player);
        host.RunSendFailureScript(player, FailureLabel);
    }
}
