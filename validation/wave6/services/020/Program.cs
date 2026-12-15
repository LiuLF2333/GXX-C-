using GameOfGeeM2.CSharp.LogDataServer.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var actions = Enumerable.Repeat(false, 256).ToArray();
actions[0x34] = true;
Check(SearchActionPolicy.IsActionChecked(0x0000_0034u, actions), "low byte is selected");
actions[0x34] = false;
actions[0x12] = true;
Check(SearchActionPolicy.IsActionChecked(0x0000_1234u, actions), "high byte is selected");
actions[0x12] = false;
Check(!SearchActionPolicy.IsActionChecked(0x0000_1234u, actions), "both bytes clear means unchecked");

// Delphi LoWord discards the upper LongWord bits before splitting bytes.
actions[0x34] = true;
Check(SearchActionPolicy.IsActionChecked(0xABCD_0034u, actions), "upper word is ignored");
actions[0x34] = false;
actions[0xCD] = true;
Check(!SearchActionPolicy.IsActionChecked(0xABCD_0034u, actions), "upper-word byte is ignored");
actions[0xCD] = false;
actions[0] = true;
Check(SearchActionPolicy.IsActionChecked(0xABCD_0034u, actions), "low Word high byte is inspected");

bool rejected = false;
try { SearchActionPolicy.IsActionChecked(1, new bool[255]); }
catch (ArgumentException ex) { rejected = ex.ParamName == "searchActions"; }
Check(rejected, "short action table is rejected explicitly");
Console.WriteLine("SearchActionPolicy checks passed.");
