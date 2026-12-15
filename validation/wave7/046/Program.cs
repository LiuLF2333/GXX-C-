using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

// Differential edge coverage for the exact Delphi FormCreate handler. Existing
// 034 verifies the broad projection; this focuses on captured for-loop bounds,
// side-effect ordering, radio cases and exception-visible partial state.
foreach (byte mode in new byte[] { 0, 1, 2, 255 })
{
    var host = new ProbeHost(mode);
    host.Addr1.Values.AddRange([new Cell(0x01020304), new Cell(0x05060708)]);
    host.Addr2.Values.Add(new Cell(0x0A000001));
    host.Online.Values.AddRange([new Context("first"), new Context(""), new Context("last")]);
    host.Ranges.Values.AddRange([new Range(1, 2), new Range(3, 4)]);

    SafeFilterFormCreatePolicy.Run(host);

    Check(host.Cleared.SequenceEqual(["clear-active", "clear-temporary", "clear-blocked", "clear-ip"]),
        "four list boxes clear in Delphi order");
    Check(host.Addr1.LockCount == 1 && host.Addr1.UnlockCount == 1 && host.Addr1.CountReads == 1,
        "address list 1 captures Count once under the lock and unlocks on the normal path");
    Check(host.Addr2.LockCount == 1 && host.Addr2.UnlockCount == 1 && host.Addr2.CountReads == 1,
        "address list 2 captures Count once under the lock");
    Check(host.Online.CountReads == 1 && host.Online.GetIndexes.SequenceEqual([2, 2, 1, 0, 0]),
        "online snapshot Count is captured once; reverse traversal rereads only objects with nonempty names");
    Check(host.ActiveObjects.Select(x => x.Text).SequenceEqual(["last", "first"]),
        "online AddObject order is reverse source order and skips empty text");
    Check(host.Ranges.CountReads == 1 && host.Ranges.GetIndexes.SequenceEqual([0, 1]),
        "safe range Count is captured once and traversed forward");
    Check(host.Phases.IndexOf("free-online") < host.Phases.IndexOf("safe-lock") &&
          host.Phases.IndexOf("safe-unlock") < host.Phases.IndexOf("config"),
        "temporary snapshot disposal and safe-list unlock precede later phases");
    Check(host.RadioValues.SequenceEqual(mode switch
    {
        0 => [SafeFilterRadio.Disconnect],
        1 => [SafeFilterRadio.AddTemporary],
        2 => [SafeFilterRadio.AddBlocked],
        _ => Array.Empty<SafeFilterRadio>()
    }), "only the matching radio is assigned true; unknown mode performs no radio write");
    Check(host.CheckClient.SequenceEqual([true]) && host.FailMode.SequenceEqual([-7]),
        "byte Boolean uses nonzero semantics and fail-mode index is passed without validation");
}

var addressFailure = new ProbeHost(0);
addressFailure.Addr1.Values.Add(new Cell(42));
addressFailure.Temporary.ThrowOnAdd = true;
Expect<IOException>(() => SafeFilterFormCreatePolicy.Run(addressFailure), "address append error propagates");
Check(addressFailure.Addr1.IsLocked && addressFailure.Addr1.UnlockCount == 0,
    "address-list Add exception leaves Delphi lock held because there is no finally");
Check(addressFailure.Cleared.SequenceEqual(["clear-active", "clear-temporary", "clear-blocked", "clear-ip"]),
    "all list clears remain visible before address fill fails");

var rangeFailure = new ProbeHost(2);
rangeFailure.Ranges.Values.Add(new Range(1, 2));
rangeFailure.ThrowOnIpAdd = true;
Expect<InvalidOperationException>(() => SafeFilterFormCreatePolicy.Run(rangeFailure), "safe list display error propagates");
Check(rangeFailure.Ranges.IsLocked && rangeFailure.Ranges.UnlockCount == 0 && !rangeFailure.Phases.Contains("config"),
    "range rendering exception leaves safe lock held and skips later config projection");

Console.WriteLine("SafeFilter FormCreate differential checks passed.");

static void Check(bool condition, string detail)
{
    if (!condition) throw new InvalidOperationException(detail);
}

static void Expect<T>(Action action, string detail) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(detail);
}

sealed record Cell(int Value) : ISafeFilterIntegerCell;
sealed record Range(int StartAddress, int EndAddress) : ISafeFilterRangeRecord;
sealed record Context(string? Name) : ISafeFilterContextName
{
    public string? DisplayName => Name;
}

interface ISafeFilterContextName { string? DisplayName { get; } }

sealed class AddressList(List<ISafeFilterIntegerCell> values, List<string> phases, string label) : ISafeFilterAddressList
{
    public List<ISafeFilterIntegerCell> Values { get; } = values;
    public int CountReads { get; private set; }
    public int LockCount { get; private set; }
    public int UnlockCount { get; private set; }
    public bool IsLocked { get; private set; }
    public void Lock() { LockCount++; IsLocked = true; phases.Add(label + "-lock"); }
    public int Count { get { CountReads++; phases.Add(label + "-count"); return Values.Count; } }
    public ISafeFilterIntegerCell Get(int index) { phases.Add(label + "-get:" + index); return Values[index]; }
    public void Unlock() { UnlockCount++; IsLocked = false; phases.Add(label + "-unlock"); }
}

