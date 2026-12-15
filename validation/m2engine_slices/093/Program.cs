using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

VerifyOnlyPlayerShopEntriesAreSkipped();
VerifyMakeIndexComparisonAndLoopBreak();
VerifyNameGateRemainsSeparate();
Console.WriteLine("QuestCheckItemEx eligibility checks passed.");

static void VerifyOnlyPlayerShopEntriesAreSkipped()
{
    var guardedIndices = new CountingEnumerable(9001);
    Check(!QuestItemEligibilityPolicy.ShouldSkipBecauseItemIsInHeroM2Shop(
            isPlayObject: false, userItemMakeIndex: 9001, heroM2ShopMakeIndices: guardedIndices),
        "non-player object does not skip by shop membership");
    Check(guardedIndices.EnumerationCount == 0, "non-player path bypasses hero-shop list access");

    Check(!QuestItemEligibilityPolicy.ShouldSkipBecauseItemIsInHeroM2Shop(
            isPlayObject: true, userItemMakeIndex: 1234, heroM2ShopMakeIndices: Array.Empty<int>()),
        "player object without shop entries remains eligible");
    Check(QuestItemEligibilityPolicy.ShouldSkipBecauseItemIsInHeroM2Shop(
            isPlayObject: true, userItemMakeIndex: 9001, heroM2ShopMakeIndices: new[] { 9001 }),
        "player object shop item is skipped");
}

static void VerifyMakeIndexComparisonAndLoopBreak()
{
    var beforeMatch = new CountingEnumerable(10, 20, 30, 40);
    Check(QuestItemEligibilityPolicy.ShouldSkipBecauseItemIsInHeroM2Shop(true, 30, beforeMatch),
        "matching MakeIndex detected");
    Check(beforeMatch.YieldedCount == 3, "shop scan breaks immediately after the matching record");

    var afterMatch = new CountingEnumerable(10, 20, 30);
    Check(!QuestItemEligibilityPolicy.ShouldSkipBecauseItemIsInHeroM2Shop(true, 40, afterMatch),
        "same position or list count does not substitute for MakeIndex equality");
    Check(afterMatch.YieldedCount == 3, "nonmatching scan reaches the end");

    // The source compares the shop record's nMakeIndex with UserItem.MakeIndex,
    // not UserItem.wIndex (standard item index). Keep those identities distinct.
    Check(QuestItemEligibilityPolicy.ShouldSkipBecauseItemIsInHeroM2Shop(true, 9001, new[] { 9001 }),
        "MakeIndex matches independently of standard wIndex");
}

static void VerifyNameGateRemainsSeparate()
{
    var changedNameItem = new QuestItemSnapshot(
        ItemIndex: 22,
        StandardName: "Potion",
        ChangedName: "Renamed Potion",
        ChangedNameMarker: 1,
        Durability: 5,
        IsOverlappable: false);

    Check(QuestItemMatchPolicy.MatchesName(changedNameItem, "Renamed Potion", fullNameCheck: true, checkChangedName: true),
        "existing QuestItemMatchPolicy handles changed-name selection");
    Check(!QuestItemMatchPolicy.MatchesName(changedNameItem, "Renamed Potion", fullNameCheck: true, checkChangedName: false),
        "eligibility policy adds only shop gate and does not replace name matching");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class CountingEnumerable(params int[] values) : IEnumerable<int>
{
    public int EnumerationCount { get; private set; }
    public int YieldedCount { get; private set; }

    public IEnumerator<int> GetEnumerator()
    {
        EnumerationCount++;
        foreach (int value in values)
        {
            YieldedCount++;
            yield return value;
        }
    }

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
