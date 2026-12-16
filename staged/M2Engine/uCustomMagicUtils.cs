#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace GameOfGeeM2.CSharp.M2Engine;

// Enum ordinals are kept identical to the Delphi declarations used by its INI values.
public enum CustomMagicCheckVarType { MoreThan, LessThan, Equal, NotEqual, GreaterEqual, LessEqual }
public enum MagicAttackDecAttribute { AC, MAC, DC, MC, SC, HitPoint, SpeedPoint, AntiMagic, AntiPoison }
public enum MagicProtectAddAttribute { AC, MAC, DC, MC, SC, HitPoint, SpeedPoint, AntiMagic, AntiPoison, NGDamage, NGDefense, HP, MP, MaxHP, MaxMP, Hide }
public enum MagicItemElement { BlastHit, DamageAdd, DamageDec, SpellDamageDec, CloseDefense, DamageRebound, MonDropRate, MaxHPAdd, MaxMPAdd, AngryValueTimAdd, GroupDamageAdd, HuamDropRate, UndropRate, UnParalysis, UnMagicShield, UnRevival, UnPosion, UnTamming, UnFireCross, UnFrozen, UnCobwebWinding, FatalBlowRate, FatalBlowPower, FatalBlowDefense, UnBlastHit }
public enum MagicBreakDefense { HumDefense, MonDefense, HeroDefense, HumMagDefense, MonMagDefense, HeroMagDefense }
public enum CustomMagicNeedItem { None, RedPoison, GreenPoison, Charm, CustomItem }
public enum CustomMagicOperateMode { Attack, Protect }
public enum CustomMagicAttackMode { Near, Far }
// TCustomAttackTarget in Common/Grobal2.pas has six ordinal values. The two
// localized labels below are only the names used by the basic-target UI.
public enum CustomMagicAttackTarget { Single, Group, Line, SwordWide, Direction8, Direction16 }
public enum CustomMagicAttackPowerCalc { DC, MC, SC, FromJob }
public enum CustomMagicSwitchMode { None, Switch, PowerHit }
public enum CustomMagicActionType { Spell, Hit, JumpHit, None, Custom }
public enum CustomMagicSoundType { ManWarr, WomanWarr, UseMagic, MagicFly, MagicExplosion, MagicFail }
public enum CustomMagicPlusLevel { None, Level1To3, Level4To6, Level7To9 }

/// <summary>
/// Managed port of the configuration and registry boundary from
/// M2Engine/uCustomMagicUtils.pas. Delphi's packed client records live in
/// Common/Grobal2.pas and depend on that build's enum and ShortString layout;
/// the byte codec is therefore an explicit host adapter instead of guessed
/// Marshal.StructureToPtr behavior.
/// </summary>
public static class CustomMagicMetadata
{
    public const int MaxCustomMagicLevel = 9;
    public static readonly Guid ClientCustomMagicConfigFlag =
        Guid.Parse("196BE159-E170-41DB-B2F0-35A1D2EBFA8B");

    /// <summary>Returns the active Windows ANSI code page used by Delphi's default text-file I/O.</summary>
    public static Encoding GetDefaultLegacyEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage;
        try
        {
            codePage = OperatingSystem.IsWindows()
                ? checked((int)GetACP())
                : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or
                                  DllNotFoundException or EntryPointNotFoundException or BadImageFormatException or OverflowException)
        {
            return Encoding.Default;
        }

