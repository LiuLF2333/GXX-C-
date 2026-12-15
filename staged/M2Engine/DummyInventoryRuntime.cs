namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Live inventory boundary required by Delphi TDummyObject.StartPickUpItem.
/// The full TPlayObject bag list/capacity rules are owned by the M2 host; a
/// dummy cannot decide capacity from the staged combat fields alone.  The
/// adapter below keeps those reads explicit instead of adding a second,
/// disconnected inventory to the staged actor model.
/// </summary>
public interface IDummyInventoryRuntime
{
    /// <summary>Returns the source IsEnoughBag result for this player.</summary>
    bool IsEnoughBag(TPlayObject player);
}

/// <summary>
/// Delphi's capacity arithmetic used by <c>TPlayObject.GetMaxBagCount</c> and
/// <c>TBaseObject.IsEnoughBag</c>.
///
/// <para>
/// In the source, a player has <c>DEF_MAX_BAG_ITEM +
/// m_btExtBagOpenItemCount - m_DealItemList.Count</c> usable slots and the
/// bag is considered available only while <c>m_ItemList.Count &lt;
/// GetMaxBagCount</c>.  Consequently an item count equal to the capacity is
/// already full.  These methods intentionally do not clamp their arguments;
/// the host owns the live values and the comparison must preserve the source
/// boundary exactly.
/// </para>
/// </summary>
public static class DummyInventoryCapacityPolicy
{
    public static bool IsEnoughBag(int currentItemCount, int maxBagCount) =>
        currentItemCount < maxBagCount;

    public static int GetPlayObjectMaxBagCount(
        int baseBagCount, int extensionOpenItemCount, int dealItemCount) =>
        unchecked(baseBagCount + extensionOpenItemCount - dealItemCount);
}

/// <summary>
/// Concrete host adapter for the inventory gate used by <see cref="TDummyObject"/>.
/// Both callbacks read the live host state on each call, so changes made by
/// trading, opening an extension page, or another actor are observed by the
/// next pickup attempt.  No inventory list or capacity is cached here.
/// </summary>
public sealed class DummyInventoryRuntimeAdapter : IDummyInventoryRuntime
{
    private readonly Func<TPlayObject, int> _currentItemCount;
    private readonly Func<TPlayObject, int> _maxBagCount;

    public DummyInventoryRuntimeAdapter(
        Func<TPlayObject, int> currentItemCount,
        Func<TPlayObject, int> maxBagCount)
    {
        _currentItemCount = currentItemCount ?? throw new ArgumentNullException(nameof(currentItemCount));
        _maxBagCount = maxBagCount ?? throw new ArgumentNullException(nameof(maxBagCount));
    }

    /// <summary>
    /// Creates the normal <c>TPlayObject.GetMaxBagCount</c> projection.  The
    /// supplied callbacks should read <c>m_ItemList.Count</c>,
    /// <c>m_btExtBagOpenItemCount</c>, and <c>m_DealItemList.Count</c> from the
    /// live host object.
    /// </summary>
    public static DummyInventoryRuntimeAdapter ForPlayObject(
        Func<TPlayObject, int> currentItemCount,
        Func<TPlayObject, int> extensionOpenItemCount,
        Func<TPlayObject, int> dealItemCount,
        int baseBagCount)
    {
        ArgumentNullException.ThrowIfNull(currentItemCount);
        ArgumentNullException.ThrowIfNull(extensionOpenItemCount);
        ArgumentNullException.ThrowIfNull(dealItemCount);

        return new DummyInventoryRuntimeAdapter(
            currentItemCount,
            player => DummyInventoryCapacityPolicy.GetPlayObjectMaxBagCount(
                baseBagCount,
                extensionOpenItemCount(player),
                dealItemCount(player)));
    }

    public bool IsEnoughBag(TPlayObject player)
    {
        ArgumentNullException.ThrowIfNull(player);
        return DummyInventoryCapacityPolicy.IsEnoughBag(
            _currentItemCount(player), _maxBagCount(player));
    }
}
