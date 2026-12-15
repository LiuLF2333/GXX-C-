using System;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Display labels declared by uCustomHeroMagic.pas.  The Delphi unit stores these as
/// ordinal arrays, so the numeric order is part of the persisted/editor contract.
/// </summary>
public static class CustomHeroMagicDisplayPolicy
{
    private static readonly string[] MagicAttackTargets = ["敌人", "自己", "主人", "伙伴"];
    private static readonly string[] CompareSymbols = ["<", "<=", "=", ">", ">="];
    private static readonly string[] HeroLevelCompareTypes = ["目标等级", "固定等级"];
    private static readonly string[] HeroHpCompareTypes = ["固定值", "百分比"];

    public static string MagicAttackTargetName(int ordinal) => MagicAttackTargets[ordinal];
    public static string CompareSymbolName(int ordinal) => CompareSymbols[ordinal];
    public static string HeroLevelCompareTypeName(int ordinal) => HeroLevelCompareTypes[ordinal];
    public static string HeroHpCompareTypeName(int ordinal) => HeroHpCompareTypes[ordinal];
}