        try
        {
            return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback,
                DecoderFallback.ReplacementFallback);
        }
        catch (ArgumentException)
        {
            return Encoding.Default;
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();

    public static readonly string[] MagicWarrNGOptionNames =
    ["无", "半月弯弓", "烈火剑法", "逐日剑法", "龙影剑法", "刺杀剑术", "开天斩", "双龙斩", "断空斩",
     "自定义技能1", "自定义技能2", "自定义技能3", "自定义技能4", "自定义技能5", "自定义技能6", "自定义技能7", "自定义技能8"];
    public static readonly string[] CustomMagicLevelNames =
    ["无强化", "强化1重", "强化2重", "强化3重", "强化4重", "强化5重", "强化6重", "强化7重", "强化8重", "强化9重", "9重后每重增加"];
    public static readonly string[] MagicPlusLevelNames = ["无强化", "强化1-3重", "强化4-6重", "强化7-9重"];
    public static readonly string[] MagicActionTypeNames = ["魔法动作", "普通砍动作", "跳跃砍动作", "无动作", "自定义动作"];
    public static readonly string[] MagicSoundTypeNames = ["ManWarr", "WomanWarr", "UseMagic", "MagicFly", "MagicExplosion", "MagicFail"];
    public static readonly string[] MagicSwitchModeNames = ["无模式", "开关模式", "攻杀模式"];
    public static readonly string[] CheckVarTypeNames = [">", "<", "=", "<>", ">=", "<="];
    public static readonly string[] MagicNeedItemNames = ["无", "红毒", "绿毒", "符", "自定义物品"];
    public static readonly string[] MagicAttackModeNames = ["近攻", "远攻"];
    public static readonly string[] MagicAttackTargetNames = ["单体", "群体"];
    public static readonly string[] MagicAttackDecAttributesIniNames = ["AC", "MAC", "DC", "MC", "SC", "HitPoint", "SpeedPoint", "AntiMagic", "AntiPoison"];
    public static readonly string[] MagicAttackDecAttributesNames = ["减防御", "减魔御", "减攻击", "减魔法", "减道术", "减准确", "减敏捷", "减魔法躲避", "减毒物躲避"];
    public static readonly string[] MagicProtectAddAttributesIniNames = ["AC", "MAC", "DC", "MC", "SC", "HitPoint", "SpeedPoint", "AntiMagic", "AntiPoison", "NGDamage", "NGDefense", "HP", "MP", "MaxHP", "MaxMP", "Hide"];
    public static readonly string[] MagicProtectAddAttributesNames = ["加防御", "加魔御", "加攻击", "加魔法", "加道术", "加准确", "加敏捷", "加魔法躲避", "加毒物躲避", "加内功伤害", "加内功防御", "单次加HP", "单次加MP", "加MaxHP", "加MaxMP", "加隐身"];
    public static readonly string[] ItemElementsIniNames = ["BlastHit", "DamageAdd", "DamageDec", "SpellDamageDec", "CloseDefense", "DamageRebound", "MonDropRate", "MaxHPAdd", "MaxMPAdd", "AngryValueTimAdd", "GroupDamageAdd", "HuamDropRate", "UndropRate", "UnParalysis", "UnMagicShield", "UnRevival", "UnPosion", "UnTamming", "UnFireCross", "UnFrozen", "UnCobwebWinding", "FatalBlowRate", "FatalBlowPower", "FatalBlowDefense", "UnBlastHit"];
    public static readonly string[] ItemElementsNames = ["暴击几率", "攻击伤害", "伤害吸收", "魔法防御", "忽视防御", "伤害反弹", "怪物爆率", "体力增加", "魔力增加", "怒气恢复", "合击伤害", "人物爆率", "防爆出率", "防止麻痹", "防止护身", "防止复活", "防止全毒", "防止诱惑", "防止火墙", "防止冰冻", "防止蛛网", "致命一击几率", "致命一击伤害", "致命一击防御", "暴击抗性"];
    public static readonly string[] BreakDefenseIniNames = ["BreakHumDefense", "BreakMonDefense", "BreakHeroDefense", "BreakHumMagDefense", "BreakMonMagDefense", "BreakHeroMagDefense"];

    // The Delphi loader only assigns enum-valued INI fields when their ordinal
    // is between Low() and High(); otherwise it retains the existing value.
    private static readonly (string Section, string Key, int MaxOrdinal)[] EnumSettings =
    [
        ("ClientConfig", "MagicSwitchMode", 2),
        ("ClientConfig", "MagicActionType", 4),
        ("ClientConfig", "MagicWarrNGOption", 16),
        ("ServerConfig", "OperateMode", 1),
        ("ServerConfig", "NeedItem", 4),
        ("ServerConfig", "CheckVarType", 5),
        ("ServerConfig", "AttackMode", 1),
        ("ServerConfig", "AttackTarget", 5),
        ("ServerConfig", "AttackPowerCalc", 3)
    ];

    private static readonly (string Key, int MaxOrdinal)[] ClientAttackEnumSettings =
    [
        ("Fly_DrawMode", 1), ("Fly_DirCount", 1), ("FlyEff_DrawMode", 1),
        ("Self_DrawOrder", 1), ("Self_DrawMode", 1), ("Self_DirCalcType", 2), ("Self_DirCount", 1),
        ("SelfKeep_DrawMode", 1), ("FastMove_DrawOrder", 1), ("FastMove_DrawMode", 1),
        ("PreTarget_DrawMode", 1), ("PreTarget_DrawMode2", 1), ("Target_DrawMode", 1),
        ("Target_DrawMode2", 1), ("TargetStatus1_DrawMode", 1), ("TargetStatus2_DrawMode", 1)
    ];

    /// <summary>Creates the source-aligned default values needed before INI overrides.</summary>
    public static MagicIniDocument CreateDefaults()
    {
        var doc = new MagicIniDocument();
        doc.SetBoolean("ClientConfig", "MagicLock", false);
        doc.SetBoolean("ClientConfig", "MagicLockSelf", false);
        doc.SetInteger("ClientConfig", "MagicActionType", 0); // spell default; warrior configs override to matHit
        doc.SetInteger("ClientConfig", "MagicSwitchMode", 0);
        doc.SetBoolean("ClientConfig", "SwitchModeNoClose", false);
        doc.SetInteger("ClientConfig", "MagicActionStartIndex", 0);
        doc.SetInteger("ClientConfig", "MagicActionPlayCount", 0);
        doc.SetInteger("ClientConfig", "MagicActionEmptyCount", 0);
        doc.SetBoolean("ClientConfig", "MagicActionContinue", false);
        doc.SetBoolean("ClientConfig", "MagicAutoOpen", false);
        doc.SetInteger("ClientConfig", "MagicWarrNGOption", 0);
        doc.SetBoolean("ClientConfig", "NotRaiseHand", false);

        for (int level = 0; level < 4; level++)
        {
            string section = "ClientAttack" + level.ToString(CultureInfo.InvariantCulture);
            doc.SetInteger(section, "Icon_File", -1);
            doc.SetInteger(section, "Icon_Index", 0);
            foreach (string sound in MagicSoundTypeNames) doc.SetString(section, sound, string.Empty);
            doc.SetInteger(section, "Fly_File", -1);
            doc.SetInteger(section, "Fly_StartIndex", 0);
            doc.SetInteger(section, "Fly_PlayCount", 0);
            doc.SetInteger(section, "Fly_EmptyCount", 0);
            doc.SetInteger(section, "Fly_PlayTime", 100);
            doc.SetInteger(section, "Fly_DrawMode", 0);
            doc.SetInteger(section, "Fly_DirCount", 0);
            doc.SetBoolean(section, "Fly_CalcDir", true);
            doc.SetBoolean(section, "Fly_FireGunMode", false);
            doc.SetInteger(section, "Fly_LightRange", 0);
            doc.SetInteger(section, "FlyEff_File", -1);
            doc.SetInteger(section, "FlyEff_StartIndex", 0);
            doc.SetInteger(section, "FlyEff_DrawMode", 0);
            SetClientEffectDefaults(doc, section);
        }

        doc.SetInteger("ServerConfig", "OperateMode", 0);
        doc.SetBoolean("ServerConfig", "IsAttackUseNG", false);
        doc.SetBoolean("ServerConfig", "NoChangeDir", false);
        doc.SetBoolean("ServerConfig", "DisableInSafeZone", false);
        doc.SetInteger("ServerConfig", "AttackDelayTime", 500);
        doc.SetInteger("ServerConfig", "UseInterval", 0);
        doc.SetString("ServerConfig", "FailMsg", string.Empty);
        doc.SetString("ServerConfig", "SucceedMsg", string.Empty);
        doc.SetString("ServerConfig", "CloseMsg", string.Empty);
        doc.SetBoolean("ServerConfig", "IsCheckVarValue", false);
        doc.SetInteger("ServerConfig", "NeedItem", 0);
        doc.SetInteger("ServerConfig", "NeedItemCount", 0);
        doc.SetString("ServerConfig", "NeedItemCustomItemName", string.Empty);
        doc.SetBoolean("ServerConfig", "NeedItemUseBagItem", false);
        doc.SetString("ServerConfig", "CheckVarName", string.Empty);
        doc.SetInteger("ServerConfig", "CheckVarType", 0);
        doc.SetInteger("ServerConfig", "CheckVarValue", 0);
        doc.SetInteger("ServerConfig", "CheckVarAdd", 0);
        doc.SetInteger("ServerConfig", "AttackMode", 0);
        doc.SetInteger("ServerConfig", "AttackTarget", 0);
        doc.SetInteger("ServerConfig", "AttackPowerCalc", 0);
        for (int i = 0; i < 11; i++) doc.SetInteger("ServerConfig", "AttackPowerRate_" + i, i == 10 ? 0 : 100);
        doc.SetInteger("ServerConfig", "AttackPowerLineAdd", 0);
        doc.SetInteger("ServerConfig", "AttackPowerUndeadAdd", 0);
        doc.SetInteger("ServerConfig", "AttackNearRange", 1);
        doc.SetInteger("ServerConfig", "AttackGroupRange", 2);
        doc.SetInteger("ServerConfig", "AttackLineWidth", 0);
        doc.SetBoolean("ServerConfig", "EnableAntiMagic", false);
        doc.SetBoolean("ServerConfig", "EnableHitPoint", false);
        doc.SetBoolean("ServerConfig", "AttackTeleportAttack", false);
        doc.SetBoolean("ServerConfig", "IsNoTeleportNoAttack", false);
        doc.SetInteger("ServerConfig", "AttackTeleportRate", 0);
        doc.SetInteger("ServerConfig", "AttackTeleportRushCount", 1);
        doc.SetBoolean("ServerConfig", "AttackTeleportAfterDamage", false);
        foreach (string name in new[] { "AttackTeleportRunHum", "AttackTeleportRunMon", "AttackTeleportRunNpc", "AttackTeleportRunGuard", "AttackTeleportRunObstacle", "AttackTeleportWarDisHumRun", "AttackTeleportCannotRunItem", "AttackTeleportRush" }) doc.SetBoolean("ServerConfig", name, false);

        doc.SetBoolean("CallMonster", "EnabledCallMonster", false);
        doc.SetInteger("CallMonster", "CallMonstersRate", 0);
        doc.SetInteger("CallMonster", "CallMonstersRoyaltySec", 0);
        doc.SetInteger("CallMonster", "CallMonstersLevel", 1);
        for (int i = 0; i < 2; i++) { doc.SetString("CallMonster", "MonsterName" + i, string.Empty); doc.SetInteger("CallMonster", "MonsterNum" + i, 0); }

        for (int i = 0; i <= 10; i++)
        {
            doc.SetBoolean("Additionals", "Checked" + i, false);
            doc.SetInteger("Additionals", "Rate" + i, 3);
            doc.SetInteger("Additionals", "Rate2" + i, 0);
            doc.SetInteger("Additionals", "Time" + i, 3);
            doc.SetInteger("Additionals", "TimeUnit" + i, 0);
            doc.SetInteger("Additionals", "Time2" + i, 0);
        }
        doc.SetInteger("Additionals", "HP0", 3);
        doc.SetBoolean("Additionals", "HighLevel4", false);
        doc.SetInteger("Additionals", "PushedType4", 0);
        doc.SetBoolean("Additionals", "AttackTargetStatus", false);
        doc.SetInteger("Additionals", "AttackTargetStatusTime", 3);
        doc.SetInteger("Additionals", "AttackTargetStatusTimeUnit", 0);
        doc.SetInteger("Additionals", "AttackTargetStatusTime2", 0);
        doc.SetInteger("Additionals", "AttackTargetStatusDelay", 0);
        doc.SetBoolean("Protect", "ProtectAddHPSlow", false);
        doc.SetInteger("Protect", "ProtectAddHpSlowCount", 0);
        doc.SetBoolean("Protect", "ProtectTargetStatus", false);
        doc.SetInteger("Protect", "ProtectTargetStatusTime", 3);
        doc.SetInteger("Protect", "ProtectTargetStatusTimeUnit", 0);
        doc.SetInteger("Protect", "ProtectTargetStatusTime2", 0);
        doc.SetInteger("Protect", "ProtectTargetStatusDelay", 0);
        doc.SetInteger("Protect", "ProtectTargetRange", 3);

        string[] attackHints = ["防御降低%AC1-%AC2，%Time秒", "魔御降低%MAC1-%MAC2，%Time秒", "攻击力降低%DC1-%DC2，%Time秒", "魔法力降低%MC1-%MC2，%Time秒", "道术力降低%SC1-%SC2，%Time秒", "准确降低%Point，%Time秒", "敏捷降低%Point，%Time秒", "魔法躲避降低%Point，%Time秒", "毒物躲避降低%Point，%Time秒"];
        for (int i = 0; i < MagicAttackDecAttributesIniNames.Length; i++)
            SetAttributeDefaults(doc, "Additionals", "AttackSub", MagicAttackDecAttributesIniNames[i], 10, 10, i < 2 ? 60 : 10, attackHints[i]);
        string[] protectHints = ["防御提升%AC1-%AC2，%Time秒", "魔御提升%MAC1-%MAC2，%Time秒", "攻击力提升%DC1-%DC2，%Time秒", "魔法力提升%MC1-%MC2，%Time秒", "道术力提升%SC1-%SC2，%Time秒", "准确提升%Point，%Time秒", "敏捷提升%Point，%Time秒", "魔法躲避提升%Point，%Time秒", "毒物躲避提升%Point，%Time秒", "内功伤害提升%AddNGDamage，%Time秒", "内功防御提升%AddNGDefense，%Time秒", "HP增加%Point", "HP增加%Point", "MaxHP提升%Point，%Time秒", "MaxHP提升%Point，%Time秒", "进入隐身状态，%Time秒"];
        for (int i = 0; i < MagicProtectAddAttributesIniNames.Length; i++)
        {
            string name = MagicProtectAddAttributesIniNames[i];
            int low = i <= 8 ? 10 : 0;
            int high = i <= 8 ? 10 : i is 9 or 10 or 13 or 14 ? 10 : i is 11 or 12 ? 50 : 0;
            int time = i < 2 ? 60 : i <= 8 || i is 9 or 10 or 13 or 14 or 15 ? 10 : 0;
            SetAttributeDefaults(doc, "Protect", "ProtectAdd", name, low, high, time, protectHints[i]);
            if (name == "HP")
            {
                doc.Remove("Protect", "ProtectAddHP2Percent");
                doc.Remove("Protect", "ProtectAddHP2Unit");
                doc.Remove("Protect", "ProtectAddHP2Percent2");
                doc.SetInteger("Protect", "ProtectAddHPPercent", 50);
                doc.SetBoolean("Protect", "ProtectAddHPUnit", false);
                doc.SetInteger("Protect", "ProtectAddHPPercent2", 0);
            }
        }
        for (int i = 0; i < ItemElementsIniNames.Length; i++)
        {
            string name = ItemElementsIniNames[i];
            string attackPrefix = "AttackSub_E_" + name;
            string protectPrefix = "ProtectAdd_E_" + name;
            SetElementDefaults(doc, "Additionals", attackPrefix, ItemElementsNames[i] + "降低%Point, %Time秒");
            SetElementDefaults(doc, "Protect", protectPrefix, ItemElementsNames[i] + "提升%Point, %Time秒");
        }
        foreach (string name in BreakDefenseIniNames)
        {
            doc.SetBoolean("Additionals", name, false);
            doc.SetInteger("Additionals", name + "_Rate", 0);
            doc.SetInteger("Additionals", name + "_RateAdd", 0);
            doc.SetInteger("Additionals", name + "_Value", 0);
            doc.SetInteger("Additionals", name + "_ValueAdd", 0);
        }
        return doc;
    }

    internal static void RetainDefaultsForInvalidEnumOrdinals(MagicIniDocument loaded, MagicIniDocument defaults)
    {
        foreach (var setting in EnumSettings)
            RetainDefaultForInvalidOrdinal(loaded, defaults, setting.Section, setting.Key, setting.MaxOrdinal);

        for (int level = 0; level < 4; level++)
        {
            string section = "ClientAttack" + level.ToString(CultureInfo.InvariantCulture);
            foreach (var setting in ClientAttackEnumSettings)
                RetainDefaultForInvalidOrdinal(loaded, defaults, section, setting.Key, setting.MaxOrdinal);
        }
    }

    private static void RetainDefaultForInvalidOrdinal(MagicIniDocument loaded, MagicIniDocument defaults,
        string section, string key, int maxOrdinal)
    {
        if (!loaded.Contains(section, key)) return;
        int ordinal = loaded.GetInteger(section, key, defaults.GetInteger(section, key));
        if (ordinal < 0 || ordinal > maxOrdinal)
            loaded.SetInteger(section, key, defaults.GetInteger(section, key));
    }

    private static void SetClientEffectDefaults(MagicIniDocument doc, string section)
    {
        foreach (string prefix in new[] { "Self", "SelfKeep", "FastMove", "PreTarget", "Target", "TargetStatus1", "TargetStatus2" })
        {
            doc.SetInteger(section, prefix + "_File", -1);
            doc.SetInteger(section, prefix + "_StartIndex", 0);
            doc.SetInteger(section, prefix + "_PlayCount", 0);
            doc.SetInteger(section, prefix + "_EmptyCount", 0);
            if (prefix is not "TargetStatus1" and not "TargetStatus2")
                doc.SetInteger(section, prefix + "_PlayTime", prefix == "SelfKeep" ? 0 : 100);
            doc.SetInteger(section, prefix + "_DrawMode", 0);
            if (prefix is not "TargetStatus1" and not "TargetStatus2")
                doc.SetInteger(section, prefix + "_LightRange", 0);
        }
        doc.SetBoolean(section, "Self_SyncHumAction", false);
        doc.SetInteger(section, "Self_DrawOrder", 0);
        doc.SetInteger(section, "Self_DirCalcType", 0);
        doc.SetInteger(section, "Self_DirCount", 0);
        doc.SetBoolean(section, "Self_PlayDelayAction", false);
        doc.SetBoolean(section, "Self_PlayFailNoDraw", false);
        doc.SetInteger(section, "SelfKeep_KeepTime", 0);
        doc.SetInteger(section, "SelfKeep_KeepTime2", 0);
        doc.SetInteger(section, "FastMove_DrawOrder", 0);
        doc.SetBoolean(section, "FastMove_CalcDir", false);
        doc.SetBoolean(section, "FastMove_NoHitAction", false);
        doc.SetInteger(section, "PreTarget_StartIndex2", -1);
        doc.SetInteger(section, "PreTarget_DrawMode2", 0);
        doc.SetBoolean(section, "PreTarget_CalcDir", false);
        doc.SetBoolean(section, "PreTarget_LockDraw", false);
        doc.SetInteger(section, "Target_StartIndex2", -1);
        doc.SetInteger(section, "Target_DrawMode2", 0);
        doc.SetBoolean(section, "Target_MultiPlay", false);
        doc.SetBoolean(section, "Target_LockDraw", false);
        doc.SetBoolean(section, "Target_KeepPlay", false);
        doc.SetInteger(section, "Target_KeepTime", 30);
        doc.SetInteger(section, "Target_KeepTime2", 0);
        doc.SetInteger(section, "Target_KeepAttackRange", 0);
        doc.SetBoolean(section, "Target_KeepMultiPlay", false);
        doc.SetInteger(section, "Target_KeepAttackInterval", 5);
        doc.SetInteger(section, "Target_KeepLightRange", 0);
        foreach (string prefix in new[] { "TargetStatus1", "TargetStatus2" })
        {
            doc.SetInteger(section, prefix + "_DrawMode", 0);
            doc.SetBoolean(section, prefix + "_CalcDir", false);
        }
    }

    private static void SetElementDefaults(MagicIniDocument doc, string section, string prefix, string hint)
    {
        doc.SetBoolean(section, prefix, false);
        doc.SetInteger(section, prefix + "Rate", 0);
        doc.SetInteger(section, prefix + "Rate2", 0);
        doc.SetInteger(section, prefix + "Percent", 0);
        doc.SetBoolean(section, prefix + "Unit", false);
        doc.SetInteger(section, prefix + "Percent2", 0);
        doc.SetInteger(section, prefix + "Time", 0);
        doc.SetInteger(section, prefix + "Time2", 0);
        doc.SetBoolean(section, prefix + "Time2Unit", false);
        doc.SetBoolean(section, prefix + "ShowHint", false);
        doc.SetString(section, prefix + "HintText", hint);
    }

    private static void SetAttributeDefaults(MagicIniDocument doc, string section, string prefix, string name, int lowValue, int highValue, int time, string hint)
    {
        string key = prefix + name;
        doc.SetBoolean(section, key, false);
        doc.SetInteger(section, key + "Rate", 0);
        doc.SetInteger(section, key + "Rate2", 0);
        doc.SetInteger(section, key + "1Percent", lowValue);
        doc.SetBoolean(section, key + "1Unit", false);
        doc.SetInteger(section, key + "1Percent2", 0);
        doc.SetInteger(section, key + "2Percent", highValue);
        doc.SetBoolean(section, key + "2Unit", false);
        doc.SetInteger(section, key + "2Percent2", 0);
        doc.SetInteger(section, key + "Time", time);
        doc.SetInteger(section, key + "Time2", 0);
        doc.SetBoolean(section, key + "Time2Unit", false);
        doc.SetBoolean(section, key + "ShowHint", false);
        doc.SetString(section, key + "HintText", hint);
    }
}

