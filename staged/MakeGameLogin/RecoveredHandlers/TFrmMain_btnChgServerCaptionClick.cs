namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Editable view of the selected native PGameZone node.</summary>
public interface IEditableServerGroupNodeAdapter : IServerGroupNodeAdapter
{
    string GameName { get; }
    string GroupCaption { get; set; }
}

/// <summary>Control and global-state boundary used by the change-caption handler.</summary>
public interface IChangeServerCaptionFormAdapter
{
    IEditableServerGroupNodeAdapter? SelectedZone { get; }
    string GroupCaptionText { get; }
    bool ExpandChecked { get; }
    void ShowMessage(string text, string caption, uint iconFlags);
    void FocusGameTree();
    void FocusGroupCaption();
    void SetChangeCaptionButtonEnabled(bool enabled);
    void RebuildGameTree();
    void MarkResourcesChanged();
}

/// <summary>Port of TFrmMain.btnChgServerCaptionClick.</summary>
public static class TFrmMain_btnChgServerCaptionClick
{
    public const string SelectGroupMessage = "请选择游戏分组！！！";
    public const string InvalidCaptionMessage = "请输入正确的服务器分组名称！！！";
    public const string DuplicateCaptionMessage = "此服务器分组已经存在！！！";
    public const string MessageCaption = "提示信息";
    public const uint MessageIconAsterisk = 0x40;

    /// <summary>
    /// Preserves the source ordering: validate the selected node first, then trim and
    /// validate the caption, then (only when changed) check duplicates. On success the
    /// node caption/check state are assigned before disabling the button, rebuilding
    /// the tree, and finally marking global resources dirty.
    /// </summary>
    public static void Handle(IChangeServerCaptionFormAdapter form, IServerGroupListAdapter groups)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(groups);

        IEditableServerGroupNodeAdapter? zone = form.SelectedZone;
        if (zone is null || zone.GameName.Length != 0)
        {
            form.ShowMessage(SelectGroupMessage, MessageCaption, MessageIconAsterisk);
            form.FocusGameTree();
            return;
        }

        string caption = DelphiTrim(form.GroupCaptionText);
        if (caption.Length == 0)
        {
            form.ShowMessage(InvalidCaptionMessage, MessageCaption, MessageIconAsterisk);
            form.FocusGroupCaption();
            return;
        }

        if (!string.Equals(zone.GroupCaption, caption, StringComparison.Ordinal) &&
            groups.GameZoneGroupExists(caption))
        {
            form.ShowMessage(DuplicateCaptionMessage, MessageCaption, MessageIconAsterisk);
            form.FocusGroupCaption();
            return;
        }

        zone.GroupCaption = caption;
        zone.Checked = form.ExpandChecked;
        form.SetChangeCaptionButtonEnabled(false);
        form.RebuildGameTree();
        form.MarkResourcesChanged();
    }

    // Delphi SysUtils.Trim removes code points <= U+0020. String.Trim would also
    // remove Unicode whitespace such as NBSP, which the source handler preserves.
    private static string DelphiTrim(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= '\u0020') start++;
        while (end >= start && value[end] <= '\u0020') end--;
        return value.Substring(start, end - start + 1);
    }
}
