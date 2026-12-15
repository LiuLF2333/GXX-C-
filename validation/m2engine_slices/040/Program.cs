using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredSlices;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var defaults = GameConfigItemDropValues.DelphiDefaults();
Assert(!defaults.DropUseItem, "Delphi default DropUseItem is false");
Assert(defaults.DieRedDropUseItemOneRate == 20, "Delphi red-name rate default is 20");
Assert(defaults.DieDropUseItemRates.Count == 30, "THumanUseItems rate array has 30 slots");
Assert(Enumerable.Range(0, 30).All(i => defaults.GetRate(i) == 30), "all 30 rate defaults should be 30");
defaults.SetRate(29, 777);
Assert(defaults.GetRate(29) == 777, "slot 29 is valid");
AssertThrows<ArgumentOutOfRangeException>(() => defaults.GetRate(30), "slot 30 must be rejected");
AssertThrows<ArgumentOutOfRangeException>(() => defaults.SetRate(-1, 0), "negative slot must be rejected");
AssertThrows<ArgumentException>(() => GameConfigItemDropValues.FromValues(false, 20, new int[29]), "wrong backing-array length must be rejected");

var store = new RecordingStore();
var values = GameConfigItemDropValues.DelphiDefaults();
var editor = new GameConfigItemDropPersistence(store, values);
editor.Load();
Assert(store.Calls[0] == "RB:Setup:DropUseItem", "load must first read DropUseItem");
Assert(store.Calls[1] == "RI:Setup:DieRedDropUseItemOneRate:-1", "load must probe the single rate before writing defaults");
Assert(store.Calls[2] == "WI:Setup:DieRedDropUseItemOneRate:20", "negative single rate should materialize Delphi default");
Assert(store.Calls[3] == "RI:Setup:DieRedDropUseItemOneRate:20", "single rate must then be read back");
Assert(store.Calls.Count == 4 + 30 * 3, "load should process every rate index 0..29");
for (int i = 0; i < 30; i++)
{
    int start = 4 + i * 3;
    string key = "DieDropUseItemRates" + i;
    Assert(store.Calls[start] == $"RI:Setup:{key}:-1", $"slot {i}: probe key order/default");
    Assert(store.Calls[start + 1] == $"WI:Setup:{key}:30", $"slot {i}: write default");
    Assert(store.Calls[start + 2] == $"RI:Setup:{key}:30", $"slot {i}: read back after default write");
}
Assert(values.GetRate(29) == 30, "load should fill final slot");

// Existing nonnegative settings are not default-written and replace live defaults.
var existingStore = new RecordingStore
{
    BoolValues = new Dictionary<string, bool> { ["DropUseItem"] = true },
    IntValues = new Dictionary<string, int> { ["DieRedDropUseItemOneRate"] = 44 }
};
for (int i = 0; i < 30; i++) existingStore.IntValues["DieDropUseItemRates" + i] = 100 + i;
var existingValues = GameConfigItemDropValues.DelphiDefaults();
new GameConfigItemDropPersistence(existingStore, existingValues).Load();
Assert(existingValues.DropUseItem && existingValues.DieRedDropUseItemOneRate == 44, "existing config values should override defaults");
Assert(existingValues.GetRate(0) == 100 && existingValues.GetRate(29) == 129, "all existing rate entries should load");
Assert(!existingStore.Calls.Any(call => call.StartsWith("WI:", StringComparison.Ordinal)), "nonnegative entries must not be rewritten");

// Mutations made before Open are ignored; live changes mark dirty but do not request a broadcast.
var mutationStore = new RecordingStore();
var mutationValues = GameConfigItemDropValues.DelphiDefaults();
var mutation = new GameConfigItemDropPersistence(mutationStore, mutationValues);
mutation.SetDieDropUseItemRate(0, 91);
Assert(mutationValues.GetRate(0) == 30 && !mutation.IsDirty, "boOpened guard should ignore pre-open changes");
mutation.Open();
mutation.SetDropUseItem(true);
mutation.SetDieRedDropUseItemOneRate(73);
mutation.SetDieDropUseItemRate(29, 999);
Assert(mutation.IsDirty && !mutation.ShouldSendServerConfig, "item-drop controls mark modified without broadcast flag");

mutationStore.Calls.Clear();
mutation.Save();
Assert(mutationStore.Calls.Count == 32, "save writes bool, single rate, then all 30 rates");
Assert(mutationStore.Calls[0] == "WB:Setup:DropUseItem:True", "save must write bool first");
Assert(mutationStore.Calls[1] == "WI:Setup:DieRedDropUseItemOneRate:73", "save must write one-rate second");
for (int i = 0; i < 30; i++)
    Assert(mutationStore.Calls[i + 2] == $"WI:Setup:DieDropUseItemRates{i}:{(i == 29 ? 999 : 30)}", $"save key/value order at index {i}");
Assert(!mutation.IsDirty && !mutation.ShouldSendServerConfig, "successful uModValue resets dirty/send flags");

// A write exception stops at the throwing call and prevents the trailing uModValue.
var failingStore = new RecordingStore { ThrowOnCallNumber = 8 };
var failingValues = GameConfigItemDropValues.DelphiDefaults();
var failing = new GameConfigItemDropPersistence(failingStore, failingValues);
failing.Open();
failing.SetDieDropUseItemRate(0, 88);
AssertThrows<IOException>(() => failing.Save(), "write failure must propagate");
Assert(failingStore.Calls.Count == 8, "later config keys must not be attempted after a write fails");
Assert(failing.IsDirty && !failing.ShouldSendServerConfig, "failed save must retain dirty state and avoid broadcast");
Assert(failingStore.Calls[^1] == "WI:Setup:DieDropUseItemRates5:30", "failure should occur at the eighth persistence operation");

Console.WriteLine("GameConfig item-drop defaults, 30-slot load/save order, and failure-state checks passed.");

static void AssertThrows<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException(message);
}

sealed class RecordingStore : IGameConfigItemDropStore
{
    public List<string> Calls { get; } = new();
    public Dictionary<string, bool> BoolValues { get; init; } = new(StringComparer.Ordinal);
    public Dictionary<string, int> IntValues { get; init; } = new(StringComparer.Ordinal);
    public int ThrowOnCallNumber { get; init; }

    public bool ReadBool(string section, string key, bool defaultValue)
    {
        Record($"RB:{section}:{key}");
        return BoolValues.TryGetValue(key, out bool value) ? value : defaultValue;
    }

    public int ReadInteger(string section, string key, int defaultValue)
    {
        Record($"RI:{section}:{key}:{defaultValue}");
        return IntValues.TryGetValue(key, out int value) ? value : defaultValue;
    }

    public void WriteBool(string section, string key, bool value)
    {
        Record($"WB:{section}:{key}:{value}");
        BoolValues[key] = value;
    }

    public void WriteInteger(string section, string key, int value)
    {
        Record($"WI:{section}:{key}:{value}");
        IntValues[key] = value;
    }

    private void Record(string call)
    {
        Calls.Add(call);
        if (ThrowOnCallNumber != 0 && Calls.Count == ThrowOnCallNumber)
            throw new IOException("simulated INI write failure");
    }
}
