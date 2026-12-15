using GameOfGeeM2.CSharp.LoginGate;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Flags()
{
    Check(DepPolicy.TryGetProcessPolicyFlags(DepEnforcement.DEP_DISABLED, out uint disabled) && disabled == 0,
        "disabled process policy");
    Check(DepPolicy.TryGetProcessPolicyFlags(DepEnforcement.DEP_ENABLED, out uint enabled) && enabled == 3,
        "enabled process policy");
    Check(DepPolicy.TryGetProcessPolicyFlags(DepEnforcement.DEP_ENABLED_ATL7_COMPAT, out uint atl) && atl == 1,
        "ATL process policy");

    Check(DepPolicy.TryGetExecuteOptionFlags(DepEnforcement.DEP_DISABLED, out uint fallbackDisabled) && fallbackDisabled == 2,
        "disabled fallback");
    Check(DepPolicy.TryGetExecuteOptionFlags(DepEnforcement.DEP_ENABLED, out uint fallbackEnabled) && fallbackEnabled == 9,
        "enabled fallback");
    Check(DepPolicy.TryGetExecuteOptionFlags(DepEnforcement.DEP_ENABLED_ATL7_COMPAT, out uint fallbackAtl) && fallbackAtl == 13,
        "ATL fallback");
    Check(!DepPolicy.TryGetProcessPolicyFlags((DepEnforcement)99, out _) &&
          !DepPolicy.TryGetExecuteOptionFlags((DepEnforcement)99, out _), "invalid enum rejected");
}

static void CallSequence()
{
    var success = new FakeDepApi { PolicyResult = true, NtResult = 0 };
    Check(DepPolicy.SetCurrentProcessDEP(DepEnforcement.DEP_ENABLED_ATL7_COMPAT, success), "primary success");
    Check(success.PolicyCalls == 1 && success.PolicyFlags == 1 && success.NtCalls == 0,
        "primary success short circuits fallback");

    var fallback = new FakeDepApi { PolicyResult = false, NtResult = 0 };
    Check(DepPolicy.SetCurrentProcessDEP(DepEnforcement.DEP_ENABLED, fallback), "nt fallback success");
    Check(fallback.PolicyFlags == 3 && fallback.NtFlags == 9 && fallback.NtCalls == 1,
        "policy failure uses permanent fallback flags");

    var unavailable = new FakeDepApi { PolicyResult = null, NtResult = null };
    Check(!DepPolicy.SetCurrentProcessDEP(DepEnforcement.DEP_DISABLED, unavailable), "missing exports fail");
    Check(unavailable.PolicyCalls == 1 && unavailable.NtCalls == 1, "both paths tried");

    var failedNtStatus = new FakeDepApi { PolicyResult = false, NtResult = unchecked((int)0xC0000001) };
    Check(!DepPolicy.SetCurrentProcessDEP(DepEnforcement.DEP_DISABLED, failedNtStatus),
        "only exact S_OK succeeds for fallback");

    var throwing = new ThrowingDepApi();
    Check(!DepPolicy.SetCurrentProcessDEP(DepEnforcement.DEP_DISABLED, throwing),
        "native exceptions map to false");

    var invalid = new FakeDepApi { PolicyResult = true, NtResult = 0 };
    Check(!DepPolicy.SetCurrentProcessDEP((DepEnforcement)99, invalid), "invalid mode fails");
    Check(invalid.PolicyCalls == 0 && invalid.NtCalls == 0, "invalid mode makes no native calls");
}

Flags();
CallSequence();
Console.WriteLine("DEP policy compatibility checks passed.");

sealed class FakeDepApi : IProcessDepApi
{
    public bool? PolicyResult { get; init; }
    public int? NtResult { get; init; }
    public int PolicyCalls { get; private set; }
    public int NtCalls { get; private set; }
    public uint PolicyFlags { get; private set; }
    public uint NtFlags { get; private set; }

    public bool? SetProcessDepPolicy(uint flags)
    {
        PolicyCalls++;
        PolicyFlags = flags;
        return PolicyResult;
    }

    public int? SetCurrentProcessExecuteFlags(uint flags)
    {
        NtCalls++;
        NtFlags = flags;
        return NtResult;
    }
}

sealed class ThrowingDepApi : IProcessDepApi
{
    public bool? SetProcessDepPolicy(uint flags) => throw new EntryPointNotFoundException();
    public int? SetCurrentProcessExecuteFlags(uint flags) => throw new EntryPointNotFoundException();
}
