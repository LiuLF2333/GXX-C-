namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Managed representation of the three owning pointer-list helpers in
/// M2DataCommon.pas. Each Add/Insert allocates a fresh record cell and copies
/// the caller's value; the returned cell and indexed cell are the same mutable
/// instance stored by the list, matching Delphi's returned pointer semantics.
/// </summary>
public sealed class M2OwnedRecordCell<T> where T : struct
{
    private T value;

    public M2OwnedRecordCell(T value) => this.value = value;

    public ref T Value => ref value;
}

/// <summary>
/// Behavioral model for TUserShopList, TUserShopItemList, and TAuctionItemList.
/// The Delphi classes own heap-allocated record copies, return nil for invalid
/// indexed reads, and TAuctionItemList.Insert places a copied record at index 0.
/// </summary>
public sealed class M2DataCommonOwnedRecordList<T> where T : struct
{
    private readonly List<M2OwnedRecordCell<T>> items = new();
    private readonly Func<T, T> cloneRecord;

    /// <param name="cloneRecord">
    /// Record-copy adapter. Use a fieldwise value copy for records containing
    /// managed arrays that stand in for Delphi inline/static arrays.
    /// </param>
    public M2DataCommonOwnedRecordList(Func<T, T> cloneRecord) =>
        this.cloneRecord = cloneRecord ?? throw new ArgumentNullException(nameof(cloneRecord));

    public int Count => items.Count;

    /// <summary>Delphi list indexing returns nil outside [0, Count).</summary>
    public M2OwnedRecordCell<T>? GetItem(int index) =>
        (uint)index < (uint)items.Count ? items[index] : null;

    /// <summary>Allocates a distinct record cell containing a value copy.</summary>
    public M2OwnedRecordCell<T> AddCopy(M2OwnedRecordCell<T> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var copy = new M2OwnedRecordCell<T>(cloneRecord(source.Value));
        items.Add(copy);
        return copy;
    }

    /// <summary>TAuctionItemList.Insert copies the value at the front of the list.</summary>
    public M2OwnedRecordCell<T> InsertCopyAtFront(M2OwnedRecordCell<T> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var copy = new M2OwnedRecordCell<T>(cloneRecord(source.Value));
        items.Insert(0, copy);
        return copy;
    }

    /// <summary>Clears owned cells after releasing references to every stored copy.</summary>
    public void Clear() => items.Clear();

    /// <summary>
    /// TUserShopItemList.Delete ignores indices outside [0, Count); valid
    /// indices dispose and remove exactly that stored record.
    /// </summary>
    public void DeleteIfInRange(int index)
    {
        if ((uint)index < (uint)items.Count)
            items.RemoveAt(index);
    }
}
