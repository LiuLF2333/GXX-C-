using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Pickup fields declared on Delphi <c>TBaseObject</c> (ObjBase.pas lines
/// 470-471). The list is a non-owning reference list: Delphi's TList stores
/// pointers to world-owned floor items and its destructor frees only the list,
/// never the item objects. A managed List preserves that identity/order and is
/// likewise cleared by the owning runtime when the actor is released.
/// </summary>
public partial class TBaseObject
{
    /// <summary>Current floor-item target selected by the pickup scan.</summary>
    public ItemObject? m_SelItemObject { get; set; }

    /// <summary>Items whose pickup transaction failed, preserving insertion order and duplicates.</summary>
    public List<ItemObject> m_PickUpItemFailList { get; } = new();
}
