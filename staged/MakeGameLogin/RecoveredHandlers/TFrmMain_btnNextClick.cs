namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// UI seam for the recovered TFrmMain.btnNextClick handler. The page-control
/// adapter's setter must retain its normal OnChange notification behavior; the
/// handler also makes the explicit UpdateConfigPage call present in Delphi.
/// </summary>
public interface IBtnNextClickUi
{
    int ActivePageIndex { get; }
    int PageCount { get; }
    string ConfigUrlText { get; }
    string SaveDialogFileName { get; set; }

    void SetActivePageIndex(int pageIndex);
    bool ExecuteSaveDialog();
    void SaveServerListConfig(string fileName);
    void UpdateConfigPage();
    void ShowSaveSuccess(string message, string caption, uint iconFlags);
}

/// <summary>Behavior recovered from MakeGameLogin/ports/Main/TFrmMain.btnNextClick.pas.</summary>
public static class TFrmMainBtnNextClick
{
    public const string DefaultFileName = "config.txt";
    public const string SuccessMessage = "保存列表配置文件成功！";
    public const string SuccessCaption = "提示信息";
    public const uint MessageBoxIconAsterisk = 0x00000040;

    public static void Invoke(IBtnNextClickUi ui)
    {
        ArgumentNullException.ThrowIfNull(ui);

        int activePageIndex = ui.ActivePageIndex;
        int pageCount = ui.PageCount;
        if (activePageIndex < pageCount - 1)
        {
            ui.SetActivePageIndex(activePageIndex + 1);
            // Delphi invokes this explicitly after setting ActivePageIndex. If the
            // VCL setter raises OnChange, the host adapter delivers that first.
            ui.UpdateConfigPage();
            return;
        }

        string url = ui.ConfigUrlText;
        ui.SaveDialogFileName = url.Length > 0
            ? ChangeFileExtension(ExtractLastPathSegment(url), ".txt")
            : DefaultFileName;

        if (!ui.ExecuteSaveDialog())
            return;

        ui.SaveServerListConfig(ui.SaveDialogFileName);
        ui.ShowSaveSuccess(SuccessMessage, SuccessCaption, MessageBoxIconAsterisk);
    }

    /// <summary>
    /// Reproduces the recovered helper: it searches backwards for '/' only and
    /// leaves the result empty when no slash occurs. Backslashes are not separators.
    /// </summary>
    public static string ExtractLastPathSegment(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        int slash = path.LastIndexOf('/');
        return slash >= 0 ? path[(slash + 1)..] : string.Empty;
    }

    /// <summary>
    /// Delphi SysUtils.ChangeFileExt searches the last dot, slash/backslash, or drive
    /// colon. An earlier dot in a directory component is not an extension delimiter.
    /// </summary>
    public static string ChangeFileExtension(string fileName, string extension)
    {
        ArgumentNullException.ThrowIfNull(fileName);
        ArgumentNullException.ThrowIfNull(extension);
        int delimiter = Math.Max(fileName.LastIndexOf('.'),
            Math.Max(fileName.LastIndexOf('\\'), Math.Max(fileName.LastIndexOf('/'), fileName.LastIndexOf(':'))));
        return delimiter >= 0 && fileName[delimiter] == '.'
            ? fileName[..delimiter] + extension
            : fileName + extension;
    }
}
