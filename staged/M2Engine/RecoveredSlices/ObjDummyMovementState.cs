namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// State slots declared by Delphi's TBaseObject/TPlayObject and consumed by
/// TDummyObject's movement/pickup loop.  They are intentionally data-only: the
/// corresponding behavior remains in the real ObjBase/ObjPlayer ports and in
/// the injected M2 runtime.
///
/// Delphi defaults (ObjBase.pas/ObjPlayer.pas constructors) are preserved for
/// the fields that have a documented initialization value: view range 12,
/// zero run-attack/search counters, and disabled shop/auto-pickup modes.
/// </summary>
public partial class TPlayObject
{
    // ObjBase.pas gameplay fields required by the staged dummy subclass. The
    // current base-object slice does not yet own this wider combat/session state.
    public byte m_btJob;
    public byte m_btOldAttatckMode;
    public bool m_boDummyObject;
    public bool m_boAutoPickUpItem;
    public uint m_dwSearchTargetTick;
    public uint m_dwStruckTick;

    // ObjPlayer.pas: the shop-stall status is play-object state.
    public bool m_boShopStall;

    // ObjPlayer.pas: dummy socket/version fields are kept in the identity
    // partial; these values are deliberately separate from movement state.
}
