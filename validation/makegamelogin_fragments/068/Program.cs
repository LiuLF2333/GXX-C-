using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

TestCancelDoesOnlyDialogOperations();
TestEmptyListRetainsOriginalNoFreeBehavior();
TestAlreadyMarkedListIsNotChangedAndFreed();
TestEncryptTrimInsertSaveOrder();
TestLoadExceptionPropagatesWithoutFree();
TestEncryptExceptionPropagatesWithPartialInMemoryMutation();
TestSaveExceptionPropagatesWithoutFree();
TestDelphiTrimUsesAsciiControlBoundary();
Console.WriteLine("MGL fragment 068 behavior checks passed.");

static void TestCancelDoesOnlyDialogOperations()
{
    var host = new FakeHost { ExecuteResult = false };
    TFrmMainButtonEncryListClick.Execute(host);
    Check(host.Events.SequenceEqual(["filter:*.txt|*.txt", "execute"]), "cancel operation sequence");
    Check(host.CreateCount == 0, "cancel does not create TStringList");
}

static void TestEmptyListRetainsOriginalNoFreeBehavior()
{
    var list = new FakeStringList();
    var host = new FakeHost { List = list };
    TFrmMainButtonEncryListClick.Execute(host);
    Check(host.Events.SequenceEqual(["filter:*.txt|*.txt", "execute", "create", "filename", "load"]), "empty list operation sequence");
    Check(!list.Freed && !list.Saved && list.Values.Count == 0, "empty-list branch neither saves nor frees");
}

static void TestAlreadyMarkedListIsNotChangedAndFreed()
{
    var list = new FakeStringList(TFrmMainButtonEncryListClick.Marker + " suffix", "plain");
    var host = new FakeHost { List = list };
    TFrmMainButtonEncryListClick.Execute(host);
    Check(list.Values.SequenceEqual([TFrmMainButtonEncryListClick.Marker + " suffix", "plain"]), "marker prefix preserves all lines");
    Check(list.Freed && !list.Saved, "marked list is freed without save");
    Check(!host.Events.Any(e => e.StartsWith("encrypt:", StringComparison.Ordinal)), "marked list skips encryption");
    Check(host.Events[^1] == "free", "marked list free is final operation");
}

static void TestEncryptTrimInsertSaveOrder()
{
    var list = new FakeStringList(" \t first \r", "\u00a0second\u00a0", "   ");
    var host = new FakeHost { List = list };
    TFrmMainButtonEncryListClick.Execute(host);

    Check(list.Values.SequenceEqual([TFrmMainButtonEncryListClick.Marker, "ENC[first]", "ENC[\u00a0second\u00a0]", "ENC[]"]), "trim/encrypt/list output");
    Check(list.Saved && list.Freed, "successful rewrite saves then frees");
    Check(host.Events.SequenceEqual([
        "filter:*.txt|*.txt", "execute", "create", "filename", "load",
        "encrypt:first", "encrypt:\u00a0second\u00a0", "encrypt:",
        "insert:0", "filename", "save", "free"]), "full operation order and filename read twice");
}

static void TestLoadExceptionPropagatesWithoutFree()
{
    var failure = new IOException("load failed");
    var list = new FakeStringList { LoadFailure = failure };
    var host = new FakeHost { List = list };
    var caught = Capture(() => TFrmMainButtonEncryListClick.Execute(host));
    Check(ReferenceEquals(caught, failure), "load exception identity propagates");
    Check(!list.Freed && host.Events[^1] == "load", "load exception skips free");
}

