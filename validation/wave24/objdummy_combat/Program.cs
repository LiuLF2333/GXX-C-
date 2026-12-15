using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.M2Engine;

namespace GameOfGeeM2.CSharp.M2Engine
{
    public interface IPlayObjectRuntime { }

    public class TBaseObject
    {
        public interface IObjectRuntime { }
    }

    public partial class TPlayObject
    {
        public TPlayObject(string name, TBaseObject.IObjectRuntime objectRuntime,
            IPlayObjectRuntime runtime)
        {
            ArgumentNullException.ThrowIfNull(objectRuntime);
            PlayRuntime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        }

        public IPlayObjectRuntime PlayRuntime { get; }
    }
}

sealed class StubObjectRuntime : TBaseObject.IObjectRuntime { }
sealed class StubPlayRuntime : IPlayObjectRuntime { }

sealed class HostCombatRuntime : IPlayCombatRuntime
{
    public bool ActThink(TPlayObject actor, int magicId) => magicId == 7;
    public bool StartAttack(TPlayObject actor, int magicId) => magicId == 7;
    public int SelectMagic(TPlayObject actor) => 7;
    public uint GetMagicCD(TPlayObject actor, ushort magicId) => magicId;
    public bool AllowUseMagic(TPlayObject actor, ushort magicId, bool showLowMpHit) => !showLowMpHit;
    public void OpenSuperShiled(TPlayObject actor) { }
    public void HalfMoonOnOff(TPlayObject actor, bool enabled) { }
    public void SkillCrsOnOff(TPlayObject actor, bool enabled) { }
    public bool AllowFireHitSkill(TPlayObject actor) => true;
    public bool AllowSWordHitSkill(TPlayObject actor) => true;
    public bool Allow42HitSkill(TPlayObject actor) => true;
    public bool Allow66HitSkill(TPlayObject actor, TBaseObject? target) => target is not null;
    public bool Allow113HitSkill(TPlayObject actor) => true;
    public bool Allow115HitSkill(TPlayObject actor) => true;
    public bool TryHeroJointAttack(TPlayObject actor) => true;
}

sealed class MissingCombatRuntime : IPlayObjectRuntime { }

