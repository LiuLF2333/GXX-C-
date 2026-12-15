using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var configured = new HashSet<ushort> { 26, 56, 66 };
var learned = new HashSet<ushort> { 26 };
var clock = new ManualClock(1000);
bool restrictionEnabled = true;
int interval = 1000;
var policy = new WarriorContinueHitPolicy(
    new KnownMagic(learned),
    () => restrictionEnabled,
    () => interval,
    () => configured,
    () => clock.Tick);

// The per-player learned state is explicit, while the manager's open/cooldown decisions do
// not repeat possession validation in the source implementation.
Check(policy.PlayerHasLearnedMagic(26), "player-known magic membership");
Check(!policy.PlayerHasLearnedMagic(56), "unlearned skill is represented explicitly");
string name = "unchanged learned skill";
Check(policy.CanOpenMagic(56, ref name), "CanOpenMagic always allows");
Check(name == "unchanged learned skill", "CanOpenMagic does not assign MagicName");
string emptyName = string.Empty;
Check(policy.CanOpenMagic(65000, ref emptyName) && emptyName.Length == 0, "unknown ID still opens without changing output name");

// Before any configured magic has been used, the nonzero-last-ID sentinel disables gating.
Check(policy.CanUseMagic(26), "no previous magic means allow");
policy.UseMagic(26);
Check(policy.CanUseMagic(26), "same magic ID is exempt from the interval");
Check(!policy.CanUseMagic(56), "different configured magic is blocked before the interval");
Check(policy.CanUseMagic(65000), "unconfigured magic ID bypasses the queue interval");
Check(!policy.CanUseMagic(56), "learned state does not add a second eligibility gate");

clock.Tick = 1999;
Check(!policy.CanUseMagic(56), "one millisecond short remains blocked");
clock.Tick = 2000;
Check(policy.CanUseMagic(56), "elapsed interval boundary is inclusive");

// UseMagic records only configured IDs. A nonmember use does not reset the last configured skill.
clock.Tick = 2100;
policy.UseMagic(65000);
clock.Tick = 2100;
Check(policy.CanUseMagic(56), "nonmember UseMagic does not replace the prior timestamp");
policy.UseMagic(56);
Check(!policy.CanUseMagic(66), "a configured use becomes the new cooldown origin");

// The feature switch controls whether the block is applied; using a configured magic is still
// recorded while the feature is off, matching the separate UseMagic source method.
restrictionEnabled = false;
Check(policy.CanUseMagic(26), "disabled restriction allows use");
clock.Tick = 3000;
policy.UseMagic(26);
restrictionEnabled = true;
Check(!policy.CanUseMagic(66), "configured use is recorded even while restriction is disabled");

// Unsigned DWORD subtraction preserves the source tick-wrap behavior.
clock.Tick = uint.MaxValue - 499;
policy.UseMagic(26);
clock.Tick = 500;
Check(policy.CanUseMagic(56), "DWORD tick wrap reaches exactly 1000ms");

Console.WriteLine("Warrior continuous-hit policy checks passed.");

sealed class ManualClock(uint tick)
{
    public uint Tick { get; set; } = tick;
}

sealed class KnownMagic(HashSet<ushort> ids) : IPlayerKnownMagicState
{
    public bool HasLearnedMagic(ushort magicId) => ids.Contains(magicId);
}
