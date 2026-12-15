using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Require(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

var rates = new AbilityPowerRates(
    ElementDamageIncreasePercent: 50,
    PhysicalDamageAbsorbPercent: 50,
    MagicDamageReductionPercent: uint.MaxValue);

Require(AbilityPowerPolicy.Apply(0, 123, rates) == 123, "unsupported ability type leaves input unchanged");
Require(AbilityPowerPolicy.Apply(4, 123, rates) == 123, "type above 3 leaves input unchanged");
Require(AbilityPowerPolicy.Apply(AbilityPowerPolicy.ElementAttack, 0, rates) == 0, "zero power leaves input unchanged");
Require(AbilityPowerPolicy.Apply(AbilityPowerPolicy.PhysicalAbsorb, -17, rates) == -17, "negative power leaves input unchanged");
Require(AbilityPowerPolicy.Apply(AbilityPowerPolicy.MagicReduction, 123, new AbilityPowerRates(0, 0, 0)) == 123,
    "zero ability rate leaves power unchanged");

// Delphi Round uses midpoint-to-even, rather than away-from-zero or truncation.
Require(AbilityPowerPolicy.Apply(AbilityPowerPolicy.ElementAttack, 1, rates) == 1,
    "1 * 50% is 0.5 and rounds to even zero before addition");
Require(AbilityPowerPolicy.Apply(AbilityPowerPolicy.ElementAttack, 3, rates) == 5,
    "3 * 50% is 1.5 and rounds to even two before addition");
Require(AbilityPowerPolicy.Apply(AbilityPowerPolicy.PhysicalAbsorb, 1, rates) == 1,
    "physical reduction of 0.5 rounds to even zero");
Require(AbilityPowerPolicy.Apply(AbilityPowerPolicy.PhysicalAbsorb, 3, rates) == 1,
    "physical reduction of 1.5 rounds to even two");
Require(AbilityPowerPolicy.Apply(AbilityPowerPolicy.MagicReduction, 5, rates) == 0,
    "large magic reduction is clamped at zero");

Require(AbilityPowerPolicy.Apply(AbilityPowerPolicy.ElementAttack, int.MaxValue, rates) == int.MaxValue,
    "positive attack overflow saturates at High(Integer)");
Require(AbilityPowerPolicy.Apply(AbilityPowerPolicy.ElementAttack, int.MaxValue, new AbilityPowerRates(1, 0, 0))
        == int.MaxValue,
    "integer percent operation saturates at the signed Delphi result limit");
Require(AbilityPowerPolicy.Apply(AbilityPowerPolicy.MagicReduction, int.MaxValue,
        new AbilityPowerRates(0, 0, uint.MaxValue)) == 0,
    "UInt32 maximum ability rate is accepted without arithmetic overflow");
Require(AbilityPowerPolicy.Apply(AbilityPowerPolicy.ElementAttack, int.MaxValue,
        new AbilityPowerRates(uint.MaxValue, 0, 0)) == int.MaxValue,
    "maximum LongWord rate multiplies in a wide signed intermediate then saturates");

Console.WriteLine("AbilityPowerPolicy compatibility checks passed.");
