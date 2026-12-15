using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
}

using var list = new CList();
list.Sort(null!);
Check(list.Count == 0, "empty Delphi list accepts a null comparator without invoking it");

using var nonEmpty = new CList();
nonEmpty.Add(1);
try
{
    nonEmpty.Sort(null!);
    throw new InvalidOperationException("non-empty list must reject a null comparator");
}
catch (ArgumentNullException ex) when (ex.ParamName == "compare")
{
}

var delphi = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "JClasses.pas"));
var managed = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "JClasses.cs"));
Check(delphi.Contains("if (FList <> nil) and (Count > 0) then", StringComparison.Ordinal), "Delphi guards QuickSort by non-empty list");
Check(managed.Contains("if (Count == 0) return;", StringComparison.Ordinal), "C# preserves empty-list guard before comparator validation");

Console.WriteLine("Wave28/044 JClasses empty-sort compatibility check passed.");
