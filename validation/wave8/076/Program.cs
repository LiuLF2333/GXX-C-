using GameOfGeeM2.CSharp.M2Engine.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var today = new DateTime(2026, 12, 13, 21, 45, 10);
var now = new DateTime(2026, 12, 13, 21, 46, 11);

var add = Wave8_076_AttackSabukWallOpenPolicy.Apply(
    addAttackGuild: true,
    checkBoxAllChecked: true,
    editGuildNameEnabled: false,
    buttonOkEnabled: false,
    selectedGuildName: "OldGuild",
    selectedAttackDate: new DateTime(2020, 1, 2),
    today,
    now);
Check(add.Caption == "增加攻城行会", "add caption");
Check(add.GuildNameText == string.Empty, "add clears guild text");
Check(add.AttackDate == today.Date, "add uses Date (today)");
Check(add.CheckBoxAllChecked && !add.EditGuildNameEnabled && !add.ButtonOkEnabled,
    "Open does not reset checkbox/text/button state");

var edit = Wave8_076_AttackSabukWallOpenPolicy.Apply(
    addAttackGuild: false,
    checkBoxAllChecked: false,
    editGuildNameEnabled: true,
    buttonOkEnabled: true,
    selectedGuildName: "Guild-A",
    selectedAttackDate: new DateTime(2025, 3, 4, 15, 30, 0),
    today,
    now);
Check(edit.Caption == "编辑攻城行会 Guild-A", "selected edit caption");
Check(edit.GuildNameText == "Guild-A", "selected guild text");
Check(edit.AttackDate == new DateTime(2025, 3, 4), "selected date strips time");

var empty = Wave8_076_AttackSabukWallOpenPolicy.Apply(
    addAttackGuild: false,
    checkBoxAllChecked: true,
    editGuildNameEnabled: false,
    buttonOkEnabled: false,
    selectedGuildName: null,
    selectedAttackDate: null,
    today,
    now);
Check(empty.Caption == "编辑攻城行会", "empty edit caption");
Check(empty.GuildNameText == string.Empty, "empty edit clears guild text");
Check(empty.AttackDate == now, "empty edit uses Now (time retained)");
Check(empty.CheckBoxAllChecked && !empty.EditGuildNameEnabled && !empty.ButtonOkEnabled,
    "empty edit preserves control state");

Console.WriteLine("Wave8/076 AttackSabukWall Open policy checks passed.");
