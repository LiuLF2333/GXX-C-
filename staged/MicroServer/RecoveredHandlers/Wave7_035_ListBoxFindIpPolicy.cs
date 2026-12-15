namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>The list-box operations used by Delphi TFrmSafeFilter.lstActiveKeyDown.</summary>
public interface IListBoxFindIpList
{
    int ItemsCount { get; }
    string GetItem(int index);
    void SetItemIndex(int index);
}

/// <summary>Explicit boundaries for VCL class checks, InputQuery, and Delphi CompareText.</summary>
public interface IListBoxFindIpHost
{
    bool SenderIsListBox(object? sender);
    IListBoxFindIpList AsListBox(object sender);
    bool InputQuery(string caption, string prompt, ref string value);
    int CompareText(string left, string right);
}

/// <summary>Behavior of the recovered Ctrl+F IP lookup key handler.</summary>
public static class ListBoxFindIpPolicy
{
    private const ushort CtrlShiftState = 1 << 2;
    private const ushort VirtualKeyF = 0x46;

    public static void OnKeyDown(
        object? sender,
        ref ushort key,
        ushort shift,
        IListBoxFindIpHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (!host.SenderIsListBox(sender))
            return;

        IListBoxFindIpList list = host.AsListBox(sender!);
        if ((shift & CtrlShiftState) == 0)
            return;
        if (key != VirtualKeyF)
            return;

        string value = string.Empty;
        if (!host.InputQuery("输入IP", "请输入要查找的IP地址", ref value))
            return;

        // Delphi evaluates the for-loop upper bound once before entering the loop.
        int count = list.ItemsCount;
        for (int index = 0; index < count; index++)
        {
            string item = list.GetItem(index);
            if (host.CompareText(value, item) != 0)
                continue;

            list.SetItemIndex(index);
            break;
        }
    }
}
