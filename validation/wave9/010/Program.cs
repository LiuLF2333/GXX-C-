using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

ushort[] keys = [7, 10, 10, 10, 10, 10, 10, 10, 20];
Check(Wave9_010_MagicIntervalSearchPolicy.Search(keys, 10, duplicates: false, out int disabledIndex) &&
      disabledIndex == 4,
    "Delphi stops on the first midpoint match when duplicates are disabled");
Check(Wave9_010_MagicIntervalSearchPolicy.Search(keys, 10, duplicates: true, out int enabledIndex) &&
      enabledIndex == 1,
    "Delphi continues left to the first equal key when duplicates are enabled");
Check(!Wave9_010_MagicIntervalSearchPolicy.Search(keys, 9, duplicates: false, out int missingIndex) &&
      missingIndex == 1,
    "missing keys retain the lower-bound insertion index");

using var production = new MagicIntervalList { Duplicates = true };
production.Add(7);
for (int i = 0; i < 7; i++)
    production.Add(10);
production.Add(20);

Check(production.Search(10, out int enabledPortIndex) && enabledPortIndex == enabledIndex,
    "managed list returns the first duplicate while duplicates are enabled");
Check(ReferenceEquals(production.Find(10), production[enabledIndex]),
    "Find selects the first duplicate while duplicates are enabled");

production.Duplicates = false;

Check(production.Search(10, out int portIndex), "managed list finds the duplicate key");
Check(portIndex == disabledIndex,
    "managed list returns the first matching midpoint when duplicates are disabled");
Check(ReferenceEquals(production.Find(10), production[disabledIndex]),
    "Find selects the Delphi midpoint match after duplicates are disabled");
Check(production.Add(10) is null,
    "Add rejects an existing key when duplicates are disabled");

Console.WriteLine("Wave9/010 MagicIntervalUtils duplicate-search checks passed.");
