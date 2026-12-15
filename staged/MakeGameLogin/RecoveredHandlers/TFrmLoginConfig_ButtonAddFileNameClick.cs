namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Host boundary for the globals and controls used by
/// TFrmLoginConfig.ButtonAddFileNameClick. IndexOf must use the backing Delphi
/// TStringList's active comparison settings (normally CaseSensitive=False).
/// </summary>
public interface ITFrmLoginConfigAddFileNameHost
{
    bool InputQuery(string caption, string prompt, out string value);
    int FileNameListIndexOf(string value);
    void AddFileName(string value);
    void ClearFileNameListBox();
    void AddFileNameListToListBox();
    void SetResourcesChanged(bool value);
}

/// <summary>Recovered translation of TFrmLoginConfig.ButtonAddFileNameClick.</summary>
public static class TFrmLoginConfig_ButtonAddFileNameClick
{
    public const string DialogCaption = "检测文件";
    public const string DialogPrompt = "文件名称:";

    /// <summary>
    /// Preserves the source short-circuit sequence. No trimming or path
    /// normalization is performed. Host exceptions propagate and can leave the
    /// same partial state as the original event handler.
    /// </summary>
    public static void Execute(ITFrmLoginConfigAddFileNameHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        if (!host.InputQuery(DialogCaption, DialogPrompt, out string value))
            return;
        if (value.Length == 0)
            return;
        if (host.FileNameListIndexOf(value) >= 0)
            return;

        host.AddFileName(value);
        host.ClearFileNameListBox();
        host.AddFileNameListToListBox();
        host.SetResourcesChanged(true);
    }
}
