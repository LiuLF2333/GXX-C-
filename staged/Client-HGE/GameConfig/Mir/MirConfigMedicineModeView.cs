using System;
using System.Collections.Generic;
using System.Linq;

namespace GameOfGeeM2.CSharp.ClientHge.GameConfig.Mir;

public enum MirConfigMedicineModeButton
{
    Mode0 = 0,
    Mode1 = 1,
    Mode2 = 2,
    Mode3 = 3,
    Mode4 = 4
}

/// <summary>One update produced by MirConfigDlg.RefUseItemConfig for the visible protection page.</summary>
public sealed record MirConfigMedicineModeView(
    int Mode,
    IReadOnlyList<bool> ButtonChecked,
    string HpUseCaption,
    string MpUseCaption,
    bool HpValueComboVisible,
    bool MpValueComboVisible,
    bool ReflowLayout,
    bool? CommonProtectControlsVisible,
    int? CommonSectionTop,
    IReadOnlyDictionary<string, int> ControlTop);

/// <summary>
/// Host owns the actual Delphi global config and DX controls. This controller only
/// ports the five-button mode event and the mode-specific user-visible layout.
/// The persisted values themselves remain in MirConfigSettingsController.
/// </summary>
public interface IMirConfigMedicineModeHost
{
    bool IsInitialized { get; }
    bool HasCustomUi { get; }
    bool HasCustomConfigDialog { get; }
    bool IsMirNewUi205 { get; }
    bool CloseBookProtect { get; }
    bool CloseLogoutProtect { get; }
    int CheckItemSectionLineTop { get; }
    IReadOnlyList<string> SuperMedicaItemNames { get; }

    /// <summary>RefUseItemConfigClick updates the five buttons before the initialization guard.</summary>
    void ApplyModeButtons(IReadOnlyList<bool> buttonChecked);

    /// <summary>Loads the selected mode's config arrays into the visible controls.</summary>
    void ApplyModeValues(int mode);
    void ApplyView(MirConfigMedicineModeView view);
}

/// <summary>
/// Disjoint view/event slice from MirConfigDlg.RefUseItemConfigClick and
/// RefUseItemConfig. It reproduces the five-mode selection, hero-vs-normal
/// captions and combo visibility, and the classic/205 layout reflow rules.
/// </summary>
public sealed class MirConfigMedicineModeViewController
{
    private readonly IMirConfigMedicineModeHost _host;