static class Program
{
    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAILED: " + message);
    }

    private static string Read(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name)).Replace("\r\n", "\n", StringComparison.Ordinal);

    static int Main()
    {
        string delphi = Read("ObjBase.pas");
        string delphiDummy = Read("ObjDummy.pas");
        string dummy = Read("ObjDummy.cs");
        string stagedDummy = dummy;

        // These assertions tie the C# boundary to the source declarations and
        // to the actual staged ObjDummy call sites.
        foreach (string declaration in new[]
        {
            "function ActThink(wMagicID: Word): Boolean;",
            "function StartAttack(wMagIdx: Word): Boolean;",
            "function SelectMagic(): Integer;",
            "procedure OpenSuperShiled;",
            "procedure HalfMoonOnOff(boSwitch: Boolean);",
            "procedure SkillCrsOnOff(boSwitch: Boolean);",
            "function AllowFireHitSkill(): Boolean;",
            "function AllowSWordHitSkill(): Boolean;",
            "function Allow42HitSkill(): Boolean;",
            "function Allow66HitSkill(Target: TBaseObject): Boolean;",
            "function Allow113HitSkill(): Boolean;",
            "function Allow115HitSkill(): Boolean;",
            "function GetMagicCD(wMagIdx: Word): LongWord;",
            "function AllowUseMagic(wMagIdx: Word; ShowLowMPHit: Boolean = False): Boolean;"
        })
            Check(delphi.Contains(declaration, StringComparison.OrdinalIgnoreCase),
                $"ObjBase.pas source declaration: {declaration}");

        string[] callSites =
        [
            "ActThink", "StartAttack", "SelectMagic", "GetMagicCD", "AllowUseMagic",
            "OpenSuperShiled", "HalfMoonOnOff", "SkillCrsOnOff", "AllowFireHitSkill",
            "AllowSWordHitSkill", "Allow42HitSkill", "Allow66HitSkill", "Allow113HitSkill",
            "Allow115HitSkill"
        ];
        foreach (string method in callSites)
            Check(Regex.IsMatch(dummy, $@"\b{Regex.Escape(method)}\s*\("),
                $"ObjDummy.cs call site: {method}");

        // The full THeroObject type is not ported here. Pin the safe host seam
        // to the actual Delphi joint-attack prerequisites and ordering so that
        // a deployment implementation cannot silently invent a different gate.
        foreach (string sourceAnchor in new[]
        {
            "g_Config.boHeroJointAttack",
            "THeroObject(m_MyHero).m_btAngryValue >= g_Config.btMaxAngryValue",
            "THeroObject(m_MyHero).WearFirDragon",
            "THeroObject(m_MyHero).m_UseItems[U_BUJUK].Dura > 0",
            "FindGroupMagic <> nil",
            "Random(8) = 0",
            "m_MyHero.SpaceMove(m_PEnvir.sMapName, m_MyHero.m_TargetCret.m_nCurrX",
            "THeroObject(m_MyHero).m_boUseGroupSpell := True",
            "THeroObject(m_MyHero).m_boTargetAgain := False"
        })
            Check(delphiDummy.Contains(sourceAnchor, StringComparison.Ordinal),
                $"ObjDummy.pas hero-joint source anchor: {sourceAnchor}");

        string delegatedHeroAttack = "private new bool TryHeroJointAttack() => base.TryHeroJointAttack();";
        Check(dummy.Contains(delegatedHeroAttack, StringComparison.Ordinal),
            "the C# dummy delegates missing THeroObject behavior to its required combat host");

        // ObjDummy used to collapse the three job-specific delays. Pin the
        // actual attack method to Delphi's three configuration values and its
        // unsigned, strict-greater-than cadence check.
        Match attackMethod = Regex.Match(stagedDummy,
            @"(?s)private AttackFlow TryAttackTarget\(int selectMagic, int walkTime\)(?<body>.*?)private new bool TryHeroJointAttack\(\)");
        Check(attackMethod.Success, "the source-backed attack cadence method is present");
        string attackBody = attackMethod.Groups["body"].Value;
        Check(Regex.IsMatch(attackBody,
                  @"int attackTime\s*=\s*m_btJob switch\s*\{\s*0\s*=>\s*Configuration\.WarriorAttackTime,\s*1\s*=>\s*Configuration\.WizardAttackTime,\s*_\s*=>\s*Configuration\.TaoistAttackTime\s*\};"),
              "warrior, wizard, and taoist use their distinct configured attack delays");
        Check(Regex.IsMatch(attackBody,
                  @"attackTime\s*=\s*Math\.Max\(0,\s*attackTime\s*-\s*Configuration\.AttackSpeedDecreaseInterval\s*\*\s*m_nHitSpeed\);"),
              "attack-speed reduction is applied after selecting the job-specific delay");
        Check(Regex.IsMatch(attackBody,
                  @"TickDiff\(m_dwHitTick,\s*Runtime\.TickCount\)\s*<=\s*\(uint\)attackTime\)\s*return AttackFlow\.Continue;"),
              "attack proceeds only when unsigned elapsed ticks are strictly greater than the configured delay");
        foreach (string sourceAnchor in new[]
        {
            "AttackTime := g_Config.dwDummyWarrorAttackTime",
            "AttackTime := g_Config.dwDummyWizardAttackTime",
            "AttackTime := g_Config.dwDummyTaoistAttackTime",
            "tick_diff(m_dwHitTick, MyGetTickCount) > AttackTime"
        })
            Check(delphiDummy.Contains(sourceAnchor, StringComparison.Ordinal),
                $"ObjDummy.pas attack cadence source anchor: {sourceAnchor}");

        Check(Regex.IsMatch(stagedDummy,
                  @"AttackFlow attackFlow\s*=\s*TryAttackTarget\(selectMagic,\s*walkTime\);"),
              "Run dispatches target combat through the verified cadence method");
        Check(dummy.Contains("IPlayCombatRuntime combatRuntime", StringComparison.Ordinal) &&
              dummy.Contains(": base(characterName, objectRuntime, playRuntime, combatRuntime)", StringComparison.Ordinal),
            "TDummyObject exposes a constructor that binds engine-owned combat operations");

        HostCombatRuntime host = new();
        TPlayObject actor = new("dummy", new StubObjectRuntime(), new StubPlayRuntime(), host);

        // Mirror ObjDummy call shapes and pin the compile-time result types,
        // including the source's ushort skill IDs and optional hint argument.
        bool thought = actor.ActThink(7);
        bool attacked = actor.StartAttack(7);
        int selectedMagic = actor.SelectMagic();
        uint cooldown = actor.GetMagicCD((ushort)7);
        bool canUseByDefault = actor.AllowUseMagic((ushort)7);
        bool canUseWithHint = actor.AllowUseMagic((ushort)7, true);
        actor.OpenSuperShiled();
        actor.HalfMoonOnOff(true);
        actor.SkillCrsOnOff(true);
        bool skills = actor.AllowFireHitSkill() && actor.AllowSWordHitSkill() &&
                      actor.Allow42HitSkill() && actor.Allow66HitSkill(new TBaseObject()) &&
                      actor.Allow113HitSkill() && actor.Allow115HitSkill() && actor.TryHeroJointAttack();
        Check(thought && attacked && selectedMagic == 7 && cooldown == 7 &&
              canUseByDefault && !canUseWithHint && skills,
            "combat operations delegate to the injected host");

        try
        {
            _ = new TPlayObject("dummy", new StubObjectRuntime(), new MissingCombatRuntime()).StartAttack(7);
            throw new InvalidOperationException("Missing combat host did not fail fast.");
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains(nameof(IPlayCombatRuntime), StringComparison.Ordinal))
        {
            Console.WriteLine("Wave24 ObjDummy combat contract compile and dispatch checks passed.");
            return 0;
        }
    }
}
