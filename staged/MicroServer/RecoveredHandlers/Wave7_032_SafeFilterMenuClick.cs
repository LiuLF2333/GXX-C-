namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>The unit-level modal function called by the original menu handler.</summary>
public interface ISafeFilterModalInvoker
{
    /// <summary>Creates the SafeFilter form, shows it modally, frees it, and reports mrOk.</summary>
    bool InvokeSafeFilterModal();
}

/// <summary>
/// Exact behavior of TFrmMain.miSafeFilterClick: invoke the SafeFilter unit function
/// once and discard its Boolean result. Sender is intentionally not observed.
/// </summary>
public static class Wave7_032_SafeFilterMenuClick
{
    public static void OnClick(object? sender, ISafeFilterModalInvoker modalInvoker)
    {
        ArgumentNullException.ThrowIfNull(modalInvoker);
        _ = modalInvoker.InvokeSafeFilterModal();
    }
}
