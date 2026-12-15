using GameOfGeeM2.CSharp.MicroServer.RecoveredHandlers;

var host = new FakeTempPopupState { ItemsCountValue = 3, ItemIndexValue = 1 };
TempPopupPolicy.Apply(host);
Sequence(host.Events,
    "get-count", "set-sort:True", "get-sort", "set-clear:True", "get-sort",
    "set-add-all:True", "get-index", "get-index", "get-count", "set-delete:True", "set-add:True");
Check(host.SortEnabledValue && host.ClearEnabledValue && host.AddAllToBlockEnabledValue &&
      host.DeleteEnabledValue && host.AddToBlockEnabledValue, "selected valid row enables all five menu actions");

host = new FakeTempPopupState { ItemsCountValue = 0, ItemIndexValue = -1 };
TempPopupPolicy.Apply(host);
Check(!host.SortEnabledValue && !host.ClearEnabledValue && !host.AddAllToBlockEnabledValue &&
      !host.DeleteEnabledValue && !host.AddToBlockEnabledValue, "empty list and negative index disable every action");
Check(host.Events.Count(e => e == "get-index") == 1, "negative first index short-circuits second ItemIndex read");
Check(host.Events.Count(e => e == "get-count") == 1, "negative first index skips selection count read");

host = new FakeTempPopupState { ItemsCountValue = 2, ItemIndexValue = 2 };
TempPopupPolicy.Apply(host);
Check(!host.DeleteEnabledValue && !host.AddToBlockEnabledValue, "index equal to Count is not selected");
Check(host.Events.Count(e => e == "get-index") == 2 && host.Events.Count(e => e == "get-count") == 2,
    "selection branch rereads ItemIndex and Count after earlier menu projection");

host = new FakeTempPopupState { ItemsCountValue = 2, ItemIndexValue = 0, SortSetterMutates = false };
TempPopupPolicy.Apply(host);
Check(!host.ClearEnabledValue && !host.AddAllToBlockEnabledValue,
    "dependent menu actions read the Sort.Enabled property after the setter, not the Count snapshot");

host = new FakeTempPopupState { ItemsCountValue = 1, ItemIndexValue = -1, ThrowOn = "get-index" };
Expect<InvalidOperationException>(() => TempPopupPolicy.Apply(host), "first selection read failure propagates");
Check(!host.Events.Contains("set-delete:False"), "selection getter exception skips subsequent setters");

host = new FakeTempPopupState { ItemsCountValue = 1, ItemIndexValue = 0, ThrowOn = "set-clear" };
Expect<InvalidOperationException>(() => TempPopupPolicy.Apply(host), "clear setter failure propagates");
Check(!host.Events.Contains("get-index"), "menu projection failure stops before selection checks");

Console.WriteLine("Wave7/068 temporary popup checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
static void Sequence(IReadOnlyList<string> actual, params string[] expected)
{
    if (!actual.SequenceEqual(expected))
        throw new InvalidOperationException($"Expected [{string.Join(",", expected)}], got [{string.Join(",", actual)}]");
}
static void Expect<T>(Action action, string message) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidOperationException("Expected " + typeof(T).Name + ": " + message);
}

sealed class FakeTempPopupState : ITempPopupState
{
    public int ItemsCountValue { get; set; }
    public int ItemIndexValue { get; set; }
    public bool SortEnabledValue { get; private set; }
    public bool ClearEnabledValue { get; private set; }
    public bool AddAllToBlockEnabledValue { get; private set; }
    public bool DeleteEnabledValue { get; private set; }
    public bool AddToBlockEnabledValue { get; private set; }
    public bool SortSetterMutates { get; set; } = true;
    public string? ThrowOn { get; set; }
    public List<string> Events { get; } = [];

    private void MaybeThrow(string operation)
    {
        if (ThrowOn == operation) throw new InvalidOperationException(operation);
    }
    public int ItemsCount { get { Events.Add("get-count"); MaybeThrow("get-count"); return ItemsCountValue; } }
    public int ItemIndex { get { Events.Add("get-index"); MaybeThrow("get-index"); return ItemIndexValue; } }
    public bool SortEnabled
    {
        get { Events.Add("get-sort"); MaybeThrow("get-sort"); return SortEnabledValue; }
        set { Events.Add("set-sort:" + value); MaybeThrow("set-sort"); SortEnabledValue = SortSetterMutates ? value : false; }
    }
    public bool ClearEnabled { get => ClearEnabledValue; set { Events.Add("set-clear:" + value); MaybeThrow("set-clear"); ClearEnabledValue = value; } }
    public bool AddAllToBlockEnabled { get => AddAllToBlockEnabledValue; set { Events.Add("set-add-all:" + value); MaybeThrow("set-add-all"); AddAllToBlockEnabledValue = value; } }
    public bool DeleteEnabled { get => DeleteEnabledValue; set { Events.Add("set-delete:" + value); MaybeThrow("set-delete"); DeleteEnabledValue = value; } }
    public bool AddToBlockEnabled { get => AddToBlockEnabledValue; set { Events.Add("set-add:" + value); MaybeThrow("set-add"); AddToBlockEnabledValue = value; } }
}
