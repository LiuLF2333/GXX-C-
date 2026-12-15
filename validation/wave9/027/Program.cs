using GameOfGeeM2.CSharp.LogDataServer.RecoveredSlices;

var changing = new ProbeHost(1, 3)
{
    OnLock = host => host.CurrentIndex = 2,
    OnDeleteGlobal = host => host.CurrentIndex = 0
};
Wave9_027_RemoteQueryDeleteSelectionPolicy.Execute(changing);
Check(changing.Events.SequenceEqual(new[]
{
    "index:1", "index:1", "count:3", "lock", "index:2", "delete-global:2",
    "unlock", "index:0", "delete-ui:0", "save"
}), "handler rereads live selection and preserves lock/delete/save order");

var noSelection = new ProbeHost(-1, 3);
Wave9_027_RemoteQueryDeleteSelectionPolicy.Execute(noSelection);
Check(noSelection.Events.SequenceEqual(new[] { "index:-1" }), "negative selection exits after the first read");

var outOfRange = new ProbeHost(4, 4);
Wave9_027_RemoteQueryDeleteSelectionPolicy.Execute(outOfRange);
Check(outOfRange.Events.SequenceEqual(new[] { "index:4", "index:4", "count:4" }),
    "out-of-range selection performs no lock, mutation, or save");

var throwing = new ProbeHost(0, 1) { GlobalDeleteFailure = new InvalidOperationException("global delete") };
try
{
    Wave9_027_RemoteQueryDeleteSelectionPolicy.Execute(throwing);
    throw new Exception("expected global deletion failure");
}
catch (InvalidOperationException ex) when (ex.Message == "global delete") { }
Check(throwing.Events.SequenceEqual(new[]
{
    "index:0", "index:0", "count:1", "lock", "index:0", "delete-global:0", "unlock"
}), "global delete failure still unlocks and skips later operations");

Console.WriteLine("Wave9/027 remote-query delete selection checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class ProbeHost(int initialIndex, int itemCount) : IWave9_027_RemoteQueryDeleteHost
{
    public List<string> Events { get; } = [];
    public int CurrentIndex { get; set; } = initialIndex;
    public int ItemIndex { get { Events.Add($"index:{CurrentIndex}"); return CurrentIndex; } }
    public int ItemCount { get { Events.Add($"count:{itemCount}"); return itemCount; } }
    public Action<ProbeHost>? OnLock { get; init; }
    public Action<ProbeHost>? OnDeleteGlobal { get; init; }
    public Exception? GlobalDeleteFailure { get; init; }

    public IDisposable LockControlIps()
    {
        Events.Add("lock");
        OnLock?.Invoke(this);
        return new Lease(() => Events.Add("unlock"));
    }

    public void DeleteGlobalItem(int index)
    {
        Events.Add($"delete-global:{index}");
        if (GlobalDeleteFailure is not null) throw GlobalDeleteFailure;
        OnDeleteGlobal?.Invoke(this);
    }

    public void DeleteVisibleItem(int index) => Events.Add($"delete-ui:{index}");
    public void SaveGlobalList() => Events.Add("save");

    private sealed class Lease(Action release) : IDisposable
    {
        private Action? _release = release;
        public void Dispose() => Interlocked.Exchange(ref _release, null)?.Invoke();
    }
}
