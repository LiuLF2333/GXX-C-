namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// M2Engine player state retained for ObjDummy and hero-follow call sites.
/// Delphi declares this relation on TPlayObject as a TBaseObject reference and
/// initializes/clears it with the player/hero lifecycle. It is separate from
/// ExperienceHero: that property models XP sharing, while m_MyHero is the
/// active hero actor used for targeting, joint attacks, and control commands.
/// </summary>
public partial class TPlayObject
{
    /// <summary>The player's currently attached main hero, when one is active.</summary>
    public TBaseObject? m_MyHero;
}
