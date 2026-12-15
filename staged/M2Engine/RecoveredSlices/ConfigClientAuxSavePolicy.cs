namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Live g_Config values captured by TFrmConfigClient.ButtonClientHintWindowsSaveClick.
/// Field ordinals mirror g_Config.boShowItemFromFields[0..6].
/// </summary>
public sealed record ConfigClientAuxWindowSettings(
    string HintFontNameText,
    bool ShowHintWindowFrame,
    bool ShowHintLines,
    int HintWindowBackgroundColor,
    int HintWindowBackgroundAlpha,
    int HintWindowBorderWidthLeft,
    int HintWindowBorderWidthTop,
    int HintWindowBorderWidthRight,
    int HintWindowBorderWidthBottom,
    int SuspensionShowItem,
    int BagFastItemCompareMode,
    bool EscCloseNpc,
    bool HintWithMouse,
    bool NpcDialogHintWithMouse,
    bool HelmetShowInBox,
    bool ShowNormalFashion,
    bool ShowFashionHideShield,
    bool ShowFashionHideHats,
    bool FashionJewelryOpen,
    bool UseOldSerialWindows,
    int StateWindowsType,
    bool MoveItemShowId,
    bool HideTabSheet2,
    bool HeroHideTabSheet2,
    bool HideTabSheet5,
    bool HeroHideTabSheet5,
    bool HideTabSheet7,
    int ThrowAwayItemColor,
    int ShowHintNameFontSize,
    int ShowHintNameFontBold,
    int ShowHintNameFontStroke,
    int ShowHintOtherFontSize,
    int ShowHintOtherFontBold,
    int ShowHintOtherFontStroke,
    bool ShowItemForm,
    bool ShowItemSellPrice,
    bool ShowInsuranceInfo,
    int ShowItemFormColor,
    int ShowInsuranceInfoColor,
    int ShowItemSellPriceColor,
    IReadOnlyList<bool> ShowItemFromFields);

/// <summary>INI and live configuration effects used by the hint-window save event.</summary>
public interface IConfigClientAuxSaveHost
{
    void SetHintFontName(string value);
    void WriteBool(string section, string key, bool value);
    void WriteInteger(string section, string key, int value);
    void WriteString(string section, string key, string value);
    void SendServerConfig();
    void ClearConfigSaveButtons();
}

/// <summary>
/// Exact ordered mapping for TFrmConfigClient.ButtonClientHintWindowsSaveClick.
/// The font name is first copied from the edit control into live g_Config; INI
/// writes follow the Delphi order, then server config is sent and save buttons reset.
/// </summary>
public static class ConfigClientAuxSavePolicy
{
    public static void Save(IConfigClientAuxSaveHost host, ConfigClientAuxWindowSettings settings)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(settings.HintFontNameText);
        ArgumentNullException.ThrowIfNull(settings.ShowItemFromFields);

        host.SetHintFontName(settings.HintFontNameText);

        const string section = "Setup";
        host.WriteBool(section, "ShowHintWindowFrame", settings.ShowHintWindowFrame);
        host.WriteBool(section, "ShowHintLines", settings.ShowHintLines);

        host.WriteInteger(section, "HintWindowbackgroundColor", settings.HintWindowBackgroundColor);
        host.WriteInteger(section, "HintWindowbackgroundAlpha", settings.HintWindowBackgroundAlpha);

        host.WriteInteger(section, "HintWindowBorderWidthLeft", settings.HintWindowBorderWidthLeft);
        host.WriteInteger(section, "HintWindowBorderWidthTop", settings.HintWindowBorderWidthTop);
        host.WriteInteger(section, "HintWindowBorderWidthRight", settings.HintWindowBorderWidthRight);
        host.WriteInteger(section, "HintWindowBorderWidthBottom", settings.HintWindowBorderWidthBottom);

        host.WriteInteger(section, "SuspensionShowItem", settings.SuspensionShowItem);
        host.WriteInteger(section, "BagFastItemCompareMode", settings.BagFastItemCompareMode);

        host.WriteBool(section, "EscCloseNPC", settings.EscCloseNpc);
        host.WriteBool(section, "HintWithMouse", settings.HintWithMouse);
        host.WriteBool(section, "NpcDlgHintWithMouse", settings.NpcDialogHintWithMouse);
        host.WriteBool(section, "HelmetShowInBox", settings.HelmetShowInBox);

        host.WriteBool(section, "ShowNormalFashion", settings.ShowNormalFashion);
        host.WriteBool(section, "ShowFashionHideShield", settings.ShowFashionHideShield);
        host.WriteBool(section, "ShowFashionHideHats", settings.ShowFashionHideHats);
        host.WriteBool(section, "FashionJewelryOpen", settings.FashionJewelryOpen);

        host.WriteBool(section, "UseOldSerialWindows", settings.UseOldSerialWindows);
        host.WriteInteger(section, "boStateWindowsType", settings.StateWindowsType);
        host.WriteBool(section, "MoveItemShowID", settings.MoveItemShowId);
        host.WriteBool(section, "HideTabSheet2", settings.HideTabSheet2);
        host.WriteBool(section, "HeroHideTabSheet2", settings.HeroHideTabSheet2);
        host.WriteBool(section, "HideTabSheet5", settings.HideTabSheet5);
        host.WriteBool(section, "HeroHideTabSheet5", settings.HeroHideTabSheet5);
        host.WriteBool(section, "HideTabSheet7", settings.HideTabSheet7);
        host.WriteInteger(section, "ThrowAwayItemColor", settings.ThrowAwayItemColor);

        host.WriteString(section, "ShowHintFontName", settings.HintFontNameText);

        host.WriteInteger(section, "ShowHintNameFontSize", settings.ShowHintNameFontSize);
        host.WriteInteger(section, "ShowHintNameFontBold", settings.ShowHintNameFontBold);
        host.WriteInteger(section, "ShowHintNameFontStroke", settings.ShowHintNameFontStroke);

        host.WriteInteger(section, "ShowHintOtherFontSize", settings.ShowHintOtherFontSize);
        host.WriteInteger(section, "ShowHintOtherFontBold", settings.ShowHintOtherFontBold);
        host.WriteInteger(section, "ShowHintOtherFontStroke", settings.ShowHintOtherFontStroke);

        host.WriteBool(section, "ShowItemForm", settings.ShowItemForm);
        host.WriteBool(section, "ShowItemSellPrice", settings.ShowItemSellPrice);
        host.WriteBool(section, "ShowInsuranceInfo", settings.ShowInsuranceInfo);

        host.WriteInteger(section, "ShowItemFormColor", settings.ShowItemFormColor);
        host.WriteInteger(section, "ShowInsuranceInfoColor", settings.ShowInsuranceInfoColor);
        host.WriteInteger(section, "ShowItemSellPriceColor", settings.ShowItemSellPriceColor);

        for (int i = 0; i < settings.ShowItemFromFields.Count; i++)
            host.WriteBool(section, "ShowItemFromFields" + i, settings.ShowItemFromFields[i]);

        host.SendServerConfig();
        host.ClearConfigSaveButtons();
    }
}
