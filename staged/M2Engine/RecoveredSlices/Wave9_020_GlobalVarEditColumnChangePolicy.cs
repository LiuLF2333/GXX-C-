namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Mirrors TFrmGlobalVarEdit.strngrdVarSetEditText: editing column 1 marks
/// variable values dirty; every other column, including the variable-name
/// column 0, marks descriptions dirty.
/// </summary>
public static class Wave9_020_GlobalVarEditColumnChangePolicy
{
    public static void Apply(int column, ref bool saveValuesEnabled, ref bool saveDescriptionsEnabled)
    {
        if (column == 1)
            saveValuesEnabled = true;
        else
            saveDescriptionsEnabled = true;
    }
}