/// <summary>INI-backed source configuration, kept as typed text at the boundary to avoid guessing Delphi enum/pointer layout.</summary>
public sealed class MagicIniDocument
{
    private sealed record Line(string Text, string? Section = null, string? Key = null, string? Value = null);
    private readonly List<Line> _lines = new();
    private readonly Dictionary<string, Dictionary<string, string>> _values = new(StringComparer.OrdinalIgnoreCase);

    public IEnumerable<string> Sections => _values.Keys;
    public IEnumerable<KeyValuePair<string, string>> Entries(string section) =>
        _values.TryGetValue(section, out var values) ? values : Enumerable.Empty<KeyValuePair<string, string>>();

    public static MagicIniDocument Load(string fileName, Encoding? encoding = null)
    {
        var doc = new MagicIniDocument();
        if (!File.Exists(fileName)) return doc;
        encoding ??= CustomMagicMetadata.GetDefaultLegacyEncoding();
        string currentSection = string.Empty;
        foreach (string raw in File.ReadAllLines(fileName, encoding))
        {
            string trimmed = TrimDelphiIniWhitespace(raw);
            if (trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.EndsWith("]", StringComparison.Ordinal))
            {
                currentSection = TrimDelphiIniWhitespace(trimmed[1..^1]);
                doc.EnsureSection(currentSection);
                doc._lines.Add(new Line(raw, currentSection));
                continue;
            }
            int split = raw.IndexOf('=');
            if (split <= 0 || trimmed.StartsWith(";", StringComparison.Ordinal))
            {
                doc._lines.Add(new Line(raw));
                continue;
            }
            string key = TrimDelphiIniWhitespace(raw[..split]);
            string value = TrimDelphiIniWhitespace(raw[(split + 1)..]);
            // TMemIniFileEx.ReadString uses TStringList.IndexOfName, which returns
            // the first duplicate key. Retain that value while preserving later
            // duplicate lines in the document for round-trip saves.
            if (!doc.Contains(currentSection, key))
                doc.SetRaw(currentSection, key, value);
            doc._lines.Add(new Line(raw, currentSection, key, value));
        }
        return doc;
    }

