using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

uint now = 1_000;
var rolls = new Queue<int>();
using var manager = new TStruckDamageAbsorbMgr(() => now, _ => rolls.Dequeue(), StringComparer.OrdinalIgnoreCase);

// Sorted insertion and case-insensitive replacement preserve one record per key.
manager.Add("wolf", 40, 25, 0);
manager.Add("ant", 20, 50, 0);
manager.Add("Bear", 10, 10, 0);
Check(manager.Count == 3, "three independent rules");
Check(manager[0]?.MonsterName == "ant" && manager[1]?.MonsterName == "Bear" && manager[2]?.MonsterName == "wolf", "sorted insertion");
var wolf = manager.Add("WOLF", 140, 120, 0);
Check(manager.Count == 3 && wolf?.MonsterName == "WOLF" && wolf!.AbsorbDamageRate == 100 && wolf.AbsorbDamageValue == 100, "replacement and percentage cap");
Check(wolf!.StartTime == now, "rule start tick");
Check(manager[-1] is null && manager[manager.Count] is null, "indexed bounds return null");

// Exact-name rules take precedence over wildcard rules; failed random rolls leave damage unchanged.
manager.Add("*", 100, 50, 0);
manager.Add("exact", 0, 20, 0);
Check(manager.Count == 4, "zero rate does not add a new rule");
rolls.Enqueue(0);
Check(manager.GetStruckDamage("missing", 101) == 51, "wildcard fallback with nearest-even reduction");
rolls.Enqueue(99);
Check(manager.GetStruckDamage("Bear", 101) == 101, "failed probability roll");
rolls.Enqueue(0);
Check(manager.GetStruckDamage("wolf", 101) == 0, "exact case-insensitive rule takes precedence and clamps negative damage");
Check(manager.Add("EXACT", 5, 5, 0) is not null && manager.Count == 5, "zero field removes an existing rule before no further changes");
Check(manager.Add("ant", 0, 50, 0) is null && manager.Count == 4, "zero rate removes existing rule");
Check(manager.Add("absent", 0, 50, 0) is null && manager.Count == 4, "zero rule for absent key is a no-op");

// Effective duration uses seconds, exact expiry boundary, reverse cleanup, and Delphi's wrap formula.
manager.Clear();
manager.Add("short", 10, 10, 1);
manager.Add("permanent", 10, 10, 0);
now = 1_999;
manager.Run();
Check(manager.Count == 2, "duration not expired before 1000 ms");
now = 2_000;
manager.Run();
Check(manager.Count == 1 && manager[0]?.MonsterName == "permanent", "duration expires at exact boundary, permanent rule retained");

manager.Clear();
now = uint.MaxValue - 100;
manager.Add("wrap", 10, 10, 1);
now = 899;
manager.Run();
Check(manager.Count == 1, "Delphi tick_diff across wrap is 999 ms before boundary");
now = 900;
manager.Run();
Check(manager.Count == 0, "Delphi tick_diff reaches 1000 ms at boundary across wrap");
Check(TStruckDamageAbsorbMgr.TickDiff(uint.MaxValue - 100, 900) == 1_000, "Delphi tick_diff omits the normal wrap increment");

manager.Add("clear", 1, 1, 0);
manager.Clear();
Check(manager.Count == 0, "Clear releases all policies");

Console.WriteLine("StruckDamageAbsorb compatibility checks passed.");
