using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void CheckRetry(FakeHost host, ushort id, long attempt, long nParam1, string item)
{
    Check(host.Retries.Count == 1, "exactly one delayed retry");
    var retry = host.Retries[0];
    Check(retry.Ident == id && retry.Attempt == attempt && retry.NParam1 == nParam1 &&
          retry.Item == item && retry.Delay == 500, "retry uses recovered message fields and 500ms delay");
}

Check(RecoveredClientMessageIds.RcmUnbindItem == 10000 &&
      RecoveredClientMessageIds.RcmAutoUnbindItem == 10001 &&
      RecoveredClientMessageIds.RcmAutoUnbindItemAuto == 10012, "exact private message IDs");

var irrelevant = new FakeHost();
Check(!ClientMessageDispatchPolicy.Dispatch(new(95, 0, 0, "x"), irrelevant), "unrelated message passes through");
Check(irrelevant.Retries.Count == 0 && irrelevant.ManualAttempts == 0, "unrelated message has no effects");

var success = new FakeHost
{
    Tick = 1_000,
    Manual = new ManualEatingState("", "", 0),
    ManualResult = true
};
Check(ClientMessageDispatchPolicy.Dispatch(new(10000, 0, 0, "red potion"), success), "manual message recognized");
Check(success.ManualAttempts == 1 && success.LastManualHero == false && success.LastManualItem == "red potion" &&
      success.Retries.Count == 0, "available manual potion unbinds immediately");

var busy = new FakeHost
{
    Tick = 10_000,
    Manual = new ManualEatingState("potion in use", "next potion queued", 0)
};
Check(ClientMessageDispatchPolicy.Dispatch(new(10000, 1, 0, "blue potion"), busy), "busy player message recognized");
Check(busy.ManualAttempts == 0 && busy.ManualClears == 0, "waiting item prevents stale-clear and unbind");
CheckRetry(busy, 10000, 2, 0, "blue potion");

var staleSelf = new FakeHost
{
    Tick = 5_002,
    Manual = new ManualEatingState("old potion", "", 1),
    ManualResult = false
};
ClientMessageDispatchPolicy.Dispatch(new(10000, 0, 0, "new potion"), staleSelf);
Check(staleSelf.ManualClears == 1 && !staleSelf.LastClearHero && staleSelf.LastClearResetIndex,
      "self stale item clears name and item index when elapsed time is strictly over 5 seconds");
Check(staleSelf.ManualAttempts == 1, "self retries only when unbind lookup fails");
CheckRetry(staleSelf, 10000, 1, 0, "new potion");

var exactTimeout = new FakeHost
{
    Tick = 5_001,
    Manual = new ManualEatingState("still active", "", 1),
    ManualResult = true
};
ClientMessageDispatchPolicy.Dispatch(new(10000, 0, 0, "new potion"), exactTimeout);
Check(exactTimeout.ManualClears == 0 && exactTimeout.ManualAttempts == 0,
      "elapsed exactly 5 seconds does not clear while eating-name remains busy");
CheckRetry(exactTimeout, 10000, 1, 0, "new potion");

var hero = new FakeHost
{
    Tick = 9_001,
    Manual = new ManualEatingState("hero potion", "", 3_999),
    ManualResult = false
};
ClientMessageDispatchPolicy.Dispatch(new(10000, 0, 1, "hero tonic"), hero);
Check(hero.ManualClears == 1 && hero.LastClearHero && !hero.LastClearResetIndex,
      "hero stale clear leaves player item-index state alone");
Check(hero.ManualAttempts == 1 && hero.LastManualHero, "hero branch uses hero unbind adapter");
CheckRetry(hero, 10000, 1, 1, "hero tonic");

var wrap = new FakeHost
{
    Tick = 6_000,
    Manual = new ManualEatingState("wrapped timer", "", uint.MaxValue - 10_000),
    ManualResult = true
};
ClientMessageDispatchPolicy.Dispatch(new(10000, 0, 0, "item"), wrap);
Check(wrap.ManualClears == 1 && wrap.ManualAttempts == 1,
      "DWORD elapsed subtraction preserves tick wrap behavior");

var attemptLimit = new FakeHost { Auto = new AutomaticEatingState("busy", 0), Tick = 20_000 };
Check(ClientMessageDispatchPolicy.Dispatch(new(10001, 3, 0, "auto item"), attemptLimit), "auto unbind ID recognized");
Check(attemptLimit.AutoReads == 0 && attemptLimit.AutoAttempts == 0 && attemptLimit.Retries.Count == 0,
      "wParam >= 3 terminates without state reads or retry");

var autoBusy = new FakeHost
{
    Tick = 50_002,
    Auto = new AutomaticEatingState("stale", 45_001),
    AutoResult = false
};
ClientMessageDispatchPolicy.Dispatch(new(10012, 2, 9, "auto potion"), autoBusy);
Check(autoBusy.AutoClears == 1 && autoBusy.AutoAttempts == 1, "auto branch clears stale item then tries auto unbind");
CheckRetry(autoBusy, 10012, 3, 0, "auto potion");

var autoOccupied = new FakeHost
{
    Tick = 100,
    Auto = new AutomaticEatingState("still eating", 0),
    AutoResult = true
};
ClientMessageDispatchPolicy.Dispatch(new(10001, 0, 0, "next potion"), autoOccupied);
Check(autoOccupied.AutoAttempts == 0, "occupied automatic item is not unbound again");
CheckRetry(autoOccupied, 10001, 1, 0, "next potion");

Console.WriteLine("Client message dispatch policy checks passed.");

sealed class FakeHost : IUnbindDispatchHost
{
    public uint Tick { get; set; }
    public uint TickCount => Tick;
    public ManualEatingState Manual { get; set; }
    public AutomaticEatingState Auto { get; set; }
    public bool ManualResult { get; set; }
    public bool AutoResult { get; set; }
    public int ManualAttempts { get; private set; }
    public int AutoAttempts { get; private set; }
    public int AutoReads { get; private set; }
    public int ManualClears { get; private set; }
    public int AutoClears { get; private set; }
    public bool LastClearHero { get; private set; }
    public bool LastClearResetIndex { get; private set; }
    public bool LastManualHero { get; private set; }
    public string LastManualItem { get; private set; } = "";
    public List<(ushort Ident, long Attempt, long NParam1, string Item, uint Delay)> Retries { get; } = new();

    public ManualEatingState GetManualEatingState(bool hero) => Manual;
    public AutomaticEatingState GetAutomaticEatingState() { AutoReads++; return Auto; }
    public void ClearManualEatingItem(bool hero, bool resetEatingIndex)
    {
        ManualClears++;
        LastClearHero = hero;
        LastClearResetIndex = resetEatingIndex;
        Manual = Manual with { EatingItemName = "" };
    }
    public void ClearAutomaticEatingItem() { AutoClears++; Auto = Auto with { EatingItemName = "" }; }
    public bool TryUnbindManualItem(bool hero, string itemName)
    {
        ManualAttempts++;
        LastManualHero = hero;
        LastManualItem = itemName;
        return ManualResult;
    }
    public bool TryUnbindAutomaticItem(string itemName) { AutoAttempts++; return AutoResult; }
    public void ScheduleRetry(ushort messageIdent, long nextAttempt, long nParam1, string itemName, uint delayMilliseconds) =>
        Retries.Add((messageIdent, nextAttempt, nParam1, itemName, delayMilliseconds));
}


