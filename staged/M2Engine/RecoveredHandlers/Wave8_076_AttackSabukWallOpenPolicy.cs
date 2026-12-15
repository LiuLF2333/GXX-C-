namespace GameOfGeeM2.CSharp.M2Engine.RecoveredHandlers;

/// <summary>
/// Exact state transition performed by TFrmAttackSabukWall.Open before LoadGuildList.
/// Delphi reuses the controls and does not reset CheckBoxAll or ButtonOK.Enabled.
/// </summary>
public static class Wave8_076_AttackSabukWallOpenPolicy
{
    public sealed record State(
        bool AddAttackGuild,
        bool CheckBoxAllChecked,
        bool EditGuildNameEnabled,
        bool ButtonOkEnabled,
        string Caption,
        string GuildNameText,
        DateTime AttackDate);

    public static State Apply(
        bool addAttackGuild,
        bool checkBoxAllChecked,
        bool editGuildNameEnabled,
        bool buttonOkEnabled,
        string? selectedGuildName,
        DateTime? selectedAttackDate,
        DateTime today,
        DateTime now)
    {
        if (addAttackGuild)
        {
            return new State(
                true,
                checkBoxAllChecked,
                editGuildNameEnabled,
                buttonOkEnabled,
                "增加攻城行会",
                string.Empty,
                today.Date);
        }

        if (selectedGuildName is not null && selectedAttackDate is not null)
        {
            return new State(
                false,
                checkBoxAllChecked,
                editGuildNameEnabled,
                buttonOkEnabled,
                "编辑攻城行会 " + selectedGuildName,
                selectedGuildName,
                selectedAttackDate.Value.Date);
        }

        return new State(
            false,
            checkBoxAllChecked,
            editGuildNameEnabled,
            buttonOkEnabled,
            "编辑攻城行会",
            string.Empty,
            now);
    }
}
