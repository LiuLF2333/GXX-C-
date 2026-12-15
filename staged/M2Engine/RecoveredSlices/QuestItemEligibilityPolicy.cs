namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Eligibility gate from TBaseObject.QuestCheckItemEx. The source excludes an
/// item only when the current object is RC_PLAYOBJECT and that user's
/// HeroM2ShopList contains the same MakeIndex. It has no map/safe-zone test;
/// changed-name selection remains in QuestItemMatchPolicy.
/// </summary>
public static class QuestItemEligibilityPolicy
{
    /// <summary>
    /// Returns true when this inventory entry must be skipped by QuestCheckItemEx.
    /// For non-player objects, the source never inspects the shop list. For players,
    /// entries are checked in list order and scanning stops at the first matching
    /// MakeIndex, just like the Delphi loop and Break.
    /// </summary>
    public static bool ShouldSkipBecauseItemIsInHeroM2Shop(
        bool isPlayObject,
        int userItemMakeIndex,
        IEnumerable<int>? heroM2ShopMakeIndices)
    {
        if (!isPlayObject)
            return false;

        ArgumentNullException.ThrowIfNull(heroM2ShopMakeIndices);
        foreach (int shopMakeIndex in heroM2ShopMakeIndices)
        {
            if (shopMakeIndex == userItemMakeIndex)
                return true;
        }

        return false;
    }
}
