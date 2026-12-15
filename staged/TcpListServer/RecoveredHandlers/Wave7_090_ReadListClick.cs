namespace GameOfGeeM2.CSharp.TcpListServer.RecoveredHandlers;

/// <summary>The data object stored in TfrmMain.F0454 exposes its Delphi reload entry.</summary>
public interface ITcpServerListReloadTarget
{
    void Method6BE5F8();
}

/// <summary>
/// Ports TfrmMain.btnReadListClick. The VCL Sender is unused; the handler obtains the
/// form's stored list-data object and invokes its reload entry once. This deliberately
/// does not turn a missing target into a no-op because the Delphi call dereferences F0454.
/// </summary>
public static class TcpServerListReadListClick
{
    public static void Invoke(object? sender, ITcpServerListReloadTarget listData)
    {
        _ = sender;
        listData.Method6BE5F8();
    }
}
