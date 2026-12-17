namespace GameOfGeeM2.CSharp.M2Engine;

/// <summary>
/// Adapts a storage provider to TM2DataDB.StorageDB. The inherited TStorageDB wrapper supplies
/// the owner lock, legacy exception context, and name-only compatibility overload.
/// </summary>
public sealed class TStorageDbProviderAdapter(TM2DataDB owner, IStorageDbProvider provider)
    : TStorageDB(owner), IDisposable
{
    private readonly IStorageDbProvider _provider = provider ?? throw new ArgumentNullException(nameof(provider));
    private readonly object _lifecycleLock = new();
    private bool _isShutdown;

    protected override void DoInit()
    {
        lock (_lifecycleLock)
        {
            _provider.Initialize();
            _isShutdown = false;
        }
    }

    protected override void DoFinal() => ShutdownProvider();
    public void Dispose() => ShutdownProvider();

    private void ShutdownProvider()
    {
        lock (_lifecycleLock)
        {
            if (_isShutdown) return;
            _isShutdown = true;
            try { _provider.Shutdown(); }
            catch
            {
                _isShutdown = false;
                throw;
            }
        }
    }
    protected override void DoLoadStorageItems(string humanName, IList<object> list, ref int storageId) =>
        _provider.LoadStorageItems(humanName, list, ref storageId);
    protected override void DoSaveStorageItems(string humanName, IList<object> list, int storageId) =>
        _provider.SaveStorageItems(humanName, list, storageId);
    protected override bool DoDeleteStorageItem(int storageId, string humanName, int makeIndex, int dbIndex) =>
        _provider.DeleteStorageItem(storageId, humanName, makeIndex, dbIndex);
    protected override bool DoAddStorageItem(int storageId, string humanName, PTUserItem userItem) =>
        _provider.AddStorageItem(storageId, humanName, userItem.Value);
    protected override bool DoClearStorageItem(int storageId, string humanName) =>
        _provider.ClearStorageItem(storageId, humanName);
    protected override void DoRenameHumanName(string oldName, string newName) =>
        _provider.RenameHumanName(oldName, newName);
    protected override void DoGetAllHumans(IList<TStorageHuman> humans) =>
        _provider.GetAllHumans(humans);

    protected override void DoGetAllHumans(IList<string> names)
    {
        names.Clear();
        _provider.GetAllHumans(new NamesOnlyHumanList(names));
    }

    /// <summary>
    /// Projects provider writes directly into the legacy name list. This preserves row order,
    /// incremental writes, and the provider's Clear timing when enumeration fails.
    /// </summary>
    private sealed class NamesOnlyHumanList(IList<string> names) : IList<TStorageHuman>
    {
        public TStorageHuman this[int index]
        {
            get => new(TStorageHuman.UnknownStorageId, names[index]);
            set => names[index] = value.HumanName;
        }

        public int Count => names.Count;
        public bool IsReadOnly => names.IsReadOnly;
        public void Add(TStorageHuman item) => names.Add(item.HumanName);
        public void Clear() => names.Clear();
        public bool Contains(TStorageHuman item) => IndexOf(item) >= 0;
        public void CopyTo(TStorageHuman[] array, int arrayIndex)
        {
            ArgumentNullException.ThrowIfNull(array);
            if (arrayIndex < 0 || arrayIndex > array.Length)
                throw new ArgumentOutOfRangeException(nameof(arrayIndex));
            if (array.Length - arrayIndex < names.Count)
                throw new ArgumentException("Destination array is not long enough.", nameof(array));
            for (int i = 0; i < names.Count; i++)
                array[arrayIndex + i] = new TStorageHuman(TStorageHuman.UnknownStorageId, names[i]);
        }
        public IEnumerator<TStorageHuman> GetEnumerator()
        {
            for (int i = 0; i < names.Count; i++)
                yield return new TStorageHuman(TStorageHuman.UnknownStorageId, names[i]);
        }
        public int IndexOf(TStorageHuman item)
        {
            if (item.StorageId != TStorageHuman.UnknownStorageId) return -1;
            for (int i = 0; i < names.Count; i++)
                if (string.Equals(names[i], item.HumanName, StringComparison.Ordinal)) return i;
            return -1;
        }
        public void Insert(int index, TStorageHuman item) => names.Insert(index, item.HumanName);
        public bool Remove(TStorageHuman item)
        {
            int index = IndexOf(item);
            if (index < 0) return false;
            names.RemoveAt(index);
            return true;
        }
        public void RemoveAt(int index) => names.RemoveAt(index);
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
