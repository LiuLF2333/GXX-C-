using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

VerifyNoSelectionShortCircuits();
VerifyOutOfRangeShortCircuits();
VerifyFourIndependentIndexReadsAndOrder();
VerifyFailuresPreservePartialState();
Console.WriteLine("Wave7/057 temporary address delete checks passed.");

static void VerifyNoSelectionShortCircuits()
{
    var list = new FakeTemporaryList { ItemIndices = [-1] };
    var global = new FakeGlobalList();
    Wave7TemporaryAddressDelete.Execute(list, global);
    Sequence(["item-index"], list.Events, "negative index only reads ItemIndex once");
    Check(global.Events.Count == 0, "negative selection has no global or list side effects");
}

static void VerifyOutOfRangeShortCircuits()
{
    var list = new FakeTemporaryList { ItemIndices = [3, 3], ItemCount = 3 };
    var global = new FakeGlobalList();
    Wave7TemporaryAddressDelete.Execute(list, global);
    Sequence(["item-index", "item-index", "count"], list.Events,
        "upper bound reads ItemIndex then Count and returns");
    Check(global.Events.Count == 0, "out-of-range selection does not lock or mutate");
}

static void VerifyFourIndependentIndexReadsAndOrder()
{
    var list = new FakeTemporaryList
    {
        ItemIndices = [1, 1, 1, 2],
        ItemCount = 4,
        Values = ["zero", "selected address", "two", "three"]
    };
    var global = new FakeGlobalList();
    Wave7TemporaryAddressDelete.Execute(list, global);

    Sequence(["item-index", "item-index", "count", "item-index", "get:1", "item-index", "delete:2"], list.Events,
        "four ItemIndex reads are independent and surround list accesses");
    Sequence(["lock", "remove:selected address", "unlock"], global.Events,
        "global address is removed while locked before the UI row is deleted");
}

static void VerifyFailuresPreservePartialState()
{
    var removeFailureList = new FakeTemporaryList { ItemIndices = [0, 0, 0, 0], ItemCount = 1, Values = ["ip"] };
    var removeFailureGlobal = new FakeGlobalList { RemoveFailure = new InvalidOperationException("remove") };
    Expect<InvalidOperationException>(() => Wave7TemporaryAddressDelete.Execute(removeFailureList, removeFailureGlobal), "remove failure propagates");
    Sequence(["lock", "remove:ip"], removeFailureGlobal.Events, "remove failure skips unlock and UI delete");
    Check(!removeFailureList.Events.Contains("delete:0"), "remove failure leaves selected row");

    var deleteFailureList = new FakeTemporaryList
    {
        ItemIndices = [0, 0, 0, 9], ItemCount = 1, Values = ["ip"],
        DeleteFailure = new ArgumentOutOfRangeException("index")
    };
    var deleteFailureGlobal = new FakeGlobalList();
    Expect<ArgumentOutOfRangeException>(() => Wave7TemporaryAddressDelete.Execute(deleteFailureList, deleteFailureGlobal),
        "delete failure propagates after global removal");
    Sequence(["lock", "remove:ip", "unlock"], deleteFailureGlobal.Events, "unlock precedes the fourth ItemIndex read/delete");
    Check(deleteFailureList.Events.Last() == "delete:9", "fourth ItemIndex value is passed unchanged to Delete");

    var getterFailureList = new FakeTemporaryList
    {
        ItemIndices = [0, 0, 0], ItemCount = 1, Values = ["ip"],
        ThrowOnGet = true
    };
    var getterFailureGlobal = new FakeGlobalList();
    Expect<InvalidOperationException>(() => Wave7TemporaryAddressDelete.Execute(getterFailureList, getterFailureGlobal),
        "item access failure propagates");
    Sequence(["lock"], getterFailureGlobal.Events, "item access failure occurs while global lock remains held");

    var unlockFailureList = new FakeTemporaryList { ItemIndices = [0, 0, 0], ItemCount = 1, Values = ["ip"] };
    var unlockFailureGlobal = new FakeGlobalList { UnlockFailure = new InvalidOperationException("unlock") };
    Expect<InvalidOperationException>(() => Wave7TemporaryAddressDelete.Execute(unlockFailureList, unlockFailureGlobal),
        "unlock failure propagates");
    Check(!unlockFailureList.Events.Any(e => e.StartsWith("delete:", StringComparison.Ordinal)),
        "unlock failure skips the list deletion");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

static void Expect<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(message);
}

sealed class FakeTemporaryList : IWave7TemporaryAddressList
{
    private int _itemIndexRead;
    public required int[] ItemIndices { get; init; }
    private int _itemCount;
    public int ItemCount { get { Events.Add("count"); return _itemCount; } set => _itemCount = value; }
    public string[] Values { get; init; } = [];
    public Exception? DeleteFailure { get; init; }
    public bool ThrowOnGet { get; init; }
    public List<string> Events { get; } = [];

    public int ItemIndex
    {
        get
        {
            Events.Add("item-index");
            if (_itemIndexRead >= ItemIndices.Length) throw new InvalidOperationException("unexpected ItemIndex read");
            return ItemIndices[_itemIndexRead++];
        }
    }

    public string GetItem(int index)
    {
        Events.Add($"get:{index}");
        if (ThrowOnGet) throw new InvalidOperationException("get");
        return Values[index];
    }

    public void DeleteItem(int index)
    {
        Events.Add($"delete:{index}");
        if (DeleteFailure is not null) throw DeleteFailure;
    }
}

sealed class FakeGlobalList : IWave7GlobalAddressList
{
    public Exception? RemoveFailure { get; init; }
    public Exception? UnlockFailure { get; init; }
    public List<string> Events { get; } = [];
    public void Lock() => Events.Add("lock");
    public void Remove(string address)
    {
        Events.Add($"remove:{address}");
        if (RemoveFailure is not null) throw RemoveFailure;
    }
    public void Unlock()
    {
        Events.Add("unlock");
        if (UnlockFailure is not null) throw UnlockFailure;
    }
}


