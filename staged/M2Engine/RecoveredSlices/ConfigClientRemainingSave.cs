namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Snapshot of g_Config fields read by ButtonGameAuxiliarySave2Click.</summary>
public sealed record ConfigClientAuxiliarySave2Settings(
    bool MonStruckShowNumber,
    bool HumStruckShowNumber,
    bool CloseBookProtect,
    bool CloseLogoutProtect,
    bool BagRightkey,
    bool GetExpMsgAddChatBoardMsg,
    IReadOnlyList<bool> NewAbilShowStateDlg,
    int AddItemMsgFColor,
    int AddItemMsgBColor,
    int GetExpMsgFColor,
    int GetExpMsgBColor,
    int UpLevelMsgFColor,
    int UpLevelMsgBColor,
    int AddItemMsgX,
    int AddItemMsgY,
    int GetExpMsgX,
    int GetExpMsgY,
    int UpLevelMsgX,
    int UpLevelMsgY,
    int HeroAddItemMsgFColor,
    int HeroAddItemMsgBColor,
    int HeroGetExpMsgFColor,
    int HeroGetExpMsgBColor,
    int HeroUpLevelMsgFColor,
    int HeroUpLevelMsgBColor,
    int HeroAddItemMsgX,
    int HeroAddItemMsgY,
    int HeroGetExpMsgX,
    int HeroGetExpMsgY,
    int HeroUpLevelMsgX,
    int HeroUpLevelMsgY,
    bool AddItemMsgXRightToLeft,
    bool AddItemMsgYBottomToTop,
    bool GetExpMsgXRightToLeft,
    bool GetExpMsgYBottomToTop,
    bool UpLevelMsgXRightToLeft,
    bool UpLevelMsgYBottomToTop,
    bool HeroAddItemMsgXRightToLeft,
    bool HeroAddItemMsgYBottomToTop,
    bool HeroGetExpMsgXRightToLeft,
    bool HeroGetExpMsgYBottomToTop,
    bool HeroUpLevelMsgXRightToLeft,
    bool HeroUpLevelMsgYBottomToTop,
    bool ShowBagGameGoldSeparator,
    bool ShowBagGameInfo,
    bool ShowHeroShortKey,
    int ShowHeroShortKeyX,
    int ShowHeroShortKeyY,
    int TitleFileIndex);

/// <summary>Snapshot of g_Config fields read by btnSaveOption2Click.</summary>
public sealed record ConfigClientOption2Settings(
    bool UseFindPath,
    bool MinMapCloseRadar,
    int MinMapType,
    bool MinMapUseFindPath,
    bool LoginShowMinMap,
    uint MinMapFlagFlash,
    int MinMapColorSelf,
    int MinMapColorOther,
    int MinMapColorNpc,
    int MinMapColorGuard,
    int MinMapColorMonster,
    int MinMapColorHero,
    int MinMapColorBoss,
    bool HideItemNameNum,
    bool KeyTabGetActor,
    bool ShowMagicShieldHp,
    int HumHpBarOffsetX,
    int HumHpBarOffsetY,
    int NpcHpBarOffsetX,
    int NpcHpBarOffsetY,
    int MonHpBarOffsetX,
    int MonHpBarOffsetY,
    int HumNameOffsetX,
    int HumNameOffsetY,
    int NpcNameOffsetX,
    int NpcNameOffsetY,
    int MonNameOffsetX,
    int MonNameOffsetY,
    bool HealthNumberText,
    bool BlastHitShowHealthNum,
    bool PoisoningHideHealthNum,
    bool HpStoneHideHealthNum,
    bool MpStoneHideHealthNum,
    int HealthNumberOffsetX,
    int HealthNumberOffsetY,
    int HealthNumberMoveSpeed,
    int NewLeftGroupInfoOffsetX,
    int NewLeftGroupInfoOffsetY,
    bool MagicSetDir,
    int BetterItemX,
    int BetterItemY,
    int SmallInfoX,
    int SmallInfoY,
    int JoyStickX,
    int JoyStickY,
    int JoyStickMaxX,
    int JoyStickMaxY,
    int SkillCtrX,
    int SkillCtrY,
    bool ShowExSkillIcon,
    int MapScale,
    int GuiScale,
    int MultiViewRange,
    bool ShowMulitDlg,
    bool ShowBetterItem);

/// <summary>Ordered INI writes, server-config send and uModValue button reset.</summary>
public interface IConfigClientRemainingSaveHost
{
    void WriteBool(string section, string key, bool value);
    void WriteInteger(string section, string key, int value);
    bool ServerConfigPending { get; set; }
    void SendServerConfig();
    void ClearConfigSaveButtons();
}

