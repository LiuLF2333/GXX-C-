using GameOfGeeM2.CSharp.ClientHge;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Check(DepUtils.TryGetProcessPolicyFlags(DepEnforcement.DEP_DISABLED, out uint disabled) && disabled == 0,
    "DEP_DISABLED policy flags");
Check(DepUtils.TryGetProcessPolicyFlags(DepEnforcement.DEP_ENABLED, out uint enabled) && enabled == 3,
    "DEP_ENABLED policy flags");
Check(DepUtils.TryGetProcessPolicyFlags(DepEnforcement.DEP_ENABLED_ATL7_COMPAT, out uint atl) && atl == 1,
    "DEP_ENABLED_ATL7_COMPAT policy flags");

Check(DepUtils.TryGetExecuteOptionFlags(DepEnforcement.DEP_DISABLED, out uint disabledFallback) && disabledFallback == 2,
    "DEP_DISABLED fallback flags");
Check(DepUtils.TryGetExecuteOptionFlags(DepEnforcement.DEP_ENABLED, out uint enabledFallback) && enabledFallback == 9,
    "DEP_ENABLED fallback flags");
Check(DepUtils.TryGetExecuteOptionFlags(DepEnforcement.DEP_ENABLED_ATL7_COMPAT, out uint atlFallback) && atlFallback == 13,
    "DEP_ENABLED_ATL7_COMPAT fallback flags");

Check(!DepUtils.TryGetProcessPolicyFlags((DepEnforcement)99, out uint invalidPolicy) && invalidPolicy == 0,
    "invalid primary mode is rejected");
Check(!DepUtils.TryGetExecuteOptionFlags((DepEnforcement)99, out uint invalidFallback) && invalidFallback == 0,
    "invalid fallback mode is rejected");

Console.WriteLine("Client-HGE DEP flag mapping checks passed.");