    public MirConfigMedicineModeViewController(IMirConfigMedicineModeHost host, int initialMode = 0)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        CurrentMode = IsValidMode(initialMode) ? initialMode : 0;
    }

    public int CurrentMode { get; private set; }

    /// <summary>
    /// Delphi click handling maps its five known controls to 0..4 and maps an
    /// unexpected sender to mode 0. Button selection updates before the
    /// initialization guard used by RefUseItemConfig.
    /// </summary>
    public MirConfigMedicineModeView? Click(MirConfigMedicineModeButton? button)
    {
        int selected = button.HasValue ? (int)button.Value : 0;
        CurrentMode = IsValidMode(selected) ? selected : 0;
        _host.ApplyModeButtons(GetButtonState(CurrentMode));
        return RefreshCurrentMode();
    }

    public MirConfigMedicineModeView? SelectMode(int mode)
    {
        if (!IsValidMode(mode)) return null;
        CurrentMode = mode;
        return RefreshCurrentMode();
    }

    /// <summary>MirConfigDlg.RefUseItemConfig exits before touching widgets until initialization completes.</summary>
    public MirConfigMedicineModeView? RefreshCurrentMode()
    {
        if (!_host.IsInitialized) return null;

        int mode = CurrentMode;
        int visibleItemCount = _host.SuperMedicaItemNames.Count(name => !string.IsNullOrEmpty(name));
        bool reflow = !_host.HasCustomUi || !_host.HasCustomConfigDialog;
        bool isNormalMode = mode == 0;
        bool collapseCommonControls = isNormalMode
            ? _host.CloseBookProtect && _host.CloseLogoutProtect
            : _host.CloseLogoutProtect;

        bool? commonControlsVisible = reflow ? !collapseCommonControls : null;
        int? sectionTop = null;
        var top = new Dictionary<string, int>(StringComparer.Ordinal);

        if (reflow)
        {
            if (_host.IsMirNewUi205)
            {
                sectionTop = checked(_host.CheckItemSectionLineTop + visibleItemCount * 25 + 20);
                if (collapseCommonControls) sectionTop -= 110;
                else Add205ControlTops(top, sectionTop.Value);
                Add205LowerControlTops(top, sectionTop.Value);
            }
            else
            {
                sectionTop = checked(_host.CheckItemSectionLineTop + visibleItemCount * 24 + 17);
                if (collapseCommonControls) sectionTop -= 98;
                else AddClassicControlTops(top, sectionTop.Value);
                AddClassicLowerControlTops(top, sectionTop.Value);
            }
        }

        var view = new MirConfigMedicineModeView(
            mode,
            GetButtonState(mode),
            isNormalMode ? "时使用" : "收英雄",
            isNormalMode ? "时使用" : "收英雄",
            isNormalMode,
            isNormalMode,
            reflow,
            commonControlsVisible,
            sectionTop,
            top);

        _host.ApplyModeValues(mode);
        _host.ApplyView(view);
        return view;
    }

    private static void AddClassicControlTops(IDictionary<string, int> top, int value)
    {
        top["AutoPercent"] = value;
        top["Label1"] = value + 19;
        top["Line2"] = value + 29;
        top["CheckHPIsAuto"] = value + 46;
        top["EditCheckHPPercent"] = value + 45;
        top["Label3"] = value + 47;
        top["ComboCheckHPValue"] = value + 44;
        top["CheckMPIsAuto"] = value + 71;
        top["EditCheckMPPercent"] = value + 70;
        top["Label4"] = value + 72;
        top["ComboCheckMPValue"] = value + 69;
    }

    private static void AddClassicLowerControlTops(IDictionary<string, int> top, int value)
    {
        top["Label5"] = value + 98;
        top["Line5"] = value + 108;
        top["CheckDuraIsAuto"] = value + 125;
        top["EditCheckDura"] = value + 122;
        top["Label7"] = value + 125;
        top["EditCheckDuraValue"] = value + 122;
        top["Label6"] = value + 150;
        top["EditCheckDuraTime"] = value + 146;
        top["Label8"] = value + 150;
        top["LabelHint"] = value + 176;
        top["LabelHint2"] = value + 192;
    }

    private static void Add205ControlTops(IDictionary<string, int> top, int value)
    {
        top["AutoPercent"] = value;
        top["Label1"] = value + 25;
        top["Line2"] = value + 40;
        top["CheckHPIsAuto"] = value + 50;
        top["EditCheckHPPercent"] = value + 51;
        top["Label3"] = value + 54;
        top["ComboCheckHPValue"] = value + 51;
        top["CheckMPIsAuto"] = value + 75;
        top["EditCheckMPPercent"] = value + 76;
        top["Label4"] = value + 79;
        top["ComboCheckMPValue"] = value + 76;
    }

    private static void Add205LowerControlTops(IDictionary<string, int> top, int value)
    {
        top["Label5"] = value + 110;
        top["Line5"] = value + 125;
        top["CheckDuraIsAuto"] = value + 135;
        top["EditCheckDura"] = value + 136;
        top["Label7"] = value + 139;
        top["EditCheckDuraValue"] = value + 136;
        top["Label6"] = value + 165;
        top["EditCheckDuraTime"] = value + 161;
        top["Label8"] = value + 165;
        top["LabelHint"] = value + 200;
        top["LabelHint2"] = value + 220;
    }

    private static bool IsValidMode(int mode) => mode is >= 0 and <= 4;

    private static bool[] GetButtonState(int mode) => Enumerable.Range(0, 5).Select(i => i == mode).ToArray();
}
