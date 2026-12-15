namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>
/// Runtime operations for TFrmSafeFilter.mniActiveAddAllToTempClick. The Delphi
/// handler depends on VCL list/object access and two engine functions; each remains
/// an explicit operation so ordering and partial state remain observable.
/// </summary>
public interface IActiveAddAllToTempHost
{
    bool Confirm(string message, string caption);
    int ActiveItemCount { get; }
    string GetActiveItemText(int index);
    void AddTemporaryListItem(string ip);
    void AppendTemporaryAddress(string ip);
    object? GetActiveItemObject(int index);
    string ReadContextIpField(object context);
    int CompareText(string left, string right);
    void DisconnectContext(object context);
    void RefreshActiveList(object? sender);
}

public static class ActiveAddAllToTempPolicy
{
    public const string ConfirmationMessage =
        "全部加入到过态过滤列表后，所有IP建立的所有连接将被强行中断，是否继续？";

    /// <summary>
    /// Confirms once, captures the active-list Count once, processes items in ascending
    /// index order, and refreshes once after a successful loop. Exceptions propagate;
    /// already appended rows/addresses and completed disconnects are not rolled back.
    /// </summary>
    public static void Handle(object? sender, IActiveAddAllToTempHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (!host.Confirm(ConfirmationMessage, string.Empty))
            return;

        int count = host.ActiveItemCount;
        for (int index = 0; index < count; index++)
        {
            string ip = host.GetActiveItemText(index);
            host.AddTemporaryListItem(ip);
            host.AppendTemporaryAddress(ip);

            object? context = host.GetActiveItemObject(index);
            string contextIp = host.ReadContextIpField(context!);
            if (host.CompareText(contextIp, ip) == 0)
                host.DisconnectContext(context!);
        }

        host.RefreshActiveList(sender);
    }
}