static void TestEncryptExceptionPropagatesWithPartialInMemoryMutation()
{
    var failure = new InvalidOperationException("cipher failed");
    var list = new FakeStringList(" first ", " second ", " third ");
    var host = new FakeHost { List = list, EncryptFailureAt = 2, EncryptFailure = failure };
    var caught = Capture(() => TFrmMainButtonEncryListClick.Execute(host));
    Check(ReferenceEquals(caught, failure), "encryption exception identity propagates");
    Check(list.Values.SequenceEqual(["ENC[first]", " second ", " third "]), "prior TStringList entry mutation remains visible");
    Check(!list.Saved && !list.Freed, "encryption exception skips insert/save/free");
    Check(host.Events.TakeLast(2).SequenceEqual(["encrypt:first", "encrypt:second"]), "exception stops at failing encrypt call");
}

static void TestSaveExceptionPropagatesWithoutFree()
{
    var failure = new UnauthorizedAccessException("save failed");
    var list = new FakeStringList("ok");
    list.SaveFailure = failure;
    var host = new FakeHost { List = list };
    var caught = Capture(() => TFrmMainButtonEncryListClick.Execute(host));
    Check(ReferenceEquals(caught, failure), "save exception identity propagates");
    Check(list.Values.SequenceEqual([TFrmMainButtonEncryListClick.Marker, "ENC[ok]"]), "insert and encryption precede save");
    Check(!list.Freed, "save exception skips free");
}

static void TestDelphiTrimUsesAsciiControlBoundary()
{
    Check(TFrmMainButtonEncryListClick.DelphiTrim("\0\u001f x \u001f\0") == "x", "Delphi Trim removes edge chars through U+0020");
    Check(TFrmMainButtonEncryListClick.DelphiTrim("\u00a0x\u00a0") == "\u00a0x\u00a0", "Delphi Trim does not use broader Unicode whitespace");
    Check(TFrmMainButtonEncryListClick.DelphiTrim("  ") == string.Empty, "Delphi Trim handles all-space input");
}

static Exception Capture(Action action)
{
    try { action(); }
    catch (Exception ex) { return ex; }
    throw new InvalidOperationException("Expected exception was not thrown.");
}

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"FAILED: {name}");
}

sealed class FakeHost : IEncryptListHandlerHost
{
    public bool ExecuteResult { get; set; } = true;
    public FakeStringList List { get; set; } = new();
    public List<string> Events { get; } = [];
    public int CreateCount { get; private set; }
    public int EncryptFailureAt { get; set; }
    public Exception? EncryptFailure { get; set; }
    private int _encryptCalls;

    public string OpenDialogFileName
    {
        get { Events.Add("filename"); return "selected.txt"; }
    }

    public void SetOpenDialogFilter(string filter) => Events.Add($"filter:{filter}");
    public bool ExecuteOpenDialog()
    {
        Events.Add("execute");
        return ExecuteResult;
    }

    public IDelphiStringList CreateStringList()
    {
        Events.Add("create");
        CreateCount++;
        List.Events = Events;
        return List;
    }

    public string EncryptListLine(string value)
    {
        Events.Add($"encrypt:{value}");
        _encryptCalls++;
        if (_encryptCalls == EncryptFailureAt) throw EncryptFailure!;
        return $"ENC[{value}]";
    }
}

sealed class FakeStringList(params string[] values) : IDelphiStringList
{
    public List<string> Values { get; } = [.. values];
    public bool Freed { get; private set; }
    public bool Saved { get; private set; }
    public Exception? LoadFailure { get; set; }
    public Exception? SaveFailure { get; set; }
    public List<string>? Events { get; set; }
    public int Count => Values.Count;

    public string this[int index]
    {
        get => Values[index];
        set => Values[index] = value;
    }

    public void LoadFromFile(string fileName)
    {
        Events?.Add("load");
        if (LoadFailure is not null) throw LoadFailure;
    }

    public void Insert(int index, string value)
    {
        Events?.Add($"insert:{index}");
        Values.Insert(index, value);
    }

    public void SaveToFile(string fileName)
    {
        Events?.Add("save");
        if (SaveFailure is not null) throw SaveFailure;
        Saved = true;
    }

    public void Free()
    {
        Events?.Add("free");
        Freed = true;
    }

}
