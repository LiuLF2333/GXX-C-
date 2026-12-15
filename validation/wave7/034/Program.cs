using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var host = new FakeHost();
host.Addr1.Values.AddRange([new FakeCell(0x01020304), new FakeCell(0x05060708)]);
host.Addr2.Values.Add(new FakeCell(0x090A0B0C));
host.Online.Values.AddRange([
    new FakeContext("first"), new FakeContext(""), new FakeContext(null), new FakeContext("last")
]);
host.SafeRanges.Values.AddRange([new FakeRange(1, 2), new FakeRange(unchecked((int)0x7F000001), -1)]);
host.Config = new SafeFilterConfig(80, 11, 12, 21, 22, 2, 0xFF, 3);
SafeFilterFormCreatePolicy.Run(host);

Check(host.Events.Take(4).SequenceEqual(["clear-active", "clear-temporary", "clear-blocked", "clear-ip-section"]),
    "all four listboxes clear first and in source order");
Check(host.Temporary.Values.SequenceEqual(["1.2.3.4", "5.6.7.8"]), "first address list fills temporary list in forward order");
Check(host.Blocked.Values.SequenceEqual(["9.10.11.12"]), "second address list fills blocked list");
Check(host.Active.Objects.Count == 2 && host.Active.Objects[0].Text == "last" && host.Active.Objects[1].Text == "first",
    "online list is traversed backward and empty/nil display strings are skipped");
Check(ReferenceEquals(host.Active.Objects[0].Value, host.Online.Values[3]), "active row stores the source object identity");
Check(host.Online.ReadIndexes.SequenceEqual([3, 3, 2, 1, 0, 0]), "nonempty names cause a second indexed object read; empty names do not");
Check(host.IpRanges.SequenceEqual([
    ("0.0.0.1 - 0.0.0.2", (object)host.SafeRanges.Values[0]),
    ("127.0.0.1 - 255.255.255.255", (object)host.SafeRanges.Values[1])
]), "IP section items use start - end text and attach the range object");
Check(host.Events.IndexOf("free-online") < host.Events.IndexOf("safe-lock"), "temporary online snapshot is freed before safe-list processing");
Check(host.Events.IndexOf("safe-unlock") < host.Events.IndexOf("config-read"), "config projection occurs after safe-list unlock");
Check(host.SpinWrites.SequenceEqual([
    ("seIPMaxContext", 80), ("seIPCountLimitTime01", 11), ("seIPCountLimit01", 12),
    ("seIPCountLimitTime02", 21), ("seIPCountLimit02", 22)
]), "five spin values map in exact source order");
Check(host.RadioWrites.SequenceEqual([(SafeFilterRadio.AddBlocked, true)]), "mode 2 sets only the add-blocked radio");
Check(host.CheckClientWrites.SequenceEqual([true]) && host.FailModeWrites.SequenceEqual([3]), "last two config fields project to their controls");

// The Delphi handler has no try/finally around address-list locks.
var addressFailure = new FakeHost();
addressFailure.Addr1.Values.Add(new FakeCell(1));
addressFailure.Temporary.OnAdd = _ => throw new IOException("add failed");
bool addPropagated = false;
try { SafeFilterFormCreatePolicy.Run(addressFailure); }
catch (IOException ex) when (ex.Message == "add failed") { addPropagated = true; }
Check(addPropagated && addressFailure.Addr1.Locked && addressFailure.Addr1.UnlockCount == 0,
    "destination exception propagates and source lock is not released without a finally");
Check(addressFailure.Events.Take(4).SequenceEqual(["clear-active", "clear-temporary", "clear-blocked", "clear-ip-section"]),
    "partial clear mutations remain visible when a later step fails");

// Likewise, failure while displaying a safe range leaves the safe list locked and skips config writes.
var safeFailure = new FakeHost();
safeFailure.SafeRanges.Values.Add(new FakeRange(1, 2));
safeFailure.FailOnAddIp = true;
bool ipFailurePropagated = false;
try { SafeFilterFormCreatePolicy.Run(safeFailure); }
catch (InvalidOperationException ex) when (ex.Message == "range display failed") { ipFailurePropagated = true; }
Check(ipFailurePropagated && safeFailure.SafeRanges.Locked && safeFailure.SafeRanges.UnlockCount == 0,
    "safe range display exception propagates before unlock");
Check(!safeFailure.Events.Contains("config-read"), "config is not read after range rendering fails");

// Unrecognized radio mode leaves every radio untouched; config booleans follow Delphi nonzero semantics.
var unknownMode = new FakeHost { Config = new SafeFilterConfig(1, 2, 3, 4, 5, 255, 0, -1) };
SafeFilterFormCreatePolicy.Run(unknownMode);
Check(unknownMode.RadioWrites.Count == 0, "unknown radio mode writes no radio");
Check(unknownMode.CheckClientWrites.SequenceEqual([false]) && unknownMode.FailModeWrites.SequenceEqual([-1]),
    "byte-to-Boolean and unrestricted combo index are passed through");

Console.WriteLine("SafeFilter FormCreate behavior checks passed.");

sealed class FakeCell(int value) : ISafeFilterIntegerCell
{
    public int Value { get { return value; } }
}

sealed class FakeContext(string? displayName) : ISafeFilterContextName
{
    public string? DisplayName => displayName;
}

interface ISafeFilterContextName
{
    string? DisplayName { get; }
}

sealed class FakeContextList(List<FakeContext> values, List<string> events) : ISafeFilterContextList
{
    public List<FakeContext> Values { get; } = values;
    public List<int> ReadIndexes { get; } = [];
    public int Count { get { events.Add("online-count"); return Values.Count; } }
    public object Get(int index) { ReadIndexes.Add(index); events.Add($"online-get:{index}"); return Values[index]; }
}

