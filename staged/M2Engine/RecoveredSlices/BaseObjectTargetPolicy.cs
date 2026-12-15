namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Target selection state and guards from ObjBase.pas.  This remains a pure
/// state operation; combat hosts decide how a target is later acted upon.
/// </summary>
public partial class TBaseObject
{
    private TBaseObject? _legacyTauntTarget;

    public string m_sCharName
    {
        get => CharacterName;
        set => CharacterName = value ?? string.Empty;
    }

    public string m_sAttackTargetName { get; set; } = string.Empty;
    public uint m_dwSetTargetCretTick { get; private set; }
    public uint m_dwTargetFocusTick { get; private set; }

    public TBaseObject? m_DoTauntTarget
    {
        get => _legacyTauntTarget;
        set => _legacyTauntTarget = value;
    }

    /// <summary>Delphi SetTargetCreat: reject named-target/dead/ghost actors.</summary>
    public virtual void SetTargetCreat(TBaseObject? target)
    {
        if (ReferenceEquals(this, m_TargetCret) || ReferenceEquals(m_TargetCret, target)) return;
        if (target is not null)
        {
            if (m_sAttackTargetName.Length > 0 &&
                !DelphiSameText(target.m_sCharName, m_sAttackTargetName)) return;
            if (target.m_boDeath || target.m_boGhost) return;
        }

        m_TargetCret = target;
        m_dwTargetFocusTick = Runtime.TickCount;
        m_dwSetTargetCretTick = Runtime.TickCount;
        m_DoTauntTarget = null;
    }

    /// <summary>Delphi DelTargetCreat clears only the current target.</summary>
    public virtual void DelTargetCreat() => m_TargetCret = null;

    private static bool DelphiSameText(string left, string right)
    {
        if (left.Length != right.Length) return false;
        for (int i = 0; i < left.Length; i++)
        {
            static char Fold(char c) => c is >= 'a' and <= 'z' ? (char)(c - ('a' - 'A')) : c;
            if (Fold(left[i]) != Fold(right[i])) return false;
        }
        return true;
    }
}