sealed class ContextList(List<Context> values, List<string> phases) : ISafeFilterContextList
{
    public List<int> GetIndexes { get; } = [];
    public int CountReads { get; private set; }
    public int Count { get { CountReads++; phases.Add("online-count"); return Values.Count; } }
    public List<Context> Values { get; } = values;
    public object Get(int index) { GetIndexes.Add(index); phases.Add("online-get:" + index); return Values[index]; }
}

sealed class RangeList(List<ISafeFilterRangeRecord> values, List<string> phases) : ISafeFilterRangeList
{
    public List<ISafeFilterRangeRecord> Values { get; } = values;
    public List<int> GetIndexes { get; } = [];
    public int CountReads { get; private set; }
    public int UnlockCount { get; private set; }
    public bool IsLocked { get; private set; }
    public void Lock() { IsLocked = true; phases.Add("safe-lock"); }
    public int Count { get { CountReads++; phases.Add("safe-count"); return Values.Count; } }
    public ISafeFilterRangeRecord Get(int index) { GetIndexes.Add(index); phases.Add("safe-get:" + index); return Values[index]; }
    public void Unlock() { IsLocked = false; UnlockCount++; phases.Add("safe-unlock"); }
}

sealed class StringList(string label, List<string> phases) : ISafeFilterStringList
{
    public List<string> Values { get; } = [];
    public List<(string Text, object Value)> Objects { get; } = [];
    public bool ThrowOnAdd { get; set; }
    public void Clear() { phases.Add("clear-" + label); Values.Clear(); Objects.Clear(); }
    public void Add(string value)
    {
        phases.Add("add-" + label);
        if (ThrowOnAdd) throw new IOException("append failed");
        Values.Add(value);
    }
    public void AddObject(string value, object item) { phases.Add("add-object-" + label); Objects.Add((value, item)); }
}

sealed class ProbeHost : ISafeFilterFormCreateHost
{
    public ProbeHost(byte mode)
    {
        Active = new("active", Phases);
        Temporary = new("temporary", Phases);
        Blocked = new("blocked", Phases);
        IpSection = new("ip", Phases);
        Addr1 = new([], Phases, "addr1");
        Addr2 = new([], Phases, "addr2");
        Online = new([], Phases);
        Ranges = new([], Phases);
        Config = new SafeFilterConfig(1, 2, 3, 4, 5, mode, 255, -7);
    }

    public List<string> Phases { get; } = [];
    public List<string> Cleared => Phases.Where(p => p.StartsWith("clear-", StringComparison.Ordinal)).ToList();
    public StringList Active { get; }
    public StringList Temporary { get; }
    public StringList Blocked { get; }
    public StringList IpSection { get; }
    public AddressList Addr1 { get; }
    public AddressList Addr2 { get; }
    public ContextList Online { get; }
    public RangeList Ranges { get; }
    public SafeFilterConfig Config { get; }
    public bool ThrowOnIpAdd { get; set; }
    public List<SafeFilterRadio> RadioValues { get; } = [];
    public List<bool> CheckClient { get; } = [];
    public List<int> FailMode { get; } = [];
    public List<(string Text, object Value)> ActiveObjects => Active.Objects;

    public ISafeFilterStringList ActiveItems => Active;
    public ISafeFilterStringList TemporaryItems => Temporary;
    public ISafeFilterStringList BlockedItems => Blocked;
    public ISafeFilterStringList IpSectionItems => IpSection;
    public ISafeFilterAddressList AddressList1 => Addr1;
    public ISafeFilterAddressList AddressList2 => Addr2;
    public ISafeFilterRangeList SafeRanges => Ranges;

    public ISafeFilterContextList CreateOnlineContextSnapshot() { Phases.Add("online-create"); return Online; }
    public object GetOnlineContext(ISafeFilterContextList snapshot, int index) => ((ContextList)snapshot).Get(index);
    public string? GetOnlineContextDisplayName(object context) { Phases.Add("online-name"); return ((Context)context).DisplayName; }
    public void FreeOnlineContextSnapshot(ISafeFilterContextList snapshot) => Phases.Add("free-online");
    public string FormatIpAddress(int address) { Phases.Add("format"); return address.ToString(System.Globalization.CultureInfo.InvariantCulture); }
    public void AddIpSectionItem(string displayText, object rangeRecord)
    {
        Phases.Add("add-ip");
        if (ThrowOnIpAdd) throw new InvalidOperationException("ip append failed");
        IpSection.AddObject(displayText, rangeRecord);
    }
    public SafeFilterConfig ReadSafeConfig() { Phases.Add("config"); return Config; }
    public void SetSpinValue(string control, int value) => Phases.Add("spin:" + control);
    public void SetRadioChecked(SafeFilterRadio radio, bool value) { if (value) RadioValues.Add(radio); }
    public void SetCheckClient(bool value) => CheckClient.Add(value);
    public void SetClientFailMode(int index) => FailMode.Add(index);
}