    public bool Contains(string section, string key) => _values.TryGetValue(section, out var values) && values.ContainsKey(key);
    public string GetString(string section, string key, string fallback = "") =>
        _values.TryGetValue(section, out var values) && values.TryGetValue(key, out string? value) ? value : fallback;
    public int GetInteger(string section, string key, int fallback = 0) =>
        TryParseDelphiInteger(GetString(section, key), out int value) ? value : fallback;
    public bool GetBoolean(string section, string key, bool fallback = false)
    {
        string raw = GetString(section, key);
        if (TryParseDelphiInteger(raw, out int integer)) return integer != 0;
        // The staged editor writes textual booleans before saving. Keep accepting those
        // values for the managed editing surface while preferring Delphi's numeric INI form.
        return bool.TryParse(raw, out bool value) ? value : fallback;
    }

    private static bool TryParseDelphiInteger(string raw, out int value)
    {
        ReadOnlySpan<char> numeric = raw.AsSpan();
        int nul = numeric.IndexOf('\0');
        if (nul >= 0) numeric = numeric[..nul];
        while (!numeric.IsEmpty && numeric[0] == ' ') numeric = numeric[1..];
        ReadOnlySpan<char> signedNumber = numeric;
        int sign = 1;
        if (numeric.Length > 0 && numeric[0] is '+' or '-')
        {
            if (numeric[0] == '-') sign = -1;
            numeric = numeric[1..];
        }

        bool isHex = false;
        if (numeric.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
        {
            numeric = numeric[2..];
            isHex = true;
        }
        else if (numeric.Length > 0 && (numeric[0] == '$' || numeric[0] is 'x' or 'X'))
        {
            numeric = numeric[1..];
            isHex = true;
        }

        if (isHex && !numeric.IsEmpty && int.TryParse(numeric, NumberStyles.AllowHexSpecifier,
                CultureInfo.InvariantCulture, out int hex))
        {
            value = sign < 0 ? unchecked(-hex) : hex;
            return true;
        }

        return int.TryParse(signedNumber, NumberStyles.AllowLeadingSign,
            CultureInfo.InvariantCulture, out value);
    }

    // Common.IniFilesEx calls SysUtils.Trim on each line and on its key/value
    // substrings. Delphi's Trim removes control characters through U+0020 and
    // leaves Unicode whitespace such as NBSP intact.
    private static string TrimDelphiIniWhitespace(string value)
    {
        int start = 0;
        int end = value.Length - 1;
        while (start <= end && value[start] <= ' ') start++;
        while (end >= start && value[end] <= ' ') end--;
        return start == 0 && end == value.Length - 1 ? value : value.Substring(start, end - start + 1);
    }
    public void SetString(string section, string key, string value) => SetRaw(section, key, value);
    public void SetInteger(string section, string key, int value) => SetRaw(section, key, value.ToString(CultureInfo.InvariantCulture));
    public void SetBoolean(string section, string key, bool value) => SetRaw(section, key, value ? "True" : "False");
    public void Remove(string section, string key)
    {
        if (_values.TryGetValue(section, out var values)) values.Remove(key);
        _lines.RemoveAll(line => line.Section?.Equals(section, StringComparison.OrdinalIgnoreCase) == true && line.Key?.Equals(key, StringComparison.OrdinalIgnoreCase) == true);
    }

    public void FillMissingFrom(MagicIniDocument defaults)
    {
        foreach (string section in defaults.Sections)
            foreach (var entry in defaults.Entries(section))
                if (!Contains(section, entry.Key)) SetRaw(section, entry.Key, entry.Value);
    }

    public void Save(string fileName, Encoding? encoding = null)
    {
        encoding ??= CustomMagicMetadata.GetDefaultLegacyEncoding();
        string? directory = Path.GetDirectoryName(Path.GetFullPath(fileName));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

        // Rewrite touched keys in place, keep comments/order, append defaults not present in the source.
        var written = new HashSet<(string Section, string Key)>(SectionKeyComparer.Instance);
        var output = new List<string>(_lines.Count + 32);
        string currentSection = string.Empty;
        foreach (Line line in _lines)
        {
            if (line.Section is not null && line.Key is null)
            {
                currentSection = line.Section;
                output.Add(line.Text);
                continue;
            }
            if (line.Key is not null)
            {
                currentSection = line.Section ?? currentSection;
                if (written.Add((currentSection, line.Key)))
                {
                    string value = GetString(currentSection, line.Key, line.Value ?? string.Empty);
                    output.Add(line.Key + "=" + value);
                }
                else
                {
                    output.Add(line.Text);
                }
            }
            else output.Add(line.Text);
        }

        foreach (var pair in _values)
        {
            var missing = pair.Value.Where(kv => !written.Contains((pair.Key, kv.Key))).ToArray();
            if (missing.Length == 0) continue;
            if (output.Count > 0 && output[^1].Length != 0) output.Add(string.Empty);
            output.Add("[" + pair.Key + "]");
            foreach (var kv in missing) output.Add(kv.Key + "=" + kv.Value);
        }
        File.WriteAllLines(fileName, output, encoding);
    }

    private void EnsureSection(string section)
    {
        if (!_values.ContainsKey(section)) _values.Add(section, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
    }
    private void SetRaw(string section, string key, string value)
    {
        EnsureSection(section);
        _values[section][key] = value;
    }

    private sealed class SectionKeyComparer : IEqualityComparer<(string Section, string Key)>
    {
        public static readonly SectionKeyComparer Instance = new();
        public bool Equals((string Section, string Key) x, (string Section, string Key) y) =>
            StringComparer.OrdinalIgnoreCase.Equals(x.Section, y.Section) && StringComparer.OrdinalIgnoreCase.Equals(x.Key, y.Key);
        public int GetHashCode((string Section, string Key) obj) =>
            HashCode.Combine(StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Section), StringComparer.OrdinalIgnoreCase.GetHashCode(obj.Key));
    }
}

/// <summary>
/// Port of TCustomMagicConfig. INI setting names from the Delphi unit are retained verbatim;
/// the public document also allows not-yet-modelled game-specific values to round-trip.
/// </summary>
public sealed class CustomMagicConfig
{
    public const string FileExtension = ".ini";
    private readonly string _directory;
    private readonly Encoding _legacyEncoding;
    private bool _isChanged;

