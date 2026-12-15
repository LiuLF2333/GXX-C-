using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.Launcher.ClientDatBuilder;

/// <summary>Builds a Client.dat payload using the original packed Delphi record and data framing.</summary>
public static class GxxClientData
{
    /// <summary>Byte size of the packed Client.dat configuration record.</summary>
    public static int ConfigRecordSize => Layout.Size;
    private const string ConfigSchema = """
    nSize: Integer;
    nCrc: Cardinal;
    nBaseUIOffSet, nBaseUISize: Integer;
    nShareUIOffSet, nShareUISize: Integer;
    nNewStateWindowUIOffSet, nNewStateWindowUISize: Integer;
    nConfigDlgUIOffSet, nConfigDlgUISize: Integer;
    nJSYUIOffSet, nJSYUISize: Integer;
    nBackBmpOffSet, nBackBmpSize: Integer;
    nBackBmpCrc: Cardinal;
    nCursorDefOffset, nCursorDefSize: Integer;
    nCursorDefCrc: Cardinal;
    nCursorMountOffset, nCursorMountSize: Integer;
    nCursorMountCrc: Cardinal;
    nCursorUnmountOffset, nCursorUnmountSize: Integer;
    nCursorUnmountCrc: Cardinal;
    nPlugFileOffset, nPlugFileSize: Integer;
    nCustomMonsterConfigOffset, nCustomMonsterConfigSize: Integer;
    nCustomMagicConfigOffset, nCustomMagicConfigSize: Integer;
    nCustomNpcConfigOffset, nCustomNpcConfigSize: Integer;
    nCustomProtectItemsOffset, nCustomProtectItemsSize: Integer;
    nCustomBossListOffset, nCustomBossListSize: Integer;
    nItemDescListOffset, nItemDescListSize: Integer;
    nItemDescTopListOffset, nItemDescTopListSize: Integer;
    nFilterItemListOffset, nFilterItemListSize: Integer;
    nTZItemDescListOffset, nTZItemDescListSize: Integer;
    nGodBlessItemsOffset, nGodBlessItemsSize: Integer;
    nDataFileOffSet, nDataFileSize: Integer;
    nMapFileOffSet, nMapFileSize: Integer;
    nWavFileOffSet, nWavFileSize: Integer;
    nPlugFileNameOffSet, nPlugFileNameSize: Integer;
    nImageFileOffSet, nImageFileSize: Integer;
    sGamePlanName: string[30];
    boChangeSrceenBitCount, boShowOpenDoor, boShow1024: Boolean;
    sRunGatePassWord: string[50];
    ClientConfigs: array[0..95] of Boolean;
    ClientConfigs_Ex: array[0..0] of Boolean;
    HumManuallyCustomHits: array[0..4] of LongWord;
    sResourcesDir: string[50];
    boWindowBiMaximize: Boolean;
    nLoadResourcesOrder: Byte;
    boShowVersion, boShowHealthNotice, boCustomUI, boCustomConfigDlg: Boolean;
    NewUiFileNames: array[0..4] of string[50];
    nGoodNumOffsetX, nGoodNumOffsetY: Integer;
    nChatMemoItemFColor, nChatMemoItemBColor: TColor;
    nPivateClientKey1: LongWord;
    boChatTopButtonNoMove: Boolean;
    nChatTopButtonXSpace, nChatTopButtonYSpace: Integer;
    boLeftButtonNoMove: Boolean;
    nLeftButtonXSpace, nLeftButtonYSpace: Integer;
    boBottomLevelTextUseSystemDef, boDefShowStateWinEx: Boolean;
    boHPPercentShow, boMPPercentShow, boChatSayItemHideClose: Boolean;
    boOverLapItemNumOldShow, boHealthNumberSeparate: Boolean;
    nHealthNumberSelfOffset, nHealthNumberHumOffset: Integer;
    nPivateClientKey2: LongWord;
    boShowAniStarImage: Boolean;
    nShowAniStarImageIndex, nShowAniStarImageCount: Integer;
    nShowAniStarImageIncSpacing, nShowAniStarImagePlayTime: Integer;
    boShowAniBagCompareImg: Boolean;
    nShowAniBagCompareImgIndex, nShowAniBagCompareImgCount: Integer;
    nShowAniBagCompareImgPlayTime, nEquipmentImgOffsetX, nEquipmentImgOffsetY: Integer;
    boCustomActorSimpleShow: Boolean;
    nSimpleActorRace, nSimpleActorRaceImg, nSimpleActorAppr: Integer;
    boCustomHuamSimpleShow: Boolean;
    nSimpleDressShapeArr: array[0..2] of Integer;
    nSimpleWeaponShapeArr: array[0..2] of Integer;
    boCustomBBSimpleShow: Boolean;
    nSimpleBBRace, nSimpleBBRaceImg, nSimpleBBAppr: Integer;
    boShowExploreItemIcon: Boolean;
    btExploreItemIconShowType: Byte;
    dwExploreItemIconIndex, dwExploreItemIconCount, dwExploreItemIconPlayTime: LongWord;
    nExploreItemIconOffsetX, nExploreItemIconOffsetY: Integer;
    boShowValueItemEffect: Boolean;
    dwValueItemEffectIndex, dwValueItemEffectCount, dwValueItemEffectPlayTime: LongWord;
    nValueItemEffectOffsetX, nValueItemEffectOffsetY: Integer;
    sAttackModeTexts: array[0..7] of string[40];
    sExpAddHintText, sNGExpAddHintText: string[60];
    nPivateClientKey3: LongWord;
    nNPCMsgDlgTextOffsetX, nNPCMsgDlgTextOffsetY: Integer;
    nAuctionBroadcastDlgX, nAuctionBroadcastDlgY: Integer;
    UpdateStateDlgHorzAlign: TAlignment;
    UpdateStateDlgVertAlign: TVerticalAlignment;
    UpdateStateDlgOffsetX, UpdateStateDlgOffsetY: Integer;
    sElementNewPropertyTexts: array[0..24] of string[80];
    sHumPropertyGroupCaption: array[0..6] of string[40];
    sItemHintFluteStoneText, sItemHintNoFluteStoneText: string[80];
    nItemHintFluteStoneColor, nItemHintNoFluteStoneColor: Integer;
    nUserHairOffsetX, nUserHairOffsetY: Integer;
    nOtherUserHairOffsetX, nOtherUserHairOffsetY: Integer;
    nHeroUserHairOffsetX, nHeroUserHairOffsetY: Integer;
    nUserHairOffsetX2, nUserHairOffsetY2: Integer;
    nOtherUserHairOffsetX2, nOtherUserHairOffsetY2: Integer;
    nHeroUserHairOffsetX2, nHeroUserHairOffsetY2: Integer;
    boNoMoveNewChrDlg, boSaveMagicIconPosition: Boolean;
    boDisableDrogMagicIcon, boDisableShowFireHitCDTime: Boolean;
    boItemHintNoShowZeroValue: Boolean;
    nMaxClientCount: Integer;
    boWaitStart, boEnableCtrlZ, boShowProgressOnRun: Boolean;
    boShowLoadResProgress, boPlayOldVerSound, boShowUrlVerNotEqual: Boolean;
    sShowUrlVerNotEqual: string[99];
    wUpdateThreadCount, wUpdateQueueCount: Word;
    sGameLoginVersion: string[10];
    OtherHintAlignment: TAlignment;
    ItemHintConfig: array[0..13] of TItemHintInfoData;
    ItemHintTextConfig: array[0..207] of TItemHintTextInfoData;
    nLoginMode: Byte;
""";
    private const string HintSchema = """
    Index: Byte;
    PropertyType: Byte;
    ShowSpliter: Boolean;
    HintWindow: Byte;
    ShowNormalHint: Boolean;
    Alignment: TAlignment;
    Color: TColor;
    ShowText: string[80];
""";
    private const string HintTextSchema = """
    Alignment: TAlignment;
    Text: string[80];
""";
    private static readonly Encoding Ansi = CreateAnsiEncoding();
    private static readonly ConfigLayout Layout = ConfigLayout.Create();

