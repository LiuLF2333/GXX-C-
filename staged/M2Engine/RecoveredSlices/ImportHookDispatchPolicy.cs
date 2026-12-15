namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Host operations used by Delphi EHookLIB.TryHookDllProcedureEx.</summary>
public interface IImportHookDispatchHost
{
    nint GetExportAddress(string exportModule, string procedureName);
    nint GetLoadedImportModule(string importModule);
    nint HookImportModule(
        nint importHandle,
        string exportModule,
        nint oldProcedure,
        nint newProcedure,
        string qualifiedProcedureName,
        bool canFail,
        bool ignoreException);
}

/// <summary>
/// Source-ordered wrapper semantics for the Delphi TryHookDllProcedureEx loop.
/// Native PE parsing and patching remain the responsibility of the host adapter.
/// </summary>
public static class ImportHookDispatchPolicy
{
    public static bool TryHookDllProcedure(
        IReadOnlyList<string> importModules,
        string exportModule,
        string procedureName,
        nint newProcedure,
        ref nint callProcedure,
        bool canFail,
        IImportHookDispatchHost host)
    {
        ArgumentNullException.ThrowIfNull(importModules);
        ArgumentNullException.ThrowIfNull(exportModule);
        ArgumentNullException.ThrowIfNull(procedureName);
        ArgumentNullException.ThrowIfNull(host);

        bool hooked = false;
        nint oldProcedure = host.GetExportAddress(exportModule, procedureName);
        for (int i = 0; i < importModules.Count; i++)
        {
            string importName = importModules[i];
            nint importHandle = host.GetLoadedImportModule(importName);
            if (importHandle == 0) continue;

            nint result = host.HookImportModule(
                importHandle,
                exportModule,
                oldProcedure,
                newProcedure,
                string.Concat(exportModule, ".", procedureName),
                canFail,
                ignoreException: false);
            // Delphi's Boolean `or` accumulates success while still visiting
            // every loaded import module in list order.
            hooked |= result != 0;
        }

        // Delphi assigns this only after all module attempts; if any host call
        // throws, the caller's existing CallProc value is left untouched.
        callProcedure = oldProcedure;
        return hooked;
    }
}