    public CustomMagicConfig(string magicName, ushort magicId, bool isMagicWarrior, string customMagicDirectory, Encoding? legacyEncoding = null)
    {
        MagicName = magicName ?? throw new ArgumentNullException(nameof(magicName));
        MagicId = magicId;
        IsMagicWarrior = isMagicWarrior;
        _directory = customMagicDirectory ?? throw new ArgumentNullException(nameof(customMagicDirectory));
        _legacyEncoding = legacyEncoding ?? CustomMagicMetadata.GetDefaultLegacyEncoding();
        Ini = CustomMagicMetadata.CreateDefaults();
        Ini.SetInteger("ClientConfig", "MagicActionType", isMagicWarrior ? 1 : 0);
        Ini.SetString("Additionals", "AttackSubACHintText", "防御降低%AC1-%AC2，%Time秒");
        Ini.SetString("Additionals", "AttackSubMACHintText", "魔御降低%MAC1-%MAC2，%Time秒");
        Ini.SetString("Additionals", "AttackSubDCHintText", "攻击力降低%DC1-%DC2，%Time秒");
        Ini.SetString("Additionals", "AttackSubMCHintText", "魔法力降低%MC1-%MC2，%Time秒");
        Ini.SetString("Additionals", "AttackSubSCHintText", "道术力降低%SC1-%SC2，%Time秒");
        Ini.SetString("Additionals", "AttackSubHitPointHintText", "准确降低%Point，%Time秒");
        Ini.SetString("Additionals", "AttackSubSpeedPointHintText", "敏捷降低%Point，%Time秒");
        Ini.SetString("Additionals", "AttackSubAntiMagicHintText", "魔法躲避降低%Point，%Time秒");
        Ini.SetString("Additionals", "AttackSubAntiPoisonHintText", "毒物躲避降低%Point，%Time秒");
        Ini.SetString("Additionals", "ProtectAddACHintText", "防御提升%AC1-%AC2，%Time秒");
        Ini.SetString("Additionals", "ProtectAddMACHintText", "魔御提升%MAC1-%MAC2，%Time秒");
        Ini.SetString("Additionals", "ProtectAddDCHintText", "攻击力提升%DC1-%DC2，%Time秒");
        Ini.SetString("Additionals", "ProtectAddMCHintText", "魔法力提升%MC1-%MC2，%Time秒");
        Ini.SetString("Additionals", "ProtectAddSCHintText", "道术力提升%SC1-%SC2，%Time秒");
        Ini.SetString("Additionals", "ProtectAddHitPointHintText", "准确提升%Point，%Time秒");
        Ini.SetString("Additionals", "ProtectAddSpeedPointHintText", "敏捷提升%Point，%Time秒");
        Ini.SetString("Additionals", "ProtectAddAntiMagicHintText", "魔法躲避提升%Point，%Time秒");
        Ini.SetString("Additionals", "ProtectAddAntiPoisonHintText", "毒物躲避提升%Point，%Time秒");
        Ini.SetInteger("Additionals", "ProtectAddNGDamage2Percent", 10);
        Ini.SetInteger("Additionals", "ProtectAddNGDamageTime", 10);
        Ini.SetString("Additionals", "ProtectAddNGDamageHintText", "内功伤害提升%AddNGDamage，%Time秒");
        Ini.SetInteger("Additionals", "ProtectAddNGDefense2Percent", 10);
        Ini.SetInteger("Additionals", "ProtectAddNGDefenseTime", 10);
        Ini.SetString("Additionals", "ProtectAddNGDefenseHintText", "内功防御提升%AddNGDefense，%Time秒");
        Ini.SetInteger("Additionals", "ProtectAddHP2Percent", 50);
        Ini.SetString("Additionals", "ProtectAddHPHintText", "HP增加%Point");
        Ini.SetInteger("Additionals", "ProtectAddMP2Percent", 50);
        Ini.SetString("Additionals", "ProtectAddMPHintText", "HP增加%Point");
        Ini.SetInteger("Additionals", "ProtectAddMaxHP2Percent", 10);
        Ini.SetInteger("Additionals", "ProtectAddMaxHPTime", 10);
        Ini.SetString("Additionals", "ProtectAddMaxHPHintText", "MaxHP提升%Point，%Time秒");
        Ini.SetInteger("Additionals", "ProtectAddMaxMP2Percent", 10);
        Ini.SetInteger("Additionals", "ProtectAddMaxMPTime", 10);
        Ini.SetString("Additionals", "ProtectAddMaxMPHintText", "MaxHP提升%Point，%Time秒");
        Ini.SetInteger("Additionals", "ProtectAddHideTime", 10);
        Ini.SetInteger("Additionals", "ProtectAddHideTime2", 0);
        Ini.SetString("Additionals", "ProtectAddHideHintText", "进入隐身状态，%Time秒");
        LoadFromIniFile();
    }

