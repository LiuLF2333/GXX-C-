using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Eq<T>(T expected, T actual, string label)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{label}: expected {expected}, got {actual}");
}

var runtime = new FakeRuntime();
HumanMonsterAbilityChange noChange = default;
HumanMonsterAbilityState initial = MakeState();

// Relative fields are incremented by a percentage of the existing value; Delphi Round is ties-to-even.
var percentage = noChange with { AC1 = 50, Ac1Percentage = true, DC1 = -150, Dc1Percentage = true };
var percentResult = HumanMonsterAbilityPolicy.ApplyChangeAbility(
    initial with { AC1 = 1, DC1 = 3 }, percentage, true, false, runtime);
Eq(2, percentResult.AC1, "1 + 50% = 1.5 rounds to even 2");
Eq(0, percentResult.DC1, "3 - 150% = -1.5 rounds to even -2 then clamps at zero");

// Zero-valued overrides leave ordinary ability stats untouched, while zero speed overrides reset to initial values.
var reset = HumanMonsterAbilityPolicy.ApplyChangeAbility(
    initial with { AC2 = 9, WalkSpeed = 33, InitialWalkSpeed = 40, NextHitTime = 120, InitialNextHitTime = 80 },
    noChange, true, false, runtime);
Eq(9, reset.AC2, "zero stat change is ignored");
Eq(40, reset.WalkSpeed, "zero walk speed override restores initial speed");
Eq(80, reset.NextHitTime, "zero next hit override restores initial interval");

// The source uses the *current* speed in the percentage term, but initial speed as the additive base.
var speedChange = noChange with { WalkSpeed = 50, WalkSpeedPercentage = true, NextHitTime = 50, NextHitTimePercentage = true };
var speedResult = HumanMonsterAbilityPolicy.ApplyChangeAbility(
    initial with { InitialWalkSpeed = 100, WalkSpeed = 20, InitialNextHitTime = 200, NextHitTime = 20 },
    speedChange, true, false, runtime);
Eq(110, speedResult.WalkSpeed, "walk speed uses init + current*percent");
Eq(210, speedResult.NextHitTime, "next hit time uses init + current*percent");
var speedClamp = HumanMonsterAbilityPolicy.ApplyChangeAbility(
    initial with { InitialWalkSpeed = 1, WalkSpeed = 10, InitialNextHitTime = 1, NextHitTime = 10 },
    noChange with { WalkSpeed = -20, NextHitTime = -20 }, true, false, runtime);
Eq(0, speedClamp.WalkSpeed, "negative walk speed clamps to zero");
Eq(0, speedClamp.NextHitTime, "negative next hit interval clamps to zero");

// UInt32 fields use signed Integer reinterpretation for delta branches, but direct MaxHP assignment is unsigned.
var highDeltas = noChange with { MaxHP = uint.MaxValue, MaxHpPercentage = true, HP = uint.MaxValue };
var highDeltaResult = HumanMonsterAbilityPolicy.ApplyChangeAbility(
    initial with { MaxHP = 100, HP = 10 }, highDeltas, true, true, runtime);
Eq(99u, highDeltaResult.MaxHP, "LongWord percentage delta cast through signed Integer");
Eq(9u, highDeltaResult.HP, "HP additive delta cast through signed Integer");
var unsignedAbsolute = HumanMonsterAbilityPolicy.ApplyChangeAbility(
    initial, noChange with { MaxHP = uint.MaxValue }, true, false, runtime);
Eq(uint.MaxValue, unsignedAbsolute.MaxHP, "absolute MaxHP keeps unsigned LongWord value");

// HP caps at MaxHP. Source MP quirk compares against MaxHP but assigns MaxMP after crossing it.
var hpMp = HumanMonsterAbilityPolicy.ApplyChangeAbility(
    initial with { HP = 95, MaxHP = 100, MP = 150, MaxMP = 700 },
    noChange with { HP = 10, MP = 1 }, true, true, runtime);
Eq(100u, hpMp.HP, "HP crossing maximum is capped at MaxHP");
Eq(700u, hpMp.MP, "MP compares against MaxHP then assigns MaxMP");
var hpMpDisabled = HumanMonsterAbilityPolicy.ApplyChangeAbility(
    initial with { HP = 4, MP = 5 }, noChange with { HP = 100, MP = 100 }, true, false, runtime);
Eq(4u, hpMpDisabled.HP, "HMP changes require setHpMpEnabled");
Eq(5u, hpMpDisabled.MP, "MP is untouched when set-HMP flag is disabled");

// Integer changes are additive and saturate to signed field limits.
var clamps = HumanMonsterAbilityPolicy.ApplyChangeAbility(
    initial with { AC1 = int.MaxValue, AC2 = 2 },
    noChange with { AC1 = int.MaxValue, AC2 = int.MinValue }, true, false, runtime);
Eq(int.MaxValue, clamps.AC1, "AC upper bound");
Eq(0, clamps.AC2, "AC lower bound");

// The effective attack speed always becomes clamped NPC speed + hit speed and refresh is unconditional.
var attack = HumanMonsterAbilityPolicy.ApplyChangeAbility(
    initial with { NpcAttackSpeed = short.MaxValue, HitSpeed = 1 }, noChange, false, false, runtime);
Eq(short.MaxValue, attack.AttackSpeed, "attack speed upper threshold");
Eq(10, runtime.RefreshCount, "refresh called after every recalculation");
var attackLow = HumanMonsterAbilityPolicy.ApplyChangeAbility(
    initial with { NpcAttackSpeed = short.MinValue, HitSpeed = -1 }, noChange, false, false, runtime);
Eq(short.MinValue, attackLow.AttackSpeed, "attack speed lower threshold");
Eq(11, runtime.RefreshCount, "refresh called again after lower-bound path");
Console.WriteLine("HumanMonsterAbilityPolicy compatibility checks passed.");

static HumanMonsterAbilityState MakeState() => new(
    HP: 0, MaxHP: 0, MP: 0, MaxMP: 0,
    AC1: 0, AC2: 0, MAC1: 0, MAC2: 0, DC1: 0, DC2: 0,
    MC1: 0, MC2: 0, SC1: 0, SC2: 0,
    InitialWalkSpeed: 0, WalkSpeed: 0, InitialNextHitTime: 0, NextHitTime: 0,
    NpcAttackSpeed: 0, HitSpeed: 0, AttackSpeed: 0);

sealed class FakeRuntime : IHumanMonsterAbilityRuntime
{
    public int RefreshCount { get; private set; }
    public void RefreshGameSpeed() => RefreshCount++;
}