sealed record FakeRange(int StartAddress, int EndAddress) : ISafeFilterRangeRecord;

sealed class FakeAddressList(List<ISafeFilterIntegerCell> initialValues, string name, List<string> events) : ISafeFilterAddressList
{
    public bool Locked { get; private set; }
    public int UnlockCount { get; private set; }
    public List<ISafeFilterIntegerCell> Values { get; } = initialValues;
    public void Lock() { events.Add($"{name}-lock"); Locked = true; }
    public int Count { get { events.Add($"{name}-count"); return Values.Count; } }
    public ISafeFilterIntegerCell Get(int index) { events.Add($"{name}-get:{index}"); return Values[index]; }
    public void Unlock() { events.Add($"{name}-unlock"); Locked = false; UnlockCount++; }
}

sealed class FakeRangeList(List<ISafeFilterRangeRecord> initialValues, List<string> events) : ISafeFilterRangeList
{
    private readonly List<ISafeFilterRangeRecord> values = initialValues;
    public bool Locked { get; private set; }
    public int UnlockCount { get; private set; }
    public List<ISafeFilterRangeRecord> Values { get; } = initialValues;
    public void Lock() { events.Add("safe-lock"); Locked = true; }
    public int Count { get { events.Add("safe-count"); return Values.Count; } }
    public ISafeFilterRangeRecord Get(int index) { events.Add($"safe-get:{index}"); return Values[index]; }
    public void Unlock() { events.Add("safe-unlock"); Locked = false; UnlockCount++; }
}

sealed class FakeStringList(string name, List<string> events) : ISafeFilterStringList
{
    public List<string> Values { get; } = [];
    public List<(string Text, object Value)> Objects { get; } = [];
    public Action<string>? OnAdd { get; set; }
    public void Clear() { events.Add($"clear-{name}"); Values.Clear(); Objects.Clear(); }
    public void Add(string value) { events.Add($"add-{name}:{value}"); OnAdd?.Invoke(value); Values.Add(value); }
    public void AddObject(string value, object item) { events.Add($"add-object-{name}:{value}"); Objects.Add((value, item)); }
}

sealed class FakeHost : ISafeFilterFormCreateHost
{
    public List<string> Events { get; } = [];
    public FakeStringList Active { get; }
    public FakeStringList Temporary { get; }
    public FakeStringList Blocked { get; }
    public FakeStringList IpSection { get; }
    public FakeAddressList Addr1 { get; }
    public FakeAddressList Addr2 { get; }
    public FakeRangeList SafeRanges { get; }
    public FakeContextList Online { get; }
    public List<(string, object)> IpRanges { get; } = [];
    public List<(string, int)> SpinWrites { get; } = [];
    public List<(SafeFilterRadio, bool)> RadioWrites { get; } = [];
    public List<bool> CheckClientWrites { get; } = [];
    public List<int> FailModeWrites { get; } = [];
    public bool FailOnAddIp { get; set; }
    public SafeFilterConfig Config { get; set; } = new(0, 0, 0, 0, 0, 0, 0, 0);
    public ISafeFilterStringList ActiveItems => Active;
    public ISafeFilterStringList TemporaryItems => Temporary;
    public ISafeFilterStringList BlockedItems => Blocked;
    public ISafeFilterStringList IpSectionItems => IpSection;
    public ISafeFilterAddressList AddressList1 => Addr1;
    public ISafeFilterAddressList AddressList2 => Addr2;
    ISafeFilterRangeList ISafeFilterFormCreateHost.SafeRanges => SafeRanges;

    public FakeHost()
    {
        Active = new("active", Events);
        Temporary = new("temporary", Events);
        Blocked = new("blocked", Events);
        IpSection = new("ip-section", Events);
        Addr1 = new([], "addr1", Events);
        Addr2 = new([], "addr2", Events);
        SafeRanges = new([], Events);
        Online = new([], Events);
    }

    public ISafeFilterContextList CreateOnlineContextSnapshot() { Events.Add("create-online"); return Online; }
    public object GetOnlineContext(ISafeFilterContextList snapshot, int index) => ((FakeContextList)snapshot).Get(index);
    public string? GetOnlineContextDisplayName(object context) { Events.Add("online-name"); return ((ISafeFilterContextName)context).DisplayName; }
    public void FreeOnlineContextSnapshot(ISafeFilterContextList snapshot) { Events.Add("free-online"); }
    public string FormatIpAddress(int address)
    {
        Events.Add($"format:{address:X8}");
        uint n = unchecked((uint)address);
        return $"{(int)((n >> 24) & 255)}.{(int)((n >> 16) & 255)}.{(int)((n >> 8) & 255)}.{(int)(n & 255)}";
    }
    public void AddIpSectionItem(string displayText, object rangeRecord)
    {
        Events.Add("add-ip");
        if (FailOnAddIp) throw new InvalidOperationException("range display failed");
        IpRanges.Add((displayText, rangeRecord));
    }
    public SafeFilterConfig ReadSafeConfig() { Events.Add("config-read"); return Config; }
    public void SetSpinValue(string control, int value) { Events.Add($"spin:{control}"); SpinWrites.Add((control, value)); }
    public void SetRadioChecked(SafeFilterRadio radio, bool value) { Events.Add($"radio:{radio}"); RadioWrites.Add((radio, value)); }
    public void SetCheckClient(bool value) { Events.Add("check-client"); CheckClientWrites.Add(value); }
    public void SetClientFailMode(int index) { Events.Add("fail-mode"); FailModeWrites.Add(index); }
}



