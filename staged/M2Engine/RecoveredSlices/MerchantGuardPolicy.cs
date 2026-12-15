using System;
using System.Collections.Generic;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Lightweight view of the fields read from the first TUserItem in a merchant's
/// refill TList. A nullable item models Delphi's untyped list pointer, which the
/// source dereferences without checking when the list is non-empty.
/// </summary>
public sealed record MerchantRefillItem(ushort ItemIndex);

/// <summary>
/// Distinct, fully separable slice of M2Engine/ObjNpc.pas:
/// TMerchant.GetRefillList. Castle guard hiring remains outside this type because
/// HireGuard/HireArcher depend on castle state, funds, monster spawning, and player
/// messaging. No server runtime is substituted here.
/// </summary>
public static class MerchantGuardPolicy
{
    /// <summary>
    /// Returns the first non-empty refill list whose first item's index equals
    /// <paramref name="itemIndex"/>. Non-positive indices immediately return null.
    /// Null sublists and empty sublists are skipped. As in Delphi, a null first
    /// item in a non-empty list is dereferenced and therefore raises an exception.
    /// The returned list is the original list instance, preserving identity.
    /// </summary>
    public static IReadOnlyList<MerchantRefillItem?>? GetRefillList(
        int itemIndex,
        IReadOnlyList<IReadOnlyList<MerchantRefillItem?>?>? goodsLists)
    {
        if (itemIndex <= 0)
            return null;

        if (goodsLists is null)
            return null;

        for (var i = 0; i < goodsLists.Count; i++)
        {
            var list = goodsLists[i];
            if (list is null || list.Count == 0)
                continue;

            // Deliberately dereference the first entry without a null guard. The
            // Delphi source uses pTUserItem(List.Items[0]).wIndex in the same way.
            if (list[0]!.ItemIndex == itemIndex)
                return list;
        }

        return null;
    }
}