    public string MagicName { get; set; }
    public ushort MagicId { get; }
    public bool IsMagicWarrior { get; set; }
    public bool IsChanged => _isChanged;
    public MagicIniDocument Ini { get; private set; }
    public void SetChanged(bool value = true) => _isChanged = value;

    public string GetString(string section, string key, string fallback = "") => Ini.GetString(section, key, fallback);
    public int GetInteger(string section, string key, int fallback = 0) => Ini.GetInteger(section, key, fallback);
    public bool GetBoolean(string section, string key, bool fallback = false) => Ini.GetBoolean(section, key, fallback);
    public void SetString(string section, string key, string value) { Ini.SetString(section, key, value); SetChanged(); }
    public void SetInteger(string section, string key, int value) { Ini.SetInteger(section, key, value); SetChanged(); }
    public void SetBoolean(string section, string key, bool value) { Ini.SetBoolean(section, key, value); SetChanged(); }

    public string IniFilePath => Path.Combine(_directory, MagicName + FileExtension);

    public void LoadFromIniFile()
    {
        _isChanged = false;
        if (!File.Exists(IniFilePath)) return;
        MagicIniDocument loaded = MagicIniDocument.Load(IniFilePath, _legacyEncoding);
        // Defaults are the destination values for keys absent in older INIs; loaded key order/comments remain intact.
        loaded.FillMissingFrom(Ini);
        CustomMagicMetadata.RetainDefaultsForInvalidEnumOrdinals(loaded, Ini);
        Ini = loaded;
    }

