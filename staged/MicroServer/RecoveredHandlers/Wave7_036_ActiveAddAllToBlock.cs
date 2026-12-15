namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required operations behind the bulk permanent-block-list click handler.</summary>
public interface ISafeFilterActiveAddAllToBlockHost
{
    /// <summary>Prompts once with the Delphi message and empty caption; false cancels.</summary>
    bool ConfirmPermanentDisconnect(string message, string caption);
    int ActiveItemCount { get; }
    string GetActiveItemText(int index);
    object? GetActiveItemObject(int index);
    void AddBlockedItemText(string address);
    void AddPermanentBlockedAddress(string address);
    /// <summary>Reads PString(PByte(item)+$88)^. Null/malformed pointers retain host exception behavior.</summary>
    string GetContextAddressAtOffset(object? item, int byteOffset);
    /// <summary>Must use the host's Delphi CompareText-compatible locale/casing rules.</summary>
    int CompareText(string left, string right);
    void DisconnectContext(object? item);
    void RefreshActiveItems();
    void SavePermanentBlockedList();
}

/// <summary>Behavioral port of TFrmSafeFilter.mniActiveAddAllToBlockClick.</summary>
public static class Wave7_036_ActiveAddAllToBlock
{
    public const string ConfirmationMessage =
        "全部加入到永久过滤列表后，所有IP建立的所有连接将被强行中断，是否继续？";

    public static void Execute(ISafeFilterActiveAddAllToBlockHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (!host.ConfirmPermanentDisconnect(ConfirmationMessage, string.Empty))
            return;

        // Delphi evaluates Count - 1 once on entry to the for loop.
        int lastIndex = unchecked(host.ActiveItemCount - 1);
        for (int index = 0; index <= lastIndex; index++)
        {
            string address = host.GetActiveItemText(index);
            host.AddBlockedItemText(address);
            host.AddPermanentBlockedAddress(address);
            object? item = host.GetActiveItemObject(index);
            string contextAddress = host.GetContextAddressAtOffset(item, 0x88);
            if (host.CompareText(contextAddress, address) == 0)
                host.DisconnectContext(item);
        }

        host.RefreshActiveItems();
        host.SavePermanentBlockedList();
    }
}