/// <summary>
/// The two ConfigClient save buttons not covered by ConfigClientEditor or the earlier
/// GameAuxiliary/HintWindows/DrugRestore slices. Mapping order and conditional network-send behavior
/// follow ConfigClient.pas; configuration reads remain the responsibility of the live host.
/// </summary>
public static class ConfigClientRemainingSave
{
    public static void SaveGameAuxiliary2(IConfigClientRemainingSaveHost host, ConfigClientAuxiliarySave2Settings settings)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(settings.NewAbilShowStateDlg);

        host.WriteBool("Setup", "MonStruckShowNumber", settings.MonStruckShowNumber);
        host.WriteBool("Setup", "HumStruckShowNumber", settings.HumStruckShowNumber);
        host.WriteBool("Setup", "CloseBookProtect", settings.CloseBookProtect);
        host.WriteBool("Setup", "CloseLogoutProtect", settings.CloseLogoutProtect);
        host.WriteBool("Setup", "BagRightkey", settings.BagRightkey);
        host.WriteBool("Setup", "GetExpMsgAddChatBoardMsg", settings.GetExpMsgAddChatBoardMsg);
        for (int i = 0; i < settings.NewAbilShowStateDlg.Count; i++)
            host.WriteBool("Setup", "NewAbilShowStateDlg" + i, settings.NewAbilShowStateDlg[i]);

        WriteIntegers(host,
            ("AddItemMsgFColor", settings.AddItemMsgFColor), ("AddItemMsgBColor", settings.AddItemMsgBColor),
            ("GetExpMsgFColor", settings.GetExpMsgFColor), ("GetExpMsgBColor", settings.GetExpMsgBColor),
            ("UpLevelMsgFColor", settings.UpLevelMsgFColor), ("UpLevelMsgBColor", settings.UpLevelMsgBColor),
            ("AddItemMsgX", settings.AddItemMsgX), ("AddItemMsgY", settings.AddItemMsgY),
            ("GetExpMsgX", settings.GetExpMsgX), ("GetExpMsgY", settings.GetExpMsgY),
            ("UpLevelMsgX", settings.UpLevelMsgX), ("UpLevelMsgY", settings.UpLevelMsgY),
            ("HeroAddItemMsgFColor", settings.HeroAddItemMsgFColor), ("HeroAddItemMsgBColor", settings.HeroAddItemMsgBColor),
            ("HeroGetExpMsgFColor", settings.HeroGetExpMsgFColor), ("HeroGetExpMsgBColor", settings.HeroGetExpMsgBColor),
            ("HeroUpLevelMsgFColor", settings.HeroUpLevelMsgFColor), ("HeroUpLevelMsgBColor", settings.HeroUpLevelMsgBColor),
            ("HeroAddItemMsgX", settings.HeroAddItemMsgX), ("HeroAddItemMsgY", settings.HeroAddItemMsgY),
            ("HeroGetExpMsgX", settings.HeroGetExpMsgX), ("HeroGetExpMsgY", settings.HeroGetExpMsgY),
            ("HeroUpLevelMsgX", settings.HeroUpLevelMsgX), ("HeroUpLevelMsgY", settings.HeroUpLevelMsgY));

        WriteBooleans(host,
            ("AddItemMsgXRightToLeft", settings.AddItemMsgXRightToLeft), ("AddItemMsgYBottomToTop", settings.AddItemMsgYBottomToTop),
            ("GetExpMsgXRightToLeft", settings.GetExpMsgXRightToLeft), ("GetExpMsgYBottomToTop", settings.GetExpMsgYBottomToTop),
            ("UpLevelMsgXRightToLeft", settings.UpLevelMsgXRightToLeft), ("UpLevelMsgYBottomToTop", settings.UpLevelMsgYBottomToTop),
            ("HeroAddItemMsgXRightToLeft", settings.HeroAddItemMsgXRightToLeft), ("HeroAddItemMsgYBottomToTop", settings.HeroAddItemMsgYBottomToTop),
            ("HeroGetExpMsgXRightToLeft", settings.HeroGetExpMsgXRightToLeft), ("HeroGetExpMsgYBottomToTop", settings.HeroGetExpMsgYBottomToTop),
            ("HeroUpLevelMsgXRightToLeft", settings.HeroUpLevelMsgXRightToLeft), ("HeroUpLevelMsgYBottomToTop", settings.HeroUpLevelMsgYBottomToTop),
            ("ShowBagGameGoldSeparator", settings.ShowBagGameGoldSeparator), ("ShowBagGameInfo", settings.ShowBagGameInfo),
            ("ShowHeroShortKey", settings.ShowHeroShortKey));
        WriteIntegers(host, ("ShowHeroShortKeyX", settings.ShowHeroShortKeyX), ("ShowHeroShortKeyY", settings.ShowHeroShortKeyY),
            ("TitleFileIndex", settings.TitleFileIndex));

