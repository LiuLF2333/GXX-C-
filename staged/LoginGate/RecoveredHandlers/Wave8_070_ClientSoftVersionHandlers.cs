namespace GameOfGeeM2.CSharp.LoginGate.RecoveredHandlers;

/// <summary>Exact event slices for the LoginGate client-version controls.</summary>
public static class ClientSoftVersionHandlers
{
    /// <summary>Ports chkClientSoftVerClick: ignore hidden-form changes, then copy Checked once.</summary>
    public static void CheckBoxClick(bool formShown, Func<bool> readChecked, Action<bool> writeCheckVersion)
    {
        ArgumentNullException.ThrowIfNull(readChecked);
        ArgumentNullException.ThrowIfNull(writeCheckVersion);
        if (!formShown)
            return;

        writeCheckVersion(readChecked());
    }

    /// <summary>Ports edtClientSoftVerChange: ignore hidden-form changes, then copy Text verbatim once.</summary>
    public static void TextChanged(bool formShown, Func<string> readText, Action<string> writeClientSoftVersion)
    {
        ArgumentNullException.ThrowIfNull(readText);
        ArgumentNullException.ThrowIfNull(writeClientSoftVersion);
        if (!formShown)
            return;

        writeClientSoftVersion(readText());
    }
}
