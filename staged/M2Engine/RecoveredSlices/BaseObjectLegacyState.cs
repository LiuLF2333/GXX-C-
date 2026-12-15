namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Source-name projection for state declared on Delphi <c>TBaseObject</c> and
/// read directly by recovered gameplay slices. Aliases share the managed
/// object's existing state; only values without a staged equivalent receive
/// backing storage here.
/// </summary>
public partial class TBaseObject
{
    private bool _legacyGhost;
    private bool _legacyDeath;
    private bool _legacyTarget;
    private bool _legacyFixedHideMode;
    private bool _legacyStoneMode;
    private TBaseObject? _legacyTargetCreature;
    private TBaseObject? _legacyLastHitter;

    /// <summary>Delphi ObjBase.pas m_nCurrX is the actor's current map X.</summary>
    public int m_nCurrX { get => X; set => X = value; }

    /// <summary>Delphi ObjBase.pas m_nCurrY is the actor's current map Y.</summary>
    public int m_nCurrY { get => Y; set => Y = value; }

    /// <summary>Delphi ObjBase.pas m_btDirection aliases Direction.</summary>
    public byte m_btDirection { get => Direction; set => Direction = value; }

    /// <summary>Delphi ObjBase.pas m_btRaceServer aliases the actor race byte.</summary>
    public byte m_btRaceServer { get => Race; set => Race = value; }

    /// <summary>Delphi ObjBase.pas visibility extents.</summary>
    public int m_nViewRange { get; set; }
    public int m_nViewRangeExtY { get; set; }

    /// <summary>Delphi ObjBase.pas m_Master is the direct summon/master reference.</summary>
    public TBaseObject? m_Master { get => DirectMaster; set => DirectMaster = value; }

    /// <summary>Delphi ObjBase.pas m_TargetCret is mutable current-target state.</summary>
    public TBaseObject? m_TargetCret
    {
        get => _legacyTargetCreature;
        set => _legacyTargetCreature = value;
    }

    /// <summary>Delphi ObjBase.pas m_LastHiter is the last actor that struck this object.</summary>
    public TBaseObject? m_LastHiter
    {
        get => _legacyLastHitter;
        set => _legacyLastHitter = value;
    }

    /// <summary>
    /// Delphi stores ghost state on TBaseObject. The staged player projection
    /// already exposes the same state as IsGhost, so route player reads/writes
    /// through that property instead of maintaining a second ghost flag.
    /// </summary>
    public bool m_boGhost
    {
        get => this is TPlayObject player ? player.IsGhost : _legacyGhost;
        set
        {
            if (this is TPlayObject player) player.IsGhost = value;
            else _legacyGhost = value;
        }
    }

    /// <summary>Delphi ObjBase.pas m_boDeath is mutable actor death state.</summary>
    public bool m_boDeath { get => _legacyDeath; set => _legacyDeath = value; }

    /// <summary>Delphi ObjBase.pas m_boTarget records whether a target is locked.</summary>
    public bool m_boTarget { get => _legacyTarget; set => _legacyTarget = value; }

    /// <summary>Delphi ObjBase.pas m_boFixedHideMode gates movement while fixed-hidden.</summary>
    public bool m_boFixedHideMode { get => _legacyFixedHideMode; set => _legacyFixedHideMode = value; }

    /// <summary>Delphi ObjBase.pas m_boStoneMode is a distinct movement/combat status.</summary>
    public bool m_boStoneMode { get => _legacyStoneMode; set => _legacyStoneMode = value; }

    /// <summary>Delphi ObjBase.pas m_dwMoveTimeTick aliases the existing DWORD movement tick.</summary>
    public uint m_dwMoveTimeTick { get => MoveTimeTick; set => MoveTimeTick = value; }

    /// <summary>Delphi ObjBase.pas stores hit speed as a signed 16-bit value.</summary>
    public short m_nHitSpeed
    {
        get => unchecked((short)HitSpeed);
        set => HitSpeed = value;
    }

    /// <summary>Delphi ObjBase.pas attack timing fields without a current staged projection.</summary>
    public uint m_dwHitTick { get; set; }
    public uint m_dwLastSuperShiledTimeTick { get; set; }

    /// <summary>Delphi ObjBase.pas percentage/rate used by run-and-attack logic.</summary>
    public int m_nRunAttackRate { get; set; }

    /// <summary>Delphi ObjBase.pas direction history used to detect repeated movement.</summary>
    public int m_nLastDir { get; set; }
    public int m_nOLastDir { get; set; }
    public int m_nMoveSameCount { get; set; }
}
