using System;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// State fields declared on Delphi <c>TBaseObject</c> and consumed by the
/// TDummyObject combat paths.  These are storage projections only: spell
/// dispatch and cooldown operations remain host/runtime behavior.
/// </summary>
public partial class TBaseObject
{
    // ObjBase.pas skill state; m_dwHitTick and m_nRunAttackRate are already
    // projected by BaseObjectLegacyState.
    public byte m_btAttatckMode
    {
        get => unchecked((byte)AttackMode);
        set => AttackMode = value;
    }
    public uint[] m_SkillUseTick { get; } = new uint[301];

    // ObjBase.pas skill pointer fields are represented by the managed
    // TUserMagic projection already used by the M2 port.
    public TUserMagic? m_MagicSuperShiledSkill;
    public TUserMagic? m_MagicOneSwordSkill;
    public TUserMagic? m_MagicPowerHitSkill;
    public TUserMagic? m_MagicErgumSkill;
    public TUserMagic? m_MagicBanwolSkill;
    public TUserMagic? m_MagicFireSwordSkill;
    public TUserMagic? m_MagicCrsSkill;
    public TUserMagic? m_Magic42Skill;
    public TUserMagic? m_Magic43Skill;
    public TUserMagic? m_MagicSwordSkill;
    public TUserMagic? m_Magic66Skill;
    public TUserMagic? m_Magic113Skill;
    public TUserMagic? m_Magic115Skill;

    public bool m_boPowerHit;
    public bool m_boUseThrusting;
    public bool m_boUseHalfMoon;
    public bool m_boFireHitSkill;
    public bool m_boCrsHitkill;
    public bool m_bo42Skill;
    public bool m_bo43Skill;
    public bool m_boSWordHitSkill;
    public bool m_bo66Skill;
    public bool m_bo66SkillCls;
    public bool m_bo113Skill;
    public bool m_bo115Skill;
}
