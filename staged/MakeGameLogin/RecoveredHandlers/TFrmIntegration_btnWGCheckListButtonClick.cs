namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>The shared OpenDialog operations used by the original handler.</summary>
public interface IWgCheckListOpenDialog
{
    string Filter { get; set; }
    bool Execute();
    string FileName { get; }
}

/// <summary>The TRzButtonEdit.Text destination.</summary>
public interface IWgCheckListFileEdit
{
    string Text { get; set; }
}

/// <summary>Required host controls for the recovered event handler.</summary>
public interface ITFrmIntegrationWgCheckListHost
{
    IWgCheckListOpenDialog OpenDialog { get; }
    IWgCheckListFileEdit WgCheckListButton { get; }
}

/// <summary>
/// Translation of TFrmIntegration.btnWGCheckListButtonClick. The shared dialog filter is
/// assigned before Execute; on cancel, FileName is not read and the edit text is unchanged.
/// On acceptance, the selected path is assigned verbatim. Exceptions propagate in source order.
/// </summary>
public static class TFrmIntegration_btnWGCheckListButtonClick
{
    public const string TextFileFilter = "文本文件(*.txt)|*.txt";

    public static void Handle(object? sender, ITFrmIntegrationWgCheckListHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        IWgCheckListOpenDialog dialog = host.OpenDialog ??
            throw new InvalidOperationException("OpenDialog adapter is required.");

        dialog.Filter = TextFileFilter;
        if (dialog.Execute())
        {
            string fileName = dialog.FileName;
            IWgCheckListFileEdit target = host.WgCheckListButton ??
                throw new InvalidOperationException("WG checklist edit adapter is required.");
            target.Text = fileName;
        }
    }
}