        host.SendServerConfig();
        host.ClearConfigSaveButtons();
    }

    public static void SaveOption2(IConfigClientRemainingSaveHost host, ConfigClientOption2Settings settings)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(settings);

        host.WriteBool("Setup", "UseFindPath", settings.UseFindPath);
        host.WriteBool("Setup", "MinMapCloseRadar", settings.MinMapCloseRadar);
        host.WriteInteger("Setup", "MinMapUseOld", settings.MinMapType);
        host.WriteBool("Setup", "MinMapUseFindPath", settings.MinMapUseFindPath);
        host.WriteBool("Setup", "LoginShowMinMap", settings.LoginShowMinMap);
        host.WriteInteger("Setup", "MinMapFlagFlash", unchecked((int)settings.MinMapFlagFlash));

        WriteIntegers(host,
            ("MinMapColorSelf", settings.MinMapColorSelf), ("MinMapColorOther", settings.MinMapColorOther),
            ("MinMapColorNPC", settings.MinMapColorNpc), ("MinMapColorGuard", settings.MinMapColorGuard),
            ("MinMapColorMonster", settings.MinMapColorMonster), ("MinMapColorHero", settings.MinMapColorHero),
            ("MinMapColorBoss", settings.MinMapColorBoss));
        WriteBooleans(host, ("HideItemNameNum", settings.HideItemNameNum), ("KeyTabGetActor", settings.KeyTabGetActor),
            ("ShowMagicShieldHP", settings.ShowMagicShieldHp));

        WriteIntegers(host,
            ("HumHPBarOffsetX", settings.HumHpBarOffsetX), ("HumHPBarOffsetY", settings.HumHpBarOffsetY),
            ("NpcHPBarOffsetX", settings.NpcHpBarOffsetX), ("NpcHPBarOffsetY", settings.NpcHpBarOffsetY),
            ("MonHPBarOffsetX", settings.MonHpBarOffsetX), ("MonHPBarOffsetY", settings.MonHpBarOffsetY),
            ("HumNameOffsetX", settings.HumNameOffsetX), ("HumNameOffsetY", settings.HumNameOffsetY),
            ("NpcNameOffsetX", settings.NpcNameOffsetX), ("NpcNameOffsetY", settings.NpcNameOffsetY),
            ("MonNameOffsetX", settings.MonNameOffsetX), ("MonNameOffsetY", settings.MonNameOffsetY));
        WriteBooleans(host,
            ("HealthNumberText", settings.HealthNumberText), ("BlastHitShowHealthNum", settings.BlastHitShowHealthNum),
            ("PoisoningHideHealthNum", settings.PoisoningHideHealthNum), ("HPStoneHideHealthNum", settings.HpStoneHideHealthNum),
            ("MPStoneHideHealthNum", settings.MpStoneHideHealthNum));
        WriteIntegers(host,
            ("HealthNumberOffsetX", settings.HealthNumberOffsetX), ("HealthNumberOffsetY", settings.HealthNumberOffsetY),
            ("HealthNumberMoveSpeed", settings.HealthNumberMoveSpeed), ("NewLeftGroupInfoOffsetX", settings.NewLeftGroupInfoOffsetX),
            ("NewLeftGroupInfoOffsetY", settings.NewLeftGroupInfoOffsetY));
        host.WriteBool("Setup", "MagicSetDir", settings.MagicSetDir);
        WriteIntegers(host,
            ("BetterItemX", settings.BetterItemX), ("BetterItemY", settings.BetterItemY),
            ("SmallInfoX", settings.SmallInfoX), ("SmallInfoY", settings.SmallInfoY),
            ("JoyStickX", settings.JoyStickX), ("JoyStickY", settings.JoyStickY),
            ("JoyStickMaxX", settings.JoyStickMaxX), ("JoyStickMaxY", settings.JoyStickMaxY),
            ("SkillCtrX", settings.SkillCtrX), ("SkillCtrY", settings.SkillCtrY));
        host.WriteBool("Setup", "ShowExSkillIcon", settings.ShowExSkillIcon);
        WriteIntegers(host, ("MapScale", settings.MapScale), ("GuiScale", settings.GuiScale), ("MultiViewRange", settings.MultiViewRange));
        WriteBooleans(host, ("ShowMulitDlg", settings.ShowMulitDlg), ("ShowBetterItem", settings.ShowBetterItem));

        if (host.ServerConfigPending)
        {
            host.SendServerConfig();
            host.ServerConfigPending = false;
        }
        host.ClearConfigSaveButtons();
    }

    private static void WriteIntegers(IConfigClientRemainingSaveHost host, params (string Key, int Value)[] values)
    {
        foreach (var (key, value) in values) host.WriteInteger("Setup", key, value);
    }

    private static void WriteBooleans(IConfigClientRemainingSaveHost host, params (string Key, bool Value)[] values)
    {
        foreach (var (key, value) in values) host.WriteBool("Setup", key, value);
    }
}
