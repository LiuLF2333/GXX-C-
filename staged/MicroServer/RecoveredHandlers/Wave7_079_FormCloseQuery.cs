namespace GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

/// <summary>Required VCL Application.MessageBox operation used by FormCloseQuery.</summary>
public interface IUpdateGateCloseConfirmation
{
    int MessageBox(string text, string caption, uint flags);
}

/// <summary>Exact TfrmMain.FormCloseQuery decision from the recovered Delphi handler.</summary>
public static class UpdateGateFormCloseQueryPolicy
{
    public const string Prompt = "确定要退出程序吗?";
    public const string Caption = "提示";
    public const uint MessageBoxYesNoQuestion = 0x24;
    public const int IdYes = 6;

    public static void Apply(ref bool canClose, IUpdateGateCloseConfirmation application)
    {
        ArgumentNullException.ThrowIfNull(application);
        canClose = application.MessageBox(Prompt, Caption, MessageBoxYesNoQuestion) == IdYes;
    }
}
