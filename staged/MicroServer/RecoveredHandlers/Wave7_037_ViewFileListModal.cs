namespace GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

/// <summary>Factory for the on-demand TFrmFileList instance created with Owner=nil by Delphi.</summary>
public interface IFileListModalFactory
{
    IFileListModalForm CreateWithNilOwner();
}

public interface IFileListModalForm : IDisposable
{
    void ShowModal();
}

/// <summary>Exact behavior behind TFrmMain.miViewFileListClick/Method_7DC2F0.</summary>
public static class ViewFileListModalPolicy
{
    public static void Execute(IFileListModalFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);

        // The Delphi try/finally starts after construction, so a constructor failure
        // propagates without trying to free a non-existent form.
        IFileListModalForm form = factory.CreateWithNilOwner();
        try
        {
            form.ShowModal();
        }
        finally
        {
            form.Dispose();
        }
    }
}
