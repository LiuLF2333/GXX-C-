namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Source-order projection of TFrmCustomItemProperty.btnOKClick. Delphi first
/// copies every checkbox value, then every bind name, and only then starts the
/// INI write loop. Keeping the phases separate preserves partial state if an
/// INI operation fails.
/// </summary>
public static class Wave9_087_CustomItemPropertySavePolicy
{
    public const int PropertyCount = 60;

    public static void Save(
        Func<int, bool> readCheck,
        Func<int, string> readBindName,
        Action<int, bool> setCheck,
        Action<int, string> setBindName,
        Action<string, bool> writeBoolean,
        Action<string, string> writeString,
        Func<uint> readConfigCrc,
        Action rebuildConfig,
        Action sendConfig,
        Action disableSaveButton)
    {
        ArgumentNullException.ThrowIfNull(readCheck);
        ArgumentNullException.ThrowIfNull(readBindName);
        ArgumentNullException.ThrowIfNull(setCheck);
        ArgumentNullException.ThrowIfNull(setBindName);
        ArgumentNullException.ThrowIfNull(writeBoolean);
        ArgumentNullException.ThrowIfNull(writeString);
        ArgumentNullException.ThrowIfNull(readConfigCrc);
        ArgumentNullException.ThrowIfNull(rebuildConfig);
        ArgumentNullException.ThrowIfNull(sendConfig);
        ArgumentNullException.ThrowIfNull(disableSaveButton);

        for (int index = 1; index <= PropertyCount; index++)
            setCheck(index, readCheck(index));

        for (int index = 1; index <= PropertyCount; index++)
            setBindName(index, readBindName(index));

        for (int index = 1; index <= PropertyCount; index++)
        {
            bool check = readCheck(index);
            string bindName = readBindName(index);
            writeBoolean($"CustomItemPropertyCheck{index}", check);
            writeString($"CustomItemPropertyBindName{index}", bindName);
        }

        uint oldCrc = readConfigCrc();
        rebuildConfig();
        if (oldCrc != readConfigCrc())
            sendConfig();

        disableSaveButton();
    }
}
