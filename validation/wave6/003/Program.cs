using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var names = new[] { "Alpha", "行会二", string.Empty };
Check(AttackSabukWallSelectionPolicy.GuildNameForSelection(names, 0) == "Alpha", "first selection copied");
Check(AttackSabukWallSelectionPolicy.GuildNameForSelection(names, 1) == "行会二", "unicode selection copied");
Check(AttackSabukWallSelectionPolicy.GuildNameForSelection(names, 2) == string.Empty, "empty source text remains empty");
Check(AttackSabukWallSelectionPolicy.GuildNameForSelection(names, -1) == string.Empty, "negative selection clears edit text");
Check(AttackSabukWallSelectionPolicy.GuildNameForSelection(names, names.Length) == string.Empty, "past-end selection clears edit text");
Check(AttackSabukWallSelectionPolicy.GuildNameForSelection(null, 0) == string.Empty, "missing list clears edit text");
Check(AttackSabukWallSelectionPolicy.GuildNameEditorEnabled(false), "unchecked all-guilds enables editor");
Check(!AttackSabukWallSelectionPolicy.GuildNameEditorEnabled(true), "checked all-guilds disables editor");
Check(AttackSabukWallSelectionPolicy.GuildNameEditorEnabled(false) == !false, "toggle is a direct inverse");
Console.WriteLine("AttackSabukWallSelectionPolicy checks passed.");
