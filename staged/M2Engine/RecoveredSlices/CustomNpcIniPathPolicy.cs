namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Preserves uCustomNpcUtils' filename construction: the configured directory is
/// concatenated verbatim, so the caller must include its trailing separator.
/// </summary>
public static class CustomNpcIniPathPolicy
{
    public static string GetPath(string? smartNpcDirectory, ushort npcAppearance) =>
        string.Concat(smartNpcDirectory, npcAppearance.ToString(System.Globalization.CultureInfo.InvariantCulture), ".ini");
}
