namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Host view of TRobotManage.RobotHumanList and its robot objects.</summary>
public interface IRobotManagerRunHost
{
    int Count { get; }
    void Lock();
    void Unlock();
    bool IsInitialized { get; }
    bool HasRobotAt(int index);
    void RunRobotAt(int index);
    void MainOutMessage(string message);
}

/// <summary>Behavior of TRobotManage.Run, including its single outer exception handler.</summary>
public static class RobotManagerRunPolicy
{
    public const string ExceptionMessage = "[Exception] TRobotManage.Run";

    public static void Run(IRobotManagerRunHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!host.IsInitialized) return;

        host.Lock();
        try
        {
            try
            {
                // The Delphi for-loop evaluates its upper bound once before iteration.
                int count = host.Count;
                for (int index = 0; index < count; index++)
                {
                    if (!host.IsInitialized) break;
                    if (host.HasRobotAt(index)) host.RunRobotAt(index);
                }
            }
            catch (Exception ex)
            {
                host.MainOutMessage(ExceptionMessage);
                host.MainOutMessage(ex.Message);
            }
        }
        finally
        {
            host.Unlock();
        }
    }
}
