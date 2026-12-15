namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>The VCL TListBox operations read by TFrmSafeFilter.mniActiveKickClick.</summary>
public interface IActiveKickList
{
    int ItemIndex { get; }
    int Count { get; }
    string? GetItem(int index);
    object? GetObject(int index);
}

/// <summary>Required form operations used by the recovered disconnect command.</summary>
public interface IActiveKickHost
{
    IActiveKickList ActiveList { get; }
    bool ConfirmDisconnect(string message, string caption);
    void DisconnectContext(object? context);
    void RefreshActiveList(object? sender);
}

/// <summary>Exact source-order behavior of TFrmSafeFilter.mniActiveKickClick.</summary>
public static class Wave7_040_ActiveKickClick
{
    public const string ConfirmationMessage = "是否确认将此连接断开？";
    public const string ConfirmationCaptionPrefix = "确认信息 - ";

    public static void Execute(IActiveKickHost host, object? sender)
    {
        ArgumentNullException.ThrowIfNull(host);
        IActiveKickList list = host.ActiveList;

        // Delphi evaluates ItemIndex, then Count, then ItemIndex again in the body.
        if (list.ItemIndex < 0 || list.ItemIndex >= list.Count)
            return;

        string? ip = list.GetItem(list.ItemIndex);
        string caption = string.Concat(ConfirmationCaptionPrefix, ip);
        if (!host.ConfirmDisconnect(ConfirmationMessage, caption))
            return;

        // The source reads ItemIndex a third time after the modal confirmation.
        host.DisconnectContext(list.GetObject(list.ItemIndex));
        host.RefreshActiveList(sender);
    }
}
