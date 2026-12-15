namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Preserves TSndaShopList.SaveToFile's exception boundary around the actual
/// TStringList.SaveToFile call. Path construction and line serialization happen
/// before the Delphi try/except and should remain outside this policy.
/// </summary>
public static class SndaShopSaveFailurePolicy
{
    /// <summary>Runs the file-write operation and swallows any write exception.</summary>
    public static void TryWrite(Action writeFile)
    {
        ArgumentNullException.ThrowIfNull(writeFile);
        try
        {
            writeFile();
        }
        catch (Exception)
        {
            // Delphi's bare except around SaveList.SaveToFile suppresses all
            // ordinary exception types from the write itself.
        }
    }
}
