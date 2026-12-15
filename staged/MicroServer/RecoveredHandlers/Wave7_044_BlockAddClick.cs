namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>
/// Operations used by the recovered permanent-block menu handler.  The VCL input
/// dialog, IPv4 checker, UI list, global address table, and persistence are runtime
/// boundaries and are therefore required callbacks rather than no-op replacements.
/// </summary>
public interface IWave7BlockAddClickHost
{
    bool PromptForAddress(string title, string prompt, string defaultText, out string address);
    bool IsValidIpv4(string address);
    void ShowAddressError(string message);
    void AddToPermanentListBox(string address);
    void LockGlobalAddressList();
    string CopyAddressForGlobalTable(string address);
    void AddAddressRecordIfMissing(string address);
    void UnlockGlobalAddressList();
    void SavePermanentBlockList();
}

/// <summary>
/// Behavioral port of TFrmSafeFilter.mniBlockAddClick.  The handler deliberately has
/// no finally around the explicit address-table lock: a failure after Lock skips the
/// later Unlock and persistence calls just as the source does.
/// </summary>
public static class Wave7_044_BlockAddClick
{
    public const string DialogTitle = "永久IP过滤";
    public const string DialogPrompt = "请输入一个新的IP地址: ";
    public const string DialogDefaultText = "如：202.103.100.20";
    public const string InvalidAddressMessage = "输入的IP地址错误";

    public static void Execute(object? sender, IWave7BlockAddClickHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        string editText = string.Empty;
        if (!host.PromptForAddress(DialogTitle, DialogPrompt, DialogDefaultText, out editText))
            return;

        if (!host.IsValidIpv4(editText))
        {
            host.ShowAddressError(InvalidAddressMessage);
            return;
        }

        // The UI append precedes locking the shared address table.
        host.AddToPermanentListBox(editText);
        host.LockGlobalAddressList();
        string copiedAddress = host.CopyAddressForGlobalTable(editText);
        host.AddAddressRecordIfMissing(copiedAddress);
        host.UnlockGlobalAddressList();
        host.SavePermanentBlockList();
    }
}
