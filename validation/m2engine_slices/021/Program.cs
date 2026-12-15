using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// Open stores the absolute expiration tick using unsigned 32-bit millisecond math.
var state = new ForeverFrozenState { ContinuousMagic = true };
var effects = new FakeEffects();
effects.State = state;
FrozenStatusPolicy.OpenForeverFrozen(state, nowTick: 10_000, durationSeconds: 3,
    FrozenTargetRace.Player, "冻结 %d 秒，冻结 %d 秒", effects);
Check(state.IsFrozen && state.DeadlineTick == 13_000, "active status and deadline");
Check(!state.ContinuousMagic, "player's continuous magic stopped");
Check(effects.Calls.Select(call => call.Name).SequenceEqual(new[] { "effect:9999", "hint", "stop-magic" }), "player open side-effect order");
Check(effects.Hint == "冻结 3 秒，冻结 %d 秒" && effects.HintRed && effects.HintType, "only first percent placeholder replaced in red hint");

// Expiration compares strictly greater-than, and clears state before sending the close effect.
effects.Calls.Clear();
Check(!FrozenStatusPolicy.ProcessExpiration(state, 13_000, effects), "deadline equality does not close");
Check(effects.Calls.Count == 0 && state.IsFrozen, "no effects at exact deadline");
Check(FrozenStatusPolicy.ProcessExpiration(state, 13_001, effects), "one tick after deadline closes");
Check(!state.IsFrozen && effects.Calls.SequenceEqual(new[] { new Call("effect:9998", false) }), "close state before close event");
Check(!FrozenStatusPolicy.ProcessExpiration(state, 13_002, effects), "already closed status is ignored");

// Hero gets a hint but does not run the player-only continuous-magic stop path.
effects.Calls.Clear();
state.ContinuousMagic = true;
FrozenStatusPolicy.OpenForeverFrozen(state, 50, 0, FrozenTargetRace.Hero, "time=%d", effects);
Check(state.DeadlineTick == 50 && state.IsFrozen, "zero duration still opens with deadline equal to now");
Check(state.ContinuousMagic, "hero keeps continuous-magic flag");
Check(effects.Calls.Select(call => call.Name).SequenceEqual(new[] { "effect:9999", "hint" }), "hero open event order");
Check(effects.Hint == "time=0", "zero duration hint");
Check(!FrozenStatusPolicy.ProcessExpiration(state, 50, effects), "zero duration still survives exact current tick");
Check(FrozenStatusPolicy.ProcessExpiration(state, 51, effects), "zero duration closes on next greater tick");

// Non-player targets receive only the effect; an existing continuous-magic flag is untouched.
effects.Calls.Clear();
state.ContinuousMagic = true;
FrozenStatusPolicy.OpenForeverFrozen(state, 100, 2, FrozenTargetRace.Other, "ignored %d", effects);
Check(effects.Calls.Select(call => call.Name).SequenceEqual(new[] { "effect:9999" }), "other-race open sends only effect");
Check(state.ContinuousMagic, "other-race continuous magic unchanged");

// Native Delphi uses a raw unsigned comparison in its periodic condition. Keep its wrap edge:
// before wrap, a wrapped small deadline is considered already passed; after wrap it is not.
effects.Calls.Clear();
FrozenStatusPolicy.OpenForeverFrozen(state, uint.MaxValue - 500, 1, FrozenTargetRace.Other, "", effects);
Check(state.DeadlineTick == 499, "deadline wraps as UInt32");
Check(FrozenStatusPolicy.ProcessExpiration(state, uint.MaxValue - 100, effects), "source raw compare expires before rollover");
Check(effects.Calls.Last().Name == "effect:9998", "wrap-edge expiry emits close effect");
state.IsFrozen = true;
state.DeadlineTick = 499;
Check(!FrozenStatusPolicy.ProcessExpiration(state, 0, effects), "after rollover the raw compare waits until deadline");
Check(FrozenStatusPolicy.ProcessExpiration(state, 500, effects), "after rollover it closes on first greater tick");

// Open overwrites a longer prior deadline; Close is unconditional and preserves the deadline.
effects.Calls.Clear();
state.DeadlineTick = 5000;
FrozenStatusPolicy.OpenForeverFrozen(state, 1000, 1, FrozenTargetRace.Other, "", effects);
Check(state.DeadlineTick == 2000, "reopen replaces the previous deadline rather than extending/maxing it");
FrozenStatusPolicy.CloseForeverFrozen(state, effects);
Check(!state.IsFrozen && state.DeadlineTick == 2000, "explicit close clears only active flag");
Check(effects.Calls.Select(call => call.Name).SequenceEqual(new[] { "effect:9999", "effect:9998" }), "reopen and explicit-close event order");

Console.WriteLine("FrozenStatusPolicy compatibility checks passed.");

sealed record Call(string Name, bool FrozenAtCall);

sealed class FakeEffects : IForeverFrozenEffects
{
    public ForeverFrozenState? State { get; set; }
    public List<Call> Calls { get; } = [];
    public string? Hint { get; private set; }
    public bool HintRed { get; private set; }
    public bool HintType { get; private set; }
    public void SendEffectStep(int step) => Calls.Add(new($"effect:{step}", State?.IsFrozen ?? false));
    public void ShowFrozenHint(string message, bool red, bool hintType)
    {
        Hint = message;
        HintRed = red;
        HintType = hintType;
        Calls.Add(new("hint", State?.IsFrozen ?? false));
    }
    public void SendStopContinuousMagic() => Calls.Add(new("stop-magic", State?.ContinuousMagic ?? false));
}
