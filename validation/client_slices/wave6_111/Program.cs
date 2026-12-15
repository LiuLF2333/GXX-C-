using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

bool Compare(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
var player = new AttackTargetActor(false, false, 0, "player");
var hero = new AttackTargetActor(false, false, 1, "hero");
var target = new AttackTargetActor(false, false, 2, "orc");

Check(IsAttackTargetPolicy.IsTarget(target, hero, "player", Compare), "ordinary living actor is targetable");
Check(!IsAttackTargetPolicy.IsTarget(new AttackTargetActor(true, false, 2, "orc"), hero, "player", Compare), "dead actors are excluded");
Check(!IsAttackTargetPolicy.IsTarget(new AttackTargetActor(false, true, 2, "orc"), hero, "player", Compare), "ghost actors are excluded");
Check(!IsAttackTargetPolicy.IsTarget(new AttackTargetActor(false, false, 50, "orc"), hero, "player", Compare), "race 50 is excluded");
Check(!IsAttackTargetPolicy.IsTarget(hero, hero, "player", Compare), "hero identity is excluded");

Check(!IsAttackTargetPolicy.IsTarget(new AttackTargetActor(false, false, 2, "orc(player)"), hero, "PLAYER", Compare),
    "parenthesized player name comparison is case insensitive");
Check(!IsAttackTargetPolicy.IsTarget(new AttackTargetActor(false, false, 2, "orc(hero)"), hero, "player", Compare),
    "parenthesized hero name is excluded");
Check(IsAttackTargetPolicy.IsTarget(new AttackTargetActor(false, false, 2, "orc(other)(player)"), hero, "player", Compare),
    "only first parenthesized name is compared");
Check(IsAttackTargetPolicy.IsTarget(new AttackTargetActor(false, false, 2, "orc("), hero, "player", Compare),
    "malformed opening parenthesis leaves captured name empty");

string remainder = IsAttackTargetPolicy.ExtractFirstParenthesizedValue("orc(player) tail", out string captured);
Check(captured == "player" && remainder == " tail", "HUtil32 extraction returns first pair and trailing source");
remainder = IsAttackTargetPolicy.ExtractFirstParenthesizedValue("orc(player", out captured);
Check(captured == string.Empty && remainder == "orc(player", "missing close keeps source and empty output");
remainder = IsAttackTargetPolicy.ExtractFirstParenthesizedValue("plain", out captured);
Check(captured == string.Empty && remainder == "plain", "missing open keeps source and empty output");

Console.WriteLine("IsAttackTargetPolicy checks passed.");
