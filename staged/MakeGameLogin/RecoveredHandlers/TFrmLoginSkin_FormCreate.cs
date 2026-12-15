using System;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Exact DFM component-field identity used by the recovered setup calls.</summary>
public enum TFrmLoginSkinDesignPanelField
{
    PnlCtrlsMain,
    PnlCtrlsSetting,
    PnlCtrlsNewAccount,
    PnlCtrlsChangePassword,
    PnlCtrlsGetBackPassword,
    PnlCtrlsEditServer
}

/// <summary>Field and property surface of the existing TJvDesignPanel component.</summary>
public interface ITFrmLoginSkinFormCreateSurface
{
    bool Active { get; set; }
    object? Selector { get; }
}

/// <summary>Implemented only by an adapter for the recovered TJvDesignSelector class.</summary>
public interface ITFrmLoginSkinFormCreateSelector
{
    int HandleWidth { get; set; }
}

public interface ITFrmLoginSkinFormCreatePanel
{
    ITFrmLoginSkinFormCreateSurface Surface { get; }
}

/// <summary>
/// Host boundary for runtime objects and the separately-portable skin-data initializer.
/// CreateSkinData must return a fresh, zeroed skin block; InitializeSkinData applies the
/// recovered defaults/resources (the managed LoginSkinData contract is verified separately).
/// SetSkinData stores it on the passed form instance. The DFM-backed page host supplies the
/// actual ActivePageIndex and component instances; the DFM default is tsMain/index 0.
/// </summary>
public interface ITFrmLoginSkinFormCreateHost
{
    void AttachBackgroundChangeHandler(object form);
    object CreateSkinData();
    void SetSkinData(object form, object skinData);
    void InitializeSkinData(object skinData);
    ITFrmLoginSkinFormCreatePanel GetPanel(object form, TFrmLoginSkinDesignPanelField field);
    ITFrmLoginSkinPgcMainChangeHost GetPageChangeHost(object form);
}

/// <summary>
/// Replays MakeGameLogin's recovered TFrmLoginSkin.FormCreate instructions. Panel order,
/// the repeated Setting panel, active-state writes, selector type check/handle width, and
/// the final page-change call match the original call sequence.
/// </summary>
public static class TFrmLoginSkin_FormCreate
{
    public const int SelectorHandleWidth = 6;

    private static readonly TFrmLoginSkinDesignPanelField[] PanelSetupOrder =
    [
        TFrmLoginSkinDesignPanelField.PnlCtrlsMain,
        TFrmLoginSkinDesignPanelField.PnlCtrlsSetting,
        TFrmLoginSkinDesignPanelField.PnlCtrlsNewAccount,
        TFrmLoginSkinDesignPanelField.PnlCtrlsChangePassword,
        TFrmLoginSkinDesignPanelField.PnlCtrlsGetBackPassword,
        TFrmLoginSkinDesignPanelField.PnlCtrlsEditServer,
        TFrmLoginSkinDesignPanelField.PnlCtrlsSetting
    ];

    public static void Execute(ITFrmLoginSkinFormCreateHost host, object form)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(form);

        // 005D0435..005D0444: the TMethod.Data must be this form, not a global form.
        host.AttachBackgroundChangeHandler(form);

        // 005D044D / 005D0459 / 005D0461. Keep this ordering: the initialized block
        // is assigned to this form between creation and initialization.
        object skinData = host.CreateSkinData()
            ?? throw new InvalidOperationException("The skin-data factory returned null.");
        host.SetSkinData(form, skinData);
        host.InitializeSkinData(skinData);

        foreach (TFrmLoginSkinDesignPanelField field in PanelSetupOrder)
        {
            ITFrmLoginSkinFormCreateSurface surface = host.GetPanel(form, field).Surface;
            surface.Active = true;

            // The original calls @IsClass against TJvDesignSelector's class reference.
            object? selector = surface.Selector;
            if (selector is ITFrmLoginSkinFormCreateSelector designSelector)
                designSelector.HandleWidth = SelectorHandleWidth;
        }

        // 005D060D calls pgcMainChange(Self). Its DFM-supplied initial active page is tsMain/index 0.
        TFrmLoginSkin_pgcMainChange.Execute(host.GetPageChangeHost(form));
    }
}
