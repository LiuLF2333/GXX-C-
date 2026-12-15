using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var normalized = Wave9_013_MagicACStringPolicy.CreateDefault(12, null);
Check(normalized.MagicName == string.Empty, "nil Delphi string stores as empty managed string");
Check(normalized.Enabled && normalized.HumanArmorBreak == 100 && normalized.MonsterArmorBreak == 100 &&
      normalized.HeroArmorBreak == 100, "magic 12 defaults remain unchanged with a nil name");
Check(Wave9_013_MagicACStringPolicy.CreateDefault(9, "") .MagicName == string.Empty,
    "explicit empty Delphi string remains empty");
Check(Wave9_013_MagicACStringPolicy.CreateDefault(9, "magic").MagicName == "magic",
    "ordinary names pass through unchanged");

using var current = new MagicACList();
var addedNil = current.Add(9, null);
Check(addedNil.MagicId == 9 && addedNil.MagicName == string.Empty,
    "production Add accepts a nil Delphi managed string and stores it as empty");
Check(!addedNil.Enabled && addedNil.HumanArmorBreak == 0 && addedNil.MonsterArmorBreak == 0 &&
      addedNil.HeroArmorBreak == 0, "ordinary magic defaults remain unchanged for nil names");
Check(ReferenceEquals(addedNil, current.Add(9, "replacement")) && addedNil.MagicName == string.Empty,
    "duplicate Add preserves the existing nil-normalized entry");

var addedNilDefaultMagic = current.Add(12, null);
Check(addedNilDefaultMagic.MagicName == string.Empty && addedNilDefaultMagic.Enabled &&
      addedNilDefaultMagic.HumanArmorBreak == 100 && addedNilDefaultMagic.MonsterArmorBreak == 100 &&
      addedNilDefaultMagic.HeroArmorBreak == 100,
    "production Add retains magic 12 defaults with a nil name");

Console.WriteLine("Wave9/013 MagicAC nil-string compatibility checks passed.");
