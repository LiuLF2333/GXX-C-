using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;
static void Check(bool ok, string text) { if (!ok) throw new InvalidOperationException(text); }
Check(GameplayMessageConstants.SmTurn == 10 && GameplayMessageConstants.SmWalk == 11, "movement ids");
Check(GameplayMessageConstants.SmDeath == 32 && GameplayMessageConstants.SmNowDeath == 34, "death ids");
Check(GameplayMessageConstants.SmAttack01 == 8946 && GameplayMessageConstants.SmAttack06 == 8951, "attack ids");
Check(GameplayMessageConstants.IsCustomAttack(8950) && GameplayMessageConstants.CustomAttackIndex(8950) == 4, "attack range");
Check(GameplayMessageConstants.IsMovement(6) && !GameplayMessageConstants.IsMovement(12), "movement predicate");
var root = new DirectoryInfo(AppContext.BaseDirectory);
while (root is not null && !File.Exists(Path.Combine(root.FullName, "Common", "Grobal2.pas"))) root = root.Parent;
Check(root is not null, "workspace root");
var pas = File.ReadAllText(Path.Combine(root!.FullName, "Common", "Grobal2.pas"));
foreach (var id in new[] { "SM_TURN", "SM_WALK", "SM_ATTACK01", "SM_NOWDEATH" }) Check(pas.Contains(id, StringComparison.Ordinal), id + " source anchor");
Console.WriteLine("Gameplay message constant checks passed");