    public void SaveToIniFile()
    {
        _isChanged = false; // matches source: clear the flag before attempting I/O
        Directory.CreateDirectory(_directory);
        Ini.Save(IniFilePath, _legacyEncoding);
    }
}

/// <summary>Thread-safe host-owned registry, replacing UserEngine.m_CustomMagicList.LockR/UnLockR.</summary>
public sealed class CustomMagicRegistry
{
    private readonly ReaderWriterLockSlim _lock = new(LockRecursionPolicy.NoRecursion);
    private readonly List<CustomMagicConfig> _items = new();

    public void Add(CustomMagicConfig item)
    {
        ArgumentNullException.ThrowIfNull(item);
        _lock.EnterWriteLock();
        try { _items.Add(item); }
        finally { _lock.ExitWriteLock(); }
    }

    /// <summary>Returns the original registered instance, as the Delphi function did.</summary>
    public CustomMagicConfig? GetCustomMagicConfig(ushort magicId)
    {
        _lock.EnterReadLock();
        try { return _items.FirstOrDefault(item => item.MagicId == magicId); }
        finally { _lock.ExitReadLock(); }
    }
}

public sealed record ClientMagicConfigRecord(
    ushort MagicId,
    bool IsMagicWarrior,
    int NearAttackRange,
    MagicIniDocument Configuration,
    int NeedItem,
    int NeedItemCount,
    string NeedItemCustomItemName,
    bool NeedItemUseBagItem,
    bool IsAttackUseNG,
    bool NoChangeDir);

/// <summary>Must encode the target Delphi packed TClientCustomMagicConfig record and its exact ShortString/enums.</summary>
public interface IClientCustomMagicConfigCodec
{
    int RecordSize { get; }
    byte[] Encode(ClientMagicConfigRecord record);
}

public delegate uint LegacyBufferCrc(ReadOnlySpan<byte> buffer);

public static class CustomMagicClientConfigWriter
{
    /// <summary>
    /// Reproduces SaveCustomMagicClientConfigs' GUID/count/record-size/CRC framing.
    /// Delphi BufferCRC has nonstandard seed details; inject that exact routine from CheckUnit.
    /// </summary>
    public static void SaveCustomMagicClientConfigs(
        IReadOnlyList<CustomMagicConfig> magicConfigs,
        string fileName,
        IClientCustomMagicConfigCodec codec,
        LegacyBufferCrc crc32)
    {
        ArgumentNullException.ThrowIfNull(magicConfigs);
        ArgumentNullException.ThrowIfNull(codec);
        ArgumentNullException.ThrowIfNull(crc32);
        if (codec.RecordSize <= 0) throw new ArgumentOutOfRangeException(nameof(codec), "RecordSize must be positive.");

        using var payload = new MemoryStream();
        foreach (CustomMagicConfig magic in magicConfigs)
        {
            MagicIniDocument cfg = magic.Ini;
            bool checkVar = cfg.GetBoolean("ServerConfig", "IsCheckVarValue", false);
            var record = new ClientMagicConfigRecord(
                magic.MagicId,
                magic.IsMagicWarrior,
                magic.IsMagicWarrior ? cfg.GetInteger("ServerConfig", "AttackNearRange", 1) : 1,
                cfg,
                checkVar ? 0 : cfg.GetInteger("ServerConfig", "NeedItem", 0),
                checkVar ? 0 : cfg.GetInteger("ServerConfig", "NeedItemCount", 0),
                checkVar ? string.Empty : cfg.GetString("ServerConfig", "NeedItemCustomItemName"),
                !checkVar && cfg.GetBoolean("ServerConfig", "NeedItemUseBagItem", false),
                cfg.GetBoolean("ServerConfig", "IsAttackUseNG", false),
                cfg.GetBoolean("ServerConfig", "NoChangeDir", false));
            byte[] item = codec.Encode(record);
            if (item.Length != codec.RecordSize)
                throw new InvalidDataException($"Packed record codec returned {item.Length} bytes; expected {codec.RecordSize}.");
            payload.Write(item);
        }

        byte[] body = payload.ToArray();
        byte[] header = new byte[28];
        CustomMagicMetadata.ClientCustomMagicConfigFlag.ToByteArray().CopyTo(header, 0);
        WriteInt32LE(header, 16, magicConfigs.Count);
        WriteInt32LE(header, 20, codec.RecordSize);
        WriteUInt32LE(header, 24, crc32(body));
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(fileName))!);
        using var output = new FileStream(fileName, FileMode.Create, FileAccess.Write, FileShare.None);
        output.Write(header);
        output.Write(body);
    }

    private static void WriteInt32LE(byte[] buffer, int offset, int value) => WriteUInt32LE(buffer, offset, unchecked((uint)value));
    private static void WriteUInt32LE(byte[] buffer, int offset, uint value)
    {
        buffer[offset] = (byte)value;
        buffer[offset + 1] = (byte)(value >> 8);
        buffer[offset + 2] = (byte)(value >> 16);
        buffer[offset + 3] = (byte)(value >> 24);
    }
}
