// Port of MakeGameLogin/ports/Main/TFrmMain.btnDelServerCaptionClick.pas.
// This recovered handler operates on the existing game-zone model and leaves
// object/tree ownership to the MakeGameLogin host adapter.

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

public sealed record DeleteServerGroupNode(string GroupCaption, string GameName);

public interface IDeleteServerGroupHost
{
    DeleteServerGroupNode? SelectedNode { get; set; }
    string GroupCaptionText { get; }
    bool DeleteButtonEnabled { get; set; }
    bool ResourcesChanged { get; set; }

    void ShowInformation(string message, string caption);
    void FocusGameListTree();
    void FocusGroupCaptionEditor();
    void RemoveGameZoneGroup(DeleteServerGroupNode group);
    void RebuildGameTree();
}

/// <summary>Recovered behavior for deleting an empty-caption game-zone group.</summary>
public static class TFrmMain_btnDelServerCaptionClick
{
    private const string MessageCaption = "提示信息";

    public static void Execute(IDeleteServerGroupHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        DeleteServerGroupNode? selected = host.SelectedNode;
        // A nil node or a node with a non-empty GameName represents no selected
        // group (the selection is absent or is a game/server leaf).
        if (selected is null || selected.GameName.Length != 0)
        {
            host.ShowInformation("请选择游戏分组！！！", MessageCaption);
            host.FocusGameListTree();
            return;
        }

        if (IsEmptyAfterDelphiTrim(host.GroupCaptionText))
        {
            host.ShowInformation("请输入正确的服务器分组名称！！！", MessageCaption);
            host.FocusGroupCaptionEditor();
            return;
        }

        // Keep the source order: remove from the backing list first, then clear
        // selection and disable the button, rebuild the tree, and finally mark
        // resources dirty.
        host.RemoveGameZoneGroup(selected);
        host.SelectedNode = null;
        host.DeleteButtonEnabled = false;
        host.RebuildGameTree();
        host.ResourcesChanged = true;
    }

    // SysUtils.Trim on the original Delphi Unicode string removes characters
    // whose code unit is <= U+0020. Match its emptiness test rather than .NET's
    // broader Unicode White_Space category (for example, NBSP is not trimmed).
    private static bool IsEmptyAfterDelphiTrim(string? value)
    {
        if (string.IsNullOrEmpty(value)) return true;
        foreach (char character in value)
            if (character > '\x20') return false;
        return true;
    }
}
