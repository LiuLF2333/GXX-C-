namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// The exact UI surface touched by Main.UpdateConfigPage. The caller's page
/// control is responsible for maintaining ActivePageIndex and PageCount.
/// </summary>
public interface IPgcConfigChangeHost
{
    int ActivePageIndex { get; }
    int PageCount { get; }
    bool PriorEnabled { set; }
    string NextCaption { set; }
}

/// <summary>
/// Port of TFrmMain.pgcConfigChange and its shared UpdateConfigPage routine.
/// The OnChange event does not select a page: it refreshes the prior button and
/// the next-button caption, in that order. Indices are intentionally not clamped.
/// </summary>
public static class TFrmMain_pgcConfigChange
{
    public const string NextPageCaption = "下一步(&N)";
    public const string GenerateListCaption = "生成列表(&N)";

    public static void Handle(object? sender, IPgcConfigChangeHost self)
    {
        ArgumentNullException.ThrowIfNull(self);
        UpdateConfigPage(self);
    }

    /// <summary>
    /// Equivalent to Main.pas UpdateConfigPage: btnPrior.Enabled is true only
    /// for an index greater than zero; the final-page caption is selected when
    /// ActivePageIndex >= PageCount - 1. This deliberately preserves results for
    /// negative and out-of-range page indices supplied by the control.
    /// </summary>
    public static void UpdateConfigPage(IPgcConfigChangeHost form)
    {
        ArgumentNullException.ThrowIfNull(form);
        form.PriorEnabled = form.ActivePageIndex > 0;
        form.NextCaption = form.ActivePageIndex >= form.PageCount - 1
            ? GenerateListCaption
            : NextPageCaption;
    }
}
