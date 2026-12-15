using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var trace = new List<string>();
var state = new TFrmMainDestroyState
{
    SelfField5A4 = new Resource("self", trace),
    GameZoneList = new Resource("zone-list", trace),
    UpgradeList = new UpgradeListResource(trace),
    ClientSettingGJUseItemsList = new Resource("client-gj-alias", trace),
    ClientSettingBossList = new Resource("client-boss-alias", trace),
    UpdateStream = new Resource("update-stream", trace)
};
for (int i = 0; i < state.StringLists.Length; i++)
    state.StringLists[i] = i is 2 or 8 ? null : new Resource($"strings-{i}", trace);
for (int i = 0; i < state.UiStreams.Length; i++)
    state.UiStreams[i] = i == 4 ? null : new Resource($"ui-{i}", trace);

TFrmMain_FormDestroy.Execute(state);

var expected = new[]
{
    "free:self",
    "free:zone-list",
    "record:0", "record:1", "free:upgrade-list",
    "free:strings-0", "free:strings-1", "free:strings-3", "free:strings-4", "free:strings-5",
    "free:strings-6", "free:strings-7", "free:strings-9", "free:strings-10",
    "free:ui-0", "free:ui-1", "free:ui-2", "free:ui-3", "free:ui-5", "free:update-stream"
};
Check(trace.SequenceEqual(expected), "cleanup order and nil-slot skips");
Check(state.SelfField5A4 is not null, "direct TObject.Free does not nil the private field slot");
Check(state.GameZoneList is null && state.UpgradeList is null && state.UpdateStream is null,
    "FreeAndNil owners are cleared");
Check(state.StringLists.All(x => x is null) && state.UiStreams.All(x => x is null),
    "all list and stream slots are nil after cleanup");
Check(state.ClientSettingGJUseItemsList is null && state.ClientSettingBossList is null,
    "client-settings aliases are explicitly cleared");
Check(TFrmMain_FormDestroy.DragFromShellSelfFieldOffset == 0x5A4 &&
      TFrmMain_FormDestroy.StringListCount == 11 && TFrmMain_FormDestroy.UiStreamCount == 6,
    "recovered slot counts and private field offset");

var repeatTrace = new List<string>();
var repeatState = new TFrmMainDestroyState { SelfField5A4 = new Resource("self", repeatTrace) };
TFrmMain_FormDestroy.Execute(repeatState);
TFrmMain_FormDestroy.Execute(repeatState);
Check(repeatTrace.SequenceEqual(new[] { "free:self", "free:self" }),
    "repeated invocation preserves direct-Free slot behavior rather than silently niling it");

var exceptionTrace = new List<string>();
var exceptionState = new TFrmMainDestroyState
{
    SelfField5A4 = new Resource("self", exceptionTrace),
    GameZoneList = new ThrowingResource(exceptionTrace)
};
try
{
    TFrmMain_FormDestroy.Execute(exceptionState);
    throw new InvalidOperationException("expected resource disposal failure");
}
catch (ApplicationException)
{
    Check(exceptionTrace.SequenceEqual(new[] { "free:self", "free:throws" }),
        "release exception stops later cleanup; no guessed catch/finally");
    Check(exceptionState.GameZoneList is not null, "failing FreeAndNil slot is not cleared");
}

Console.WriteLine("TFrmMain_FormDestroy behavior checks passed.");

sealed class Resource(string name, List<string> trace) : IFormDestroyResource
{
    public void Dispose() => trace.Add($"free:{name}");
}

sealed class ThrowingResource(List<string> trace) : IFormDestroyResource
{
    public void Dispose()
    {
        trace.Add("free:throws");
        throw new ApplicationException("dispose failed");
    }
}

sealed class UpgradeListResource(List<string> trace) : IUpgradeListDestroyResource
{
    public int RecordCount => 2;
    public void DisposeRecord(int index) => trace.Add($"record:{index}");
    public void Dispose() => trace.Add("free:upgrade-list");
}
