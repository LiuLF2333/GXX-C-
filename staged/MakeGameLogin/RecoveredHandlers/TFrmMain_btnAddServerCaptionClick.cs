namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Adapter for the controls and actions owned by TFrmMain.</summary>
public interface IServerCaptionFormAdapter
{
    string GroupCaptionText { get; }
    bool ExpandChecked { get; }
    void ShowMessage(string text, string caption, uint iconFlags);
    void FocusGroupCaption();
    void RebuildGameTree();
}

/// <summary>Adapter for the recursive server-group collection.</summary>
public interface IServerGroupListAdapter
{
    /// <summary>Must search the whole group tree, as GameZoneGroupExists does.</summary>
    bool GameZoneGroupExists(string caption);
    IServerGroupNodeAdapter? AddGameZoneGroup(string caption);
}

/// <summary>Mutable projection of a newly inserted PGameZone node.</summary>
public interface IServerGroupNodeAdapter
{
    bool Checked { get; set; }
}

/// <summary>Port of TFrmMain.btnAddServerCaptionClick.</summary>
public static class TFrmMain_btnAddServerCaptionClick
{
    public const string InvalidCaptionMessage = "请输入正确的服务器分组名称！！！";
    public const string DuplicateCaptionMessage = "此服务器分组已经存在！！！";
    public const string MessageCaption = "提示信息";
    public const uint MessageIconAsterisk = 0x40;

    /// <summary>
    /// Preserves the Delphi handler's order: trim/validate, message then focus
    /// on errors, or existence check, add, optional Checked assignment, rebuild.
    /// Rebuild still runs when AddGameZoneGroup returns null.
    /// </summary>
    public static void Handle(IServerCaptionFormAdapter form, IServerGroupListAdapter groups)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(groups);

        string caption = DelphiTrim(form.GroupCaptionText);
        if (caption.Length == 0)
        {
            form.ShowMessage(InvalidCaptionMessage, MessageCaption, MessageIconAsterisk);
            form.FocusGroupCaption();
        }
        else if (groups.GameZoneGroupExists(caption))
        {
            form.ShowMessage(DuplicateCaptionMessage, MessageCaption, MessageIconAsterisk);
            form.FocusGroupCaption();
        }
        else
        {
            IServerGroupNodeAdapter? zone = groups.AddGameZoneGroup(caption);
            if (zone is not null)
                zone.Checked = form.ExpandChecked;
            form.RebuildGameTree();
        }
    }

    // Delphi SysUtils.Trim strips characters in #0..#32; String.Trim would
    // additionally remove Unicode whitespace that the original handler keeps.
    private static string DelphiTrim(string value)
    {
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= '\u0020')
            start++;
        while (end >= start && value[end] <= '\u0020')
            end--;
        return value.Substring(start, end - start + 1);
    }
}