    public static uint ClientDataCrc(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty) return 0;
        uint crc = 0xDBC66688u ^ 0xFFFFFFFFu;
        foreach (byte value in data)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }
        return crc ^ 0xFFFFFFFFu;
    }

    /// <summary>
    /// Builds/saves Client.dat. Pass the executable's CLIENTDATATEMPLATE RCDATA bytes
    /// to preserve prebuilt UI sections; without them a zeroed record and payload are used.
    /// </summary>
    public static byte[] CreateClientDataFile(string outputFileName, string iniFileName, ReadOnlyMemory<byte>? clientDataTemplate = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(outputFileName);
        ArgumentException.ThrowIfNullOrWhiteSpace(iniFileName);
        var config = new ConfigImage(new byte[Layout.Size]);
        using var payload = new MemoryStream();
        byte[] template = clientDataTemplate?.ToArray() ?? Array.Empty<byte>();
        if (template.Length >= Layout.Size)
        {
            payload.Write(template, 0, template.Length - Layout.Size);
            byte[] encryptedConfig = template.AsSpan(template.Length - Layout.Size, Layout.Size).ToArray();
            UnitDes.DecryptDes(encryptedConfig, Ansi.GetBytes("3230393649")).CopyTo(config.Bytes, 0);
            payload.SetLength(template.Length - Layout.Size);
        }

        var ini = IniDocument.Load(iniFileName, Ansi);
        string baseDirectory = Path.GetDirectoryName(Path.GetFullPath(iniFileName)) ?? Environment.CurrentDirectory;
        ReadInitialSettings(config, ini);
        ReadModernSettings(config, ini);
        ReadAnimationSettings(config, ini);
        ReadLocalizedSettings(config, ini);
        string guiIniPath = Path.Combine(baseDirectory, "GUI_Config.ini");
        if (File.Exists(guiIniPath))
        {
            var guiIni = IniDocument.Load(guiIniPath, Ansi);
            for (int i = 0; i < 5; i++) config.SetText($"NewUiFileNames[{i}]", guiIni.ReadString($"NewUI{i + 1}_PAK", "FileName", config.GetText($"NewUiFileNames[{i}]")));
        }

        string IniFile(string key, string fallback) => ResolveConfigFileName(iniFileName, ini.ReadString("Setup", key, fallback));
        AppendIfConfiguredFile(payload, IniFile("背景图片", ""), config, "nBackBmpOffSet", "nBackBmpSize", "nBackBmpCrc");
        AppendIfConfiguredFile(payload, IniFile("游戏光标", ""), config, "nCursorDefOffset", "nCursorDefSize", "nCursorDefCrc");
        AppendIfConfiguredFile(payload, IniFile("镶嵌光标", ""), config, "nCursorMountOffset", "nCursorMountSize", "nCursorMountCrc");
        AppendIfConfiguredFile(payload, IniFile("拆卸光标", ""), config, "nCursorUnmountOffset", "nCursorUnmountSize", "nCursorUnmountCrc");
        AppendCompressedFile(payload, IniFile("必备插件文件", ""), config, "nPlugFileOffset", "nPlugFileSize");
        AppendOptionalConfig(payload, ini, config, "集成怪物配置", "怪物配置文件", "nCustomMonsterConfigOffset", "nCustomMonsterConfigSize");
        AppendOptionalConfig(payload, ini, config, "集成技能配置", "技能配置文件", "nCustomMagicConfigOffset", "nCustomMagicConfigSize");
        AppendOptionalConfig(payload, ini, config, "集成NPC配置", "NPC配置文件", "nCustomNpcConfigOffset", "nCustomNpcConfigSize");
        AppendRaw(payload, NumberedSectionText(ini, "GJUseItems"), config, "nCustomProtectItemsOffset", "nCustomProtectItemsSize");
        AppendRaw(payload, NumberedSectionText(ini, "BossList"), config, "nCustomBossListOffset", "nCustomBossListSize");
        AppendOptionalConfig(payload, ini, config, "集成物品备注", "物品备注文件", "nItemDescListOffset", "nItemDescListSize");
        AppendOptionalConfig(payload, ini, config, "集成顶行物品备注", "顶行物品备注文件", "nItemDescTopListOffset", "nItemDescTopListSize");
        AppendOptionalConfig(payload, ini, config, "集成内挂捡起物品", "内挂捡起物品文件", "nFilterItemListOffset", "nFilterItemListSize");
        AppendOptionalConfig(payload, ini, config, "集成套装备注", "套装备注文件", "nTZItemDescListOffset", "nTZItemDescListSize");
        AppendOptionalConfig(payload, ini, config, "集成神佑备注", "神佑备注文件", "nGodBlessItemsOffset", "nGodBlessItemsSize");
        AppendIfExists(payload, Path.Combine(baseDirectory, "Data.txt"), config, "nDataFileOffSet", "nDataFileSize");
        AppendIfExists(payload, Path.Combine(baseDirectory, "Map.txt"), config, "nMapFileOffSet", "nMapFileSize");
        AppendIfExists(payload, Path.Combine(baseDirectory, "Wav.txt"), config, "nWavFileOffSet", "nWavFileSize");

        if (new[] { "Wil.txt", "Wzl.txt", "Pak.txt" }.Any(f => File.Exists(Path.Combine(baseDirectory, f))))
            AppendCompressed(payload, Ansi.GetBytes(RuleFilesText(baseDirectory)), config, "nImageFileOffSet", "nImageFileSize");
        string pluginDir = Path.Combine(baseDirectory, "补丁文件夹", "Plugin");
        if (Directory.Exists(pluginDir))
        {
            string[] names = Directory.EnumerateFiles(pluginDir).Select(Path.GetFileName).Where(n => n is not null).Cast<string>().ToArray();
            AppendCompressed(payload, Ansi.GetBytes(names.Length == 0 ? "" : string.Join("\r\n", names) + "\r\n"), config, "nPlugFileNameOffSet", "nPlugFileNameSize");
        }

        config.SetInt32("nSize", checked((int)payload.Length));
        config.SetUInt32("nCrc", payload.Length == 0 ? 0 : ClientDataCrc(payload.GetBuffer().AsSpan(0, checked((int)payload.Length))));
        payload.Position = payload.Length;
        payload.Write(UnitDes.EncryptDes(config.Bytes, Ansi.GetBytes("3230393649")));
        byte[] result = payload.ToArray();
        string fullOutput = Path.GetFullPath(outputFileName);
        Directory.CreateDirectory(Path.GetDirectoryName(fullOutput)!);
        File.WriteAllBytes(fullOutput, result);
        return result;
    }

    private static void ReadInitialSettings(ConfigImage c, IniDocument i)
    {
        const string s = "Setup";
        c.SetText("sGamePlanName", i.ReadString(s, "补丁文件", "NewopUI.Pak")); c.SetText("sResourcesDir", i.ReadString(s, "Resources目录", "Resources")); c.SetText("sRunGatePassWord", i.ReadString(s, "RunGatePassword", "GxxM2"));
        c.SetBool("boChangeSrceenBitCount", i.ReadBool(s, "ChangeSrceenBitCount", false)); c.SetBool("boShowOpenDoor", i.ReadBool(s, "ShowOpenDoor", true)); c.SetBool("boShow1024", i.ReadBool(s, "Show1024", true)); c.SetBool("boWindowBiMaximize", i.ReadBool(s, "WindowBiMaximize", false));
        c.SetBool("boShowVersion", i.ReadBool(s, "ShowVersion", true)); c.SetBool("boShowHealthNotice", i.ReadBool(s, "ShowHealthNotice", true)); c.SetBool("boBottomLevelTextUseSystemDef", i.ReadBool(s, "BottomLevelTextUseSystemDef", true)); c.SetBool("boWaitStart", i.ReadBool(s, "WaitStart", true)); c.SetBool("boEnableCtrlZ", i.ReadBool(s, "EnableCtrlZ", true));
        c.SetBool("boShowProgressOnRun", i.ReadBool(s, "ShowProgressOnRun", false)); c.SetBool("boShowLoadResProgress", i.ReadBool(s, "ShowLoadResProgress", true)); c.SetBool("boPlayOldVerSound", i.ReadBool(s, "PlayOldVerSound", true)); c.SetUInt16("wUpdateThreadCount", unchecked((ushort)i.ReadInt(s, "UpdateThreadCount", 6))); c.SetUInt16("wUpdateQueueCount", unchecked((ushort)i.ReadInt(s, "UpdateQueueCount", 1))); c.SetText("sGameLoginVersion", i.ReadString(s, "版本号", "2021-11-08"));
        for (int n = 0; n < 96; n++) c.SetBool($"ClientConfigs[{n}]", i.ReadBool(s, "Checked" + n, false));
    }

    private static void ReadModernSettings(ConfigImage c, IniDocument i)
    {
        const string s = "Setup";
        c.SetText("sGamePlanName", i.ReadString(s, "补丁文件", "NewopUI.Pak")); c.SetText("sResourcesDir", i.ReadString(s, "Resources目录", "Resources"));
        c.SetByte("nLoadResourcesOrder", (byte)Math.Clamp(i.ReadInt(s, "LoadResourcesOrder", c.GetByte("nLoadResourcesOrder")), 0, 4)); c.SetBool("boCustomConfigDlg", i.ReadBool(s, "CustomConfigDlg", c.GetBool("boCustomConfigDlg")));
        foreach ((string field, string key, int fallback) v in new[] { ("nGoodNumOffsetX", "GoodNumOffsetX", 0), ("nGoodNumOffsetY", "GoodNumOffsetY", 0), ("nChatTopButtonXSpace", "ChatTopButtonXSpace", 29), ("nChatTopButtonYSpace", "ChatTopButtonYSpace", 0), ("nLeftButtonXSpace", "LeftButtonXSpace", 0), ("nLeftButtonYSpace", "LeftButtonYSpace", 20), ("nHealthNumberSelfOffset", "HealthNumberSelfOffset", 0), ("nHealthNumberHumOffset", "HealthNumberHumOffset", 0) }) c.SetInt32(v.field, i.ReadInt(s, v.key, v.fallback));
        c.SetInt32("nChatMemoItemFColor", i.ReadInt(s, "ChatMemoItemFColor", c.GetInt32("nChatMemoItemFColor"))); c.SetInt32("nChatMemoItemBColor", i.ReadInt(s, "ChatMemoItemBColor", c.GetInt32("nChatMemoItemBColor")));
        foreach ((string field, string key, bool fallback) v in new[] { ("boChatTopButtonNoMove", "ChatTopButtonNoMove", false), ("boLeftButtonNoMove", "LeftButtonNoMove", false), ("boDefShowStateWinEx", "DefShowStateWinEx", false), ("boHPPercentShow", "HPPercentShow", false), ("boMPPercentShow", "MPPercentShow", false), ("boChatSayItemHideClose", "ChatSayItemHideClose", false), ("boOverLapItemNumOldShow", "OverLapItemNumOldShow", false), ("boHealthNumberSeparate", "HealthNumberSeparate", false), ("boShowUrlVerNotEqual", "允许弹出网页", false) }) c.SetBool(v.field, i.ReadBool(s, v.key, v.fallback));
        c.SetText("sShowUrlVerNotEqual", i.ReadString(s, "弹出网页", "")); c.SetText("sGameLoginVersion", i.ReadString(s, "版本号", "2021-11-08")); c.SetInt32("nMaxClientCount", i.ReadInt(s, "多开数量", 6)); c.SetByte("OtherHintAlignment", (byte)Math.Clamp(i.ReadInt(s, "OtherHintAlignment", 0), 0, 2)); c.SetByte("nLoginMode", (byte)Math.Clamp(i.ReadInt(s, "LoginMode", 0), 0, 255)); c.SetBool("ClientConfigs_Ex[0]", i.ReadBool(s, "CheckedEx0", false));
        for (int n = 0; n < 5; n++) c.SetUInt32($"HumManuallyCustomHits[{n}]", unchecked((uint)i.ReadInt(s, "HumManuallyCustomHits" + n, 0)));
    }

    private static void ReadAnimationSettings(ConfigImage c, IniDocument i)
    {
        const string s = "Setup";
        c.SetBool("boShowAniStarImage", i.ReadBool(s, "ShowAniStarImage", false));
        SetInt(c, i, "nShowAniStarImageIndex", "ShowAniStarImageIndex", 0); SetInt(c, i, "nShowAniStarImageCount", "ShowAniStarImageCount", 0); SetInt(c, i, "nShowAniStarImageIncSpacing", "ShowAniStarImageIncSpacing", 0); SetInt(c, i, "nShowAniStarImagePlayTime", "ShowAniStarImagePlayTime", 100);
        c.SetBool("boShowAniBagCompareImg", i.ReadBool(s, "ShowAniBagCompareImg", false)); SetInt(c, i, "nShowAniBagCompareImgIndex", "ShowAniBagCompareImgIndex", 0); SetInt(c, i, "nShowAniBagCompareImgCount", "ShowAniBagCompareImgCount", 0); SetInt(c, i, "nShowAniBagCompareImgPlayTime", "ShowAniBagCompareImgPlayTime", 100); SetInt(c, i, "nEquipmentImgOffsetX", "EquipmentImgOffsetX", 0); SetInt(c, i, "nEquipmentImgOffsetY", "EquipmentImgOffsetY", 0);
        c.SetBool("boCustomActorSimpleShow", i.ReadBool(s, "CustomActorSimpleShow", false)); SetInt(c, i, "nSimpleActorRace", "SimpleActorRace", 83); SetInt(c, i, "nSimpleActorRaceImg", "SimpleActorRaceImg", 18); SetInt(c, i, "nSimpleActorAppr", "SimpleActorAppr", 27);
        c.SetBool("boCustomHuamSimpleShow", i.ReadBool(s, "CustomHuamSimpleShow", false));
        for (int n = 0; n < 3; n++) { SetInt(c, i, $"nSimpleDressShapeArr[{n}]", "SimpleDressShape" + n, c.GetInt32($"nSimpleDressShapeArr[{n}]")); SetInt(c, i, $"nSimpleWeaponShapeArr[{n}]", "SimpleWeaponShape" + n, c.GetInt32($"nSimpleWeaponShapeArr[{n}]")); }
        c.SetBool("boCustomBBSimpleShow", i.ReadBool(s, "CustomBBSimpleShow", false)); SetInt(c, i, "nSimpleBBRace", "SimpleBBRace", 83); SetInt(c, i, "nSimpleBBRaceImg", "SimpleBBRaceImg", 18); SetInt(c, i, "nSimpleBBAppr", "SimpleBBAppr", 27);
        c.SetBool("boShowExploreItemIcon", i.ReadBool(s, "ShowExploreItemIcon", false)); c.SetByte("btExploreItemIconShowType", (byte)Math.Clamp(i.ReadInt(s, "ExploreItemIconShowType", 0), 0, 255));
        SetUInt(c, i, "dwExploreItemIconIndex", "ExploreItemIconIndex", 0); SetUInt(c, i, "dwExploreItemIconCount", "ExploreItemIconCount", 0); SetUInt(c, i, "dwExploreItemIconPlayTime", "ExploreItemIconPlayTime", 80); SetInt(c, i, "nExploreItemIconOffsetX", "ExploreItemIconOffstX", 0); SetInt(c, i, "nExploreItemIconOffsetY", "ExploreItemIconOffstY", 0);
        c.SetBool("boShowValueItemEffect", i.ReadBool(s, "ShowValueItemEffect", false)); SetUInt(c, i, "dwValueItemEffectIndex", "ValueItemEffectIndex", 0); SetUInt(c, i, "dwValueItemEffectCount", "ValueItemEffectCount", 0); SetUInt(c, i, "dwValueItemEffectPlayTime", "ValueItemEffectPlayTime", 80); SetInt(c, i, "nValueItemEffectOffsetX", "ValueItemEffectOffsetX", 0); SetInt(c, i, "nValueItemEffectOffsetY", "ValueItemEffectOffsetY", 0);
        for (int n = 0; n < 8; n++) c.SetText($"sAttackModeTexts[{n}]", i.ReadString(s, "AttackModeText" + (n + 1), c.GetText($"sAttackModeTexts[{n}]")));
        c.SetText("sExpAddHintText", i.ReadString(s, "ExpAddHintText", c.GetText("sExpAddHintText"))); c.SetText("sNGExpAddHintText", i.ReadString(s, "NGExpAddHintText", c.GetText("sNGExpAddHintText")));
        foreach (string f in new[] { "nNPCMsgDlgTextOffsetX", "nNPCMsgDlgTextOffsetY", "nAuctionBroadcastDlgX", "nAuctionBroadcastDlgY" }) c.SetInt32(f, i.ReadInt(s, f, 0));
        c.SetByte("UpdateStateDlgHorzAlign", (byte)Math.Clamp(i.ReadInt(s, "UpdateStateDlgHorzAlign", 1), 0, 2)); c.SetByte("UpdateStateDlgVertAlign", (byte)Math.Clamp(i.ReadInt(s, "UpdateStateDlgVertAlign", 0), 0, 2)); c.SetInt32("UpdateStateDlgOffsetX", i.ReadInt(s, "UpdateStateDlgOffsetX", -10)); c.SetInt32("UpdateStateDlgOffsetY", i.ReadInt(s, "UpdateStateDlgOffsetY", 10));
    }

    private static void ReadLocalizedSettings(ConfigImage c, IniDocument i)
    {
        const string s = "Setup";
        for (int n = 0; n < 25; n++) c.SetText($"sElementNewPropertyTexts[{n}]", i.ReadString(s, "ElementNewPropertyText" + (n + 1), c.GetText($"sElementNewPropertyTexts[{n}]")));
        for (int n = 0; n < 7; n++) c.SetText($"sHumPropertyGroupCaption[{n}]", i.ReadString(s, "HumPropertyGroupCaption" + (n + 1), c.GetText($"sHumPropertyGroupCaption[{n}]")));
        foreach (string f in new[] { "sItemHintFluteStoneText", "sItemHintNoFluteStoneText" }) c.SetText(f, i.ReadString(s, f, c.GetText(f)));
        foreach (string f in new[] { "nItemHintFluteStoneColor", "nItemHintNoFluteStoneColor" }) c.SetInt32(f, i.ReadInt(s, f, c.GetInt32(f)));
        foreach (string f in new[] { "nUserHairOffsetX", "nUserHairOffsetY", "nOtherUserHairOffsetX", "nOtherUserHairOffsetY", "nHeroUserHairOffsetX", "nHeroUserHairOffsetY", "nUserHairOffsetX2", "nUserHairOffsetY2", "nOtherUserHairOffsetX2", "nOtherUserHairOffsetY2", "nHeroUserHairOffsetX2", "nHeroUserHairOffsetY2" }) c.SetInt32(f, i.ReadInt(s, f, 0));
        foreach ((string f, string key, bool fallback) v in new[] { ("boNoMoveNewChrDlg", "NoMoveNewChrDlg", false), ("boSaveMagicIconPosition", "SaveMagicIconPosition", true), ("boDisableDrogMagicIcon", "DisableDrogMagicIcon", false), ("boDisableShowFireHitCDTime", "DisableShowFireHitCDTime", false), ("boItemHintNoShowZeroValue", "ItemHintNoShowZeroValue", false) }) c.SetBool(v.f, i.ReadBool(s, v.key, v.fallback));
        c.SetText("ItemHintConfig[5].ShowText", i.ReadString(s, "ItemHintBaseGroupText", c.GetText("ItemHintConfig[5].ShowText"))); c.SetInt32("ItemHintConfig[5].Color", i.ReadInt(s, "ItemHintBaseGroupColor", c.GetInt32("ItemHintConfig[5].Color")));
        c.SetText("ItemHintConfig[6].ShowText", i.ReadString(s, "ItemHintFluteCountText", c.GetText("ItemHintConfig[6].ShowText"))); c.SetInt32("ItemHintConfig[6].Color", i.ReadInt(s, "ItemHintFluteCountColor", c.GetInt32("ItemHintConfig[6].Color")));
        c.SetText("ItemHintConfig[7].ShowText", i.ReadString(s, "ItemHintElementsGroupText", c.GetText("ItemHintConfig[7].ShowText"))); c.SetInt32("ItemHintConfig[7].Color", i.ReadInt(s, "ItemHintElementsGroupColor", c.GetInt32("ItemHintConfig[7].Color")));
        c.SetText("ItemHintConfig[9].ShowText", i.ReadString(s, "ItemHintInsuranceText", c.GetText("ItemHintConfig[9].ShowText"))); c.SetInt32("ItemHintConfig[9].Color", i.ReadInt(s, "ItemHintInsuranceColor", c.GetInt32("ItemHintConfig[9].Color")));
        c.SetText("ItemHintConfig[10].ShowText", i.ReadString(s, "ItemHintItemFromText", c.GetText("ItemHintConfig[10].ShowText"))); c.SetInt32("ItemHintConfig[10].Color", i.ReadInt(s, "ItemHintItemFromColor", c.GetInt32("ItemHintConfig[10].Color")));
        c.SetText("ItemHintConfig[12].ShowText", i.ReadString(s, "ItemHintTZGroupText", c.GetText("ItemHintConfig[12].ShowText"))); c.SetInt32("ItemHintConfig[12].Color", i.ReadInt(s, "ItemHintTZGroupColor", c.GetInt32("ItemHintConfig[12].Color")));
    }

    private static void SetInt(ConfigImage c, IniDocument i, string field, string key, int fallback) => c.SetInt32(field, i.ReadInt("Setup", key, fallback));
    private static void SetUInt(ConfigImage c, IniDocument i, string field, string key, uint fallback) => c.SetUInt32(field, unchecked((uint)i.ReadInt("Setup", key, unchecked((int)fallback))));
    private static ushort ClampU16(int value) => (ushort)Math.Clamp(value, 0, ushort.MaxValue);

    private static void AppendOptionalConfig(MemoryStream payload, IniDocument ini, ConfigImage config, string enabledKey, string fileKey, string offset, string size)
    {
        if (ini.ReadBool("Setup", enabledKey, false)) AppendCompressedFile(payload, ResolveConfigFileName(ini.FileName, ini.ReadString("Setup", fileKey, "")), config, offset, size);
        else config.SetInt32(size, 0); // Original preserves the prior offset while clearing size.
    }

    private static void AppendIfConfiguredFile(MemoryStream payload, string path, ConfigImage config, string offset, string size, string? crc = null)
    {
        if (!string.IsNullOrEmpty(path) && File.Exists(path)) AppendCompressedFile(payload, path, config, offset, size, crc);
    }

    private static void AppendIfExists(MemoryStream payload, string path, ConfigImage config, string offset, string size)
    {
        if (File.Exists(path)) AppendCompressedFile(payload, path, config, offset, size);
    }

    private static void AppendCompressedFile(MemoryStream payload, string fileName, ConfigImage config, string offset, string size, string? crc = null)
    {
        config.SetInt32(offset, checked((int)payload.Length)); config.SetInt32(size, 0);
        if (string.IsNullOrEmpty(fileName) || !File.Exists(fileName)) return;
        byte[] bytes = File.ReadAllBytes(fileName);
        if (crc is not null && bytes.Length > 0) config.SetUInt32(crc, ClientDataCrc(bytes));
        AppendCompressed(payload, bytes, config, offset, size);
    }

    private static void AppendCompressed(MemoryStream payload, byte[] bytes, ConfigImage config, string offset, string size)
    {
        config.SetInt32(offset, checked((int)payload.Length)); config.SetInt32(size, 0);
        if (bytes.Length == 0) return;
        using var compressed = new MemoryStream();
        // Delphi CompressBuf and .NET ZLibStream both use zlib-wrapped DEFLATE.
        // Exact compressed bytes can vary with compressor implementation/version.
        using (var compressor = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true)) compressor.Write(bytes);
        payload.Write(compressed.GetBuffer(), 0, checked((int)compressed.Length));
        config.SetInt32(size, checked((int)compressed.Length));
    }

    private static void AppendRaw(MemoryStream payload, string text, ConfigImage config, string offset, string size)
    {
        byte[] bytes = Ansi.GetBytes(text); config.SetInt32(offset, checked((int)payload.Length)); config.SetInt32(size, bytes.Length); payload.Write(bytes);
    }

    private static string NumberedSectionText(IniDocument ini, string section)
    {
        int count = Math.Max(0, ini.ReadInt(section, "Count", 0));
        string[] lines = new string[count];
        for (int n = 0; n < count; n++) lines[n] = ini.ReadString(section, n.ToString(CultureInfo.InvariantCulture), "");
        return lines.Length == 0 ? "" : string.Join("\r\n", lines) + "\r\n";
    }

    private static string RuleFilesText(string dir)
    {
        var all = new List<string>();
        foreach (string name in new[] { "Wil.txt", "Wzl.txt", "Pak.txt" })
        {
            string path = Path.Combine(dir, name); if (!File.Exists(path)) continue;
            List<string> lines = ReadLines(path);
            if (name.Equals("Pak.txt", StringComparison.OrdinalIgnoreCase))
                for (int n = 0; n < lines.Count; n++)
                {
                    int separator = lines[n].IndexOf('|');
                    if (separator >= 0 && separator + 1 < lines[n].Length) lines[n] = lines[n][..(separator + 1)] + EncryptPakPassword(lines[n][(separator + 1)..]);
                }
            all.AddRange(lines);
        }
        return all.Count == 0 ? "" : string.Join("\r\n", all) + "\r\n";
    }

    private static List<string> ReadLines(string path)
    {
        string text = Ansi.GetString(File.ReadAllBytes(path));
        string[] lines = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n');
        if (lines.Length > 0 && lines[^1].Length == 0) Array.Resize(ref lines, lines.Length - 1);
        return lines.ToList();
    }

    private static string EncryptPakPassword(string password)
    {
        byte[] plain = Ansi.GetBytes(password); if (plain.Length == 0) return "";
        byte[] blob = new byte[296];
        Span<uint> key1 = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(blob.AsSpan(0, 128));
        Span<byte> chain1 = blob.AsSpan(128, 20);
        Span<uint> key2 = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(blob.AsSpan(148, 128));
        Span<byte> chain2 = blob.AsSpan(276, 20);
        UnitDes.GetKeyDataPak(plain, chain1, key1); UnitDes.GetKeyData(plain, chain2, key2);
        return Encode6Bit(UnitDes.EncryptDes(blob, new byte[] { 10, 11, 2, 9, 2, 1, 12, 32, 1, 9, 5, 230, 211, 190 }));
    }

    private static string Encode6Bit(ReadOnlySpan<byte> value)
    {
        var result = new StringBuilder((value.Length * 4 + 2) / 3); int at = 0;
        while (at + 2 < value.Length)
        {
            byte a = value[at++], b = value[at++], c = value[at++]; result.Append((char)(((a >> 2) & 63) + 60)); result.Append((char)((((a << 4) | (b >> 4)) & 63) + 60)); result.Append((char)((((b << 2) | (c >> 6)) & 63) + 60)); result.Append((char)((c & 63) + 60));
        }
        int remain = value.Length - at;
        if (remain == 1) { byte a = value[at]; result.Append((char)(((a >> 2) & 63) + 60)); result.Append((char)((((a & 3) << 4) & 63) + 60)); }
        else if (remain == 2) { byte a = value[at], b = value[at + 1]; result.Append((char)(((a >> 2) & 63) + 60)); result.Append((char)((((a << 4) | (b >> 4)) & 63) + 60)); result.Append((char)(((b << 2) & 63) + 60)); }
        return result.ToString();
    }

    private static string ResolveConfigFileName(string iniFile, string value)
    {
        value = value.Trim(); if (value.Length == 0) return "";
        return Path.GetFullPath(Path.IsPathRooted(value) ? value : Path.Combine(Path.GetDirectoryName(Path.GetFullPath(iniFile)) ?? "", value));
    }

    private static Encoding CreateAnsiEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        // Delphi's default AnsiString/TIniFile conversion uses the Windows system ACP,
        // independent of a managed thread's current culture.
        int codePage = OperatingSystem.IsWindows()
            ? checked((int)GetACP())
            : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        return Encoding.GetEncoding(codePage);
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetACP();

    private sealed class IniDocument
    {
        private readonly Dictionary<string, Dictionary<string, string>> _data = new(StringComparer.OrdinalIgnoreCase);
        private IniDocument(string fileName) => FileName = fileName;
        public string FileName { get; }
        public static IniDocument Load(string path, Encoding encoding)
        {
            var ini = new IniDocument(path); if (!File.Exists(path)) return ini; string section = "";
            string text = encoding.GetString(File.ReadAllBytes(path));
            foreach (string raw in text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n').Split('\n'))
            {
                string line = raw.Trim(); if (line.Length == 0 || line[0] is ';' or '#') continue;
                if (line[0] == '[' && line[^1] == ']') { section = line[1..^1].Trim(); continue; }
                int equals = line.IndexOf('='); if (equals < 0) continue;
                if (!ini._data.TryGetValue(section, out var values)) ini._data.Add(section, values = new(StringComparer.OrdinalIgnoreCase));
                values[line[..equals].Trim()] = line[(equals + 1)..].Trim();
            }
            return ini;
        }
        public string ReadString(string section, string key, string fallback) => _data.TryGetValue(section, out var values) && values.TryGetValue(key, out string? value) ? value : fallback;
        public bool ReadBool(string section, string key, bool fallback)
        {
            string value = ReadString(section, key, fallback ? "True" : "False"); if (bool.TryParse(value, out bool parsed)) return parsed;
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int integer) ? integer != 0 : fallback;
        }
        public int ReadInt(string section, string key, int fallback)
        {
            string value = ReadString(section, key, fallback.ToString(CultureInfo.InvariantCulture));
            if (value.StartsWith('$')) return int.TryParse(value.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int hex) ? hex : fallback;
            return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int integer) ? integer : fallback;
        }
    }

    private sealed class ConfigImage
    {
        public ConfigImage(byte[] bytes) { if (bytes.Length != Layout.Size) throw new ArgumentException("Unexpected packed config record size.", nameof(bytes)); Bytes = bytes; }
        public byte[] Bytes { get; }
        private Span<byte> Field(string name)
        {
            if (!Layout.Fields.TryGetValue(name, out FieldLayout field)) throw new ArgumentOutOfRangeException(nameof(name), name, "Unknown Client.dat field.");
            return Bytes.AsSpan(field.Offset, field.Size);
        }
        public void SetBool(string name, bool value) => Field(name)[0] = value ? (byte)1 : (byte)0;
        public bool GetBool(string name) => Field(name)[0] != 0;
        public void SetByte(string name, byte value) => Field(name)[0] = value;
        public byte GetByte(string name) => Field(name)[0];
        public void SetUInt16(string name, ushort value) => BinaryPrimitives.WriteUInt16LittleEndian(Field(name), value);
        public void SetInt32(string name, int value) => BinaryPrimitives.WriteInt32LittleEndian(Field(name), value);
        public int GetInt32(string name) => BinaryPrimitives.ReadInt32LittleEndian(Field(name));
        public void SetUInt32(string name, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(Field(name), value);
        public uint GetUInt32(string name) => BinaryPrimitives.ReadUInt32LittleEndian(Field(name));
        public void SetText(string name, string value)
        {
            Span<byte> field = Field(name); int count = Math.Min(field.Length - 1, Ansi.GetByteCount(value));
            byte[] encoded = Ansi.GetBytes(value); while (count > 0 && count < encoded.Length && IsLeadByte(encoded[count - 1])) count--;
            field[0] = checked((byte)count); encoded.AsSpan(0, count).CopyTo(field[1..]);
        }
        public string GetText(string name) { ReadOnlySpan<byte> field = Field(name); int length = Math.Min(field[0], field.Length - 1); return Ansi.GetString(field.Slice(1, length)); }
    }

    private static bool IsLeadByte(byte value)
    {
        int cp = Ansi.CodePage;
        return (cp == 932 && ((value >= 0x81 && value <= 0x9F) || (value >= 0xE0 && value <= 0xFC))) ||
               (cp == 936 && value >= 0x81 && value <= 0xFE) || (cp == 949 && value >= 0x81 && value <= 0xFE) ||
               (cp == 950 && value >= 0x81 && value <= 0xFE);
    }

    private readonly record struct FieldLayout(int Offset, int Size);
    private sealed class ConfigLayout
    {
        public required Dictionary<string, FieldLayout> Fields { get; init; }
        public required int Size { get; init; }
        public static ConfigLayout Create()
        {
            RecordLayout hint = Parse(HintSchema, packed: false, null);
            RecordLayout hintText = Parse(HintTextSchema, packed: false, null);
            var nested = new Dictionary<string, RecordLayout>(StringComparer.Ordinal) { ["TItemHintInfoData"] = hint, ["TItemHintTextInfoData"] = hintText };
            RecordLayout root = Parse(ConfigSchema, packed: true, nested);
            return new ConfigLayout { Fields = root.Fields, Size = root.Size };
        }
        private static RecordLayout Parse(string schema, bool packed, Dictionary<string, RecordLayout>? nested)
        {
            var fields = new Dictionary<string, FieldLayout>(StringComparer.Ordinal); int offset = 0, maxAlignment = 1;
            foreach (string raw in schema.Split('\n'))
            {
                string line = raw.Trim().TrimEnd(';'); if (line.Length == 0) continue;
                int colon = line.IndexOf(':'); if (colon < 0) continue;
                string[] names = line[..colon].Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
                string type = line[(colon + 1)..].Trim(); int count = 1; bool isArray = false;
                Match array = Regex.Match(type, @"^array\[0\.\.(\d+)\]\s+of\s+(.+)$", RegexOptions.IgnoreCase);
                if (array.Success) { isArray = true; count = int.Parse(array.Groups[1].Value, CultureInfo.InvariantCulture) + 1; type = array.Groups[2].Value.Trim(); }
                int size, alignment = 1; RecordLayout? elementRecord = null; Match shortString = Regex.Match(type, @"^string\[(\d+)\]$", RegexOptions.IgnoreCase);
                if (nested is not null && nested.TryGetValue(type, out RecordLayout? found)) { elementRecord = found; size = found.Size; alignment = found.Alignment; }
                else if (shortString.Success) { size = int.Parse(shortString.Groups[1].Value, CultureInfo.InvariantCulture) + 1; }
                else (size, alignment) = type switch { "Byte" or "Boolean" => (1, 1), "Word" => (2, 2), "Integer" or "Cardinal" or "LongWord" or "TColor" => (4, 4), "TAlignment" => (1, 1), "TVerticalAlignment" => (1, 1), _ => throw new InvalidDataException($"Unknown TConfigClientData type '{type}'.") };
                maxAlignment = Math.Max(maxAlignment, alignment);
                foreach (string name in names)
                {
                    if (isArray)
                    {
                        for (int index = 0; index < count; index++)
                        {
                            if (!packed) offset = Align(offset, alignment);
                            string arrayName = $"{name}[{index}]";
                            if (elementRecord is null) fields.Add(arrayName, new FieldLayout(offset, size));
                            else foreach ((string nestedName, FieldLayout nestedField) in elementRecord.Fields) fields.Add(arrayName + "." + nestedName, new FieldLayout(offset + nestedField.Offset, nestedField.Size));
                            offset += size;
                        }
                    }
                    else
                    {
                        if (!packed) offset = Align(offset, alignment);
                        fields.Add(name, new FieldLayout(offset, size)); offset += size;
                    }
                }
            }
            if (!packed) offset = Align(offset, maxAlignment);
            return new RecordLayout(fields, offset, packed ? 1 : maxAlignment);
        }
        private static int Align(int value, int alignment) => (value + alignment - 1) / alignment * alignment;
        private sealed record RecordLayout(Dictionary<string, FieldLayout> Fields, int Size, int Alignment);
    }
}

