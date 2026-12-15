namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host access to the shared open dialog and target button edit used by the recovered handler.
/// Implementations should expose the dialog's live Filter, Execute, and FileName semantics.
/// </summary>
public interface IGodBlessItemsButtonClickHost
{
    string OpenDialogFilter { get; set; }
    bool ExecuteOpenDialog();
    string OpenDialogFileName { get; }
    void SetGodBlessItemsButtonText(string value);
}

/// <summary>
/// Direct translation of TFrmIntegration.btnGodBlessItemsButtonClick.
/// It changes the shared dialog filter first, then opens it, and only copies FileName
/// into the button edit when the dialog returns true. Exceptions are not intercepted.
/// </summary>
public static class TFrmIntegration_btnGodBlessItemsButtonClick
{
    public const string TextFileFilter = "文本文件(*.txt)|*.txt";

    public static void Handle(IGodBlessItemsButtonClickHost host, object? sender = null)
    {
        ArgumentNullException.ThrowIfNull(host);
        _ = sender;

        host.OpenDialogFilter = TextFileFilter;
        if (host.ExecuteOpenDialog())
            host.SetGodBlessItemsButtonText(host.OpenDialogFileName);
    }
}
