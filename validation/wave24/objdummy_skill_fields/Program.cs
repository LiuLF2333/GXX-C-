using System.Reflection;

namespace GameOfGeeM2.CSharp.M2Engine;

public static class Program
{
    public static void Main()
    {
        static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        Type type = typeof(TBaseObject);
        string[] boolFields =
        [
            "m_boPowerHit", "m_boUseThrusting", "m_boUseHalfMoon", "m_boFireHitSkill",
            "m_boCrsHitkill", "m_bo42Skill", "m_bo43Skill", "m_boSWordHitSkill",
            "m_bo66Skill", "m_bo66SkillCls", "m_bo113Skill", "m_bo115Skill"
        ];
        foreach (string field in boolFields)
            Check(type.GetField(field)?.FieldType == typeof(bool), $"{field} is Delphi Boolean state");

        string[] magicFields =
        [
            "m_MagicSuperShiledSkill", "m_MagicOneSwordSkill", "m_MagicPowerHitSkill", "m_MagicErgumSkill",
            "m_MagicBanwolSkill", "m_MagicFireSwordSkill", "m_MagicCrsSkill", "m_Magic42Skill",
            "m_Magic43Skill", "m_MagicSwordSkill", "m_Magic66Skill", "m_Magic113Skill", "m_Magic115Skill"
        ];
        foreach (string field in magicFields)
            Check(type.GetField(field)?.FieldType == typeof(TUserMagic), $"{field} uses the managed TUserMagic projection");

        PropertyInfo? attackMode = type.GetProperty("m_btAttatckMode");
        Check(attackMode?.PropertyType == typeof(byte), "Delphi Byte attack mode");
        Check(type.GetField("m_SkillUseTick") is null, "SkillUseTick stays an indexed managed property");
        PropertyInfo? ticks = type.GetProperty("m_SkillUseTick");
        Check(ticks?.PropertyType == typeof(uint[]), "LongWord cooldown array");
        TBaseObject actor = new();
        actor.m_btAttatckMode = 7;
        Check(actor.AttackMode == 7 && actor.m_btAttatckMode == 7, "legacy attack mode aliases existing state");
        Check(actor.m_SkillUseTick.Length == 301, "Delphi array bounds 0..300");
        Check(actor.m_SkillUseTick.All(value => value == 0), "Delphi zero-initialized cooldown storage");
        Check(!boolFields.Any(field => (bool)type.GetField(field)!.GetValue(actor)!), "skill flags default false");
        Check(magicFields.All(field => type.GetField(field)!.GetValue(actor) is null), "skill references default nil");

        DirectoryInfo? sourceRoot = new(AppContext.BaseDirectory);
        while (sourceRoot is not null && !File.Exists(Path.Combine(sourceRoot.FullName, "M2Engine", "ObjBase.pas")))
            sourceRoot = sourceRoot.Parent;
        Check(sourceRoot is not null, "locate GameOfGeeM2 source root for Delphi anchors");
        string pascal = File.ReadAllText(Path.Combine(sourceRoot!.FullName, "M2Engine", "ObjBase.pas"));
        foreach (string field in boolFields.Concat(magicFields).Append("m_SkillUseTick"))
            Check(pascal.Contains(field, StringComparison.Ordinal), $"Delphi source declaration/usage anchor {field}");

        Console.WriteLine("ObjDummy combat/skill field projection checks passed.");
    }
}

public partial class TBaseObject { public int AttackMode { get; set; } }
public sealed class TUserMagic { }
