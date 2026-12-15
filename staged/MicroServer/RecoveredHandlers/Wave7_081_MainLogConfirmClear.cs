namespace GameOfGeeM2.CSharp.MircroServer.RecoveredHandlers;

public enum MainLogConfirmResult
{
    Cancel = 2,
    Ok = 1
}

public interface IMainLogConfirmClearHost
{
    MainLogConfirmResult ShowConfirmation(string text, string caption, int messageBoxFlags);
    void ClearVisibleLog();
}

/// <summary>Ports uMirUpdateGate.TfrmMain.mmoLogDblClick.</summary>
public static class MainLogConfirmClearPolicy
{
    public const string PromptText = "是否确认清除显示的日志信息？";
    public const string PromptCaption = "确认信息";
    public const int OkCancelQuestionFlags = 0x21;

    public static void OnDoubleClick(IMainLogConfirmClearHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if (host.ShowConfirmation(PromptText, PromptCaption, OkCancelQuestionFlags) == MainLogConfirmResult.Ok)
            host.ClearVisibleLog();
    }
}
