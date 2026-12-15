namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>
/// Required host boundary for TFrmSafeFilter.mniActiveAddToTempClick. Property
/// getters intentionally remain separate because Delphi re-reads ItemIndex at
/// each source expression, including after the confirmation and list mutations.
/// </summary>
public interface IActiveAddToTempHost
{
    int ActiveItemIndex { get; }
    int ActiveItemCount { get; }
    string GetActiveItemText(int index);
    object? GetActiveItemObject(int index);

    /// <summary>Implements Application.MessageBox(PChar(text), PChar(caption), flags).</summary>
    int ShowPCharMessageBox(string text, string caption, int flags);

    void AddTemporaryListItem(string ip);
    void AddGlobalTemporaryAddress(string ip);

    /// <summary>Reads PString(PByte(item) + offset)^; nil/invalid pointers may throw.</summary>
    string ReadContextString(object? item, int offset);

    /// <summary>Equivalent to SysUtils.CompareText(left, right).</summary>
    int CompareText(string left, string right);

    void DisconnectContext(object? item);
    void RefreshActiveList(object? sender);
}

/// <summary>Behavioral port of one recovered TFrmSafeFilter event handler.</summary>
public static class ActiveAddToTempPolicy
{
    public const string ConfirmationText = "将此IP加入到过态过滤列表后，此IP建立的所有连接将被强行中断，是否继续？";
    public const string ConfirmationCaptionPrefix = "确认信息 - ";
    public const int MessageBoxFlags = 0x21; // MB_OKCANCEL | MB_ICONQUESTION
    public const int IdOk = 1;
    public const int ContextIpOffset = 0x88;

    public static void Handle(object? sender, IActiveAddToTempHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // The Pascal expression short-circuits: for a negative first read, it
        // never reads ItemIndex again or queries Items.Count.
        if (host.ActiveItemIndex < 0 || host.ActiveItemIndex >= host.ActiveItemCount)
            return;

        // Re-read the property exactly as the original assignment does.
        string ip = host.GetActiveItemText(host.ActiveItemIndex);
        string caption = string.Concat(ConfirmationCaptionPrefix, ip);
        if (host.ShowPCharMessageBox(ConfirmationText, caption, MessageBoxFlags) != IdOk)
            return;

        host.AddTemporaryListItem(ip);
        host.AddGlobalTemporaryAddress(ip);

        // The selected object is fetched after both additions, from a fresh
        // ItemIndex read; selection changes in a callback therefore remain visible.
        object? item = host.GetActiveItemObject(host.ActiveItemIndex);
        string contextIp = host.ReadContextString(item, ContextIpOffset);
        if (host.CompareText(contextIp, ip) == 0)
            host.DisconnectContext(item);

        host.RefreshActiveList(sender);
    }
}
