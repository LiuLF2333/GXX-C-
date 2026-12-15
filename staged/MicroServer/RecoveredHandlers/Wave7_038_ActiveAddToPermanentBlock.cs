namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required operations used by the Delphi permanent-block click handler.</summary>
public interface IWave7PermanentBlockHost
{
    int ReadActiveItemIndex();
    int ReadActiveCount();
    string ReadActiveIp(int index);
    bool ConfirmPermanentBlock(string message, string title);
    void AppendBlockList(string ip);
    void AddPermanentAddress(string ip);
    object? ReadActiveObject(int index);
    string ReadObjectIp(object? item);
    int CompareText(string left, string right);
    void Disconnect(object? item);
    void RefreshActiveList(object? sender);
    void PersistPermanentBlockList();
}

/// <summary>
/// Ports TFrmSafeFilter.mniActiveAddToBlockClick. The backing-list mutation,
/// permanent-address insertion, disconnect, refresh and persistence remain host calls.
/// </summary>
public static class Wave7_038_ActiveAddToPermanentBlock
{
    public const string ConfirmationMessage = "将此IP加入到永久过滤列表后，此IP建立的所有连接将被强行中断，是否继续？";
    public const string ConfirmationTitlePrefix = "确认信息 - ";

    public static void OnClick(object? sender, IWave7PermanentBlockHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        // Delphi reads ItemIndex separately in both guards and again for Items[].
        if (host.ReadActiveItemIndex() < 0)
            return;
        if (host.ReadActiveItemIndex() >= host.ReadActiveCount())
            return;

        string ip = host.ReadActiveIp(host.ReadActiveItemIndex());
        if (!host.ConfirmPermanentBlock(ConfirmationMessage, ConfirmationTitlePrefix + ip))
            return;

        host.AppendBlockList(ip);
        host.AddPermanentAddress(ip);

        object? item = host.ReadActiveObject(host.ReadActiveItemIndex());
        if (host.CompareText(host.ReadObjectIp(item), ip) == 0)
            host.Disconnect(item);

        host.RefreshActiveList(sender);
        host.PersistPermanentBlockList();
    }
}
