namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>
/// Ports TFrmMain.lstProtectFileIndexClick. The Delphi event has a single instruction-level
/// action: call the private instance helper Method_7F06E0 with the current form instance.
/// The helper's button-state implementation is supplied as an explicit host operation.
/// </summary>
public static class ProtectFileIndexClickPolicy
{
    public static void Handle(Action refreshProtectFileButtons)
    {
        ArgumentNullException.ThrowIfNull(refreshProtectFileButtons);
        refreshProtectFileButtons();
    }
}
