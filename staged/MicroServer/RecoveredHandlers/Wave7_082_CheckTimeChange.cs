namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>
/// The VCL spin edit supplies its parsed Integer Value; the source handler only
/// copies that value to the global CheckTime field.
/// </summary>
public interface IUpdateGateCheckTimeChangeHost
{
    int ReadSpinEditValue();
    void WriteGlobalCheckTime(int value);
}

/// <summary>Ports TfrmMain.seCheckTimeChange exactly: read Value, then assign g_CheckTime.</summary>
public static class Wave7_082_CheckTimeChangePolicy
{
    public static void OnChange(IUpdateGateCheckTimeChangeHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        int value = host.ReadSpinEditValue();
        host.WriteGlobalCheckTime(value);
    }
}
