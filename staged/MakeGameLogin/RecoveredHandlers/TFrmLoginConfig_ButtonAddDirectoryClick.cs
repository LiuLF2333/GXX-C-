namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Operations owned by TFrmLoginConfig, the shared gDirectoryList, and the VCL
/// InputQuery dialog. FindDirectoryIndex must retain TStringList.IndexOf semantics
/// for the live host's configured TStringList (including its CaseSensitive setting).
/// </summary>
public interface ITFrmLoginConfigAddDirectoryHost
{
    bool InputQuery(string caption, string prompt, ref string value);
    int FindDirectoryIndex(string value);
    void AddDirectory(string value);
    void ClearDirectoryListBox();
    void AddStringsToDirectoryListBox();
    bool ResourcesChanged { get; set; }
}

/// <summary>Recovered translation of TFrmLoginConfig.ButtonAddDirectoryClick.</summary>
public static class TFrmLoginConfig_ButtonAddDirectoryClick
{
    public const string DialogCaption = "检测目录";
    public const string DialogPrompt = "目录名称:";

    /// <summary>
    /// Preserves Delphi's short-circuit order and raw value behavior: cancel or an
    /// empty string does nothing; whitespace is not trimmed; duplicates are tested
    /// by the host's TStringList.IndexOf; the global list changes before the listbox
    /// is cleared/refilled, and ResourcesChanged is set last. Host exceptions propagate.
    /// </summary>
    public static void Execute(ITFrmLoginConfigAddDirectoryHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        string value = string.Empty;
        if (!host.InputQuery(DialogCaption, DialogPrompt, ref value)) return;
        if (value.Length == 0) return;
        if (host.FindDirectoryIndex(value) >= 0) return;

        host.AddDirectory(value);
        host.ClearDirectoryListBox();
        host.AddStringsToDirectoryListBox();
        host.ResourcesChanged = true;
    }
}
