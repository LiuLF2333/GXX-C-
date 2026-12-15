namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter boundary for TFrmMain.OpenDialog.</summary>
public interface IEditBackgroundImageOpenDialog
{
    string Filter { get; set; }
    bool Execute();
    string FileName { get; }
}

/// <summary>Host adapter for the shared open dialog and EditBackgroundImage.Text property.</summary>
public interface IEditBackgroundImageButtonHost
{
    IEditBackgroundImageOpenDialog OpenDialog { get; }
    string EditBackgroundImageText { get; set; }
}

/// <summary>
/// Recovered behavior of TFrmMain.EditBackgroundImageButtonClick. The handler intentionally sets
/// the shared dialog's filter before executing it, reads FileName only after acceptance, and leaves
/// the edit untouched on cancel.
/// </summary>
public static class TFrmMain_EditBackgroundImageButtonClick
{
    public const string BitmapDialogFilter = "位图|*.bmp";

    /// <returns>true if the dialog accepted and the edit was assigned; false on cancel.</returns>
    public static bool Handle(IEditBackgroundImageButtonHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        IEditBackgroundImageOpenDialog dialog = host.OpenDialog ??
            throw new InvalidOperationException("OpenDialog adapter is required.");

        dialog.Filter = BitmapDialogFilter;
        if (!dialog.Execute()) return false;

        host.EditBackgroundImageText = dialog.FileName;
        return true;
    }
}
