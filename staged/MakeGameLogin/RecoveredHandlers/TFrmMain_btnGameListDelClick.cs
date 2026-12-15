namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// The game-zone list/tree state owned by TFrmMain. RemoveGameZone must apply
/// the recovered recursive lookup, free and list-delete semantics for the
/// selected zone; RebuildGameTree recreates the visible tree from that list.
/// </summary>
public interface IGameListDeleteHost
{
    object? SelectedGameZone { get; set; }
    void RemoveGameZone(object zone);
    void RebuildGameTree();
    void SetGameListDeleteEnabled(bool enabled);
    void ShowMessage(string text, string caption, uint messageBoxType);
    void MarkResourcesChanged();
}

/// <summary>Recovered TFrmMain.btnGameListDelClick handler (VA 0x006136C4).</summary>
public static class TFrmMain_btnGameListDelClick
{
    public const string NoSelectionMessage = "请选择一个需要删除的游戏区！！！";
    public const string MessageCaption = "提示信息";
    public const uint MessageIconAsterisk = 0x40;

    public static void Execute(IGameListDeleteHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        object? selected = host.SelectedGameZone;
        if (selected is not null)
        {
            host.RemoveGameZone(selected);
            host.SelectedGameZone = null;
            host.RebuildGameTree();
            host.SetGameListDeleteEnabled(false);
            host.MarkResourcesChanged();
        }
        else
        {
            host.SetGameListDeleteEnabled(false);
            host.ShowMessage(NoSelectionMessage, MessageCaption, MessageIconAsterisk);
        }
    }
}
