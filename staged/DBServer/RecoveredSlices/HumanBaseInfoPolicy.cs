namespace GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

/// <summary>Lock boundary for THumanDB.GetBaseInfo, whose exception path is intentionally silent.</summary>
public interface IHumanBaseInfoLock
{
    void Enter();
    void Exit();
}

/// <summary>Mutable outputs populated by THumanDB.DoGetBaseInfo.</summary>
public sealed class HumanBaseInfoOutputs
{
    public int Sex { get; set; }
    public int Job { get; set; }
    public int Level { get; set; }
    public int LastLogin { get; set; }
}

/// <summary>
/// Exact wrapper behavior from RoleDB.pas: initialize false, lock, invoke the backend;
/// exceptions are swallowed without diagnostics and do not roll back partially written outputs;
/// always unlock before returning.
/// </summary>
public static class HumanBaseInfoPolicy
{
    public static bool GetBaseInfo(
        string humanName,
        HumanBaseInfoOutputs outputs,
        IHumanBaseInfoLock owner,
        Func<string, HumanBaseInfoOutputs, bool> query)
    {
        ArgumentNullException.ThrowIfNull(humanName);
        ArgumentNullException.ThrowIfNull(outputs);
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(query);

        bool result = false;
        owner.Enter();
        try
        {
            try
            {
                result = query(humanName, outputs);
            }
            catch (Exception)
            {
                // Delphi GetBaseInfo deliberately has an empty exception handler.
            }
        }
        finally
        {
            owner.Exit();
        }
        return result;
    }
}
