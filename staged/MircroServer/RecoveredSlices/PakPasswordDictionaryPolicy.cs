namespace GameOfGeeM2.CSharp.MircroServer.RecoveredSlices;

/// <summary>Port of uFrmFileList.Method_72DAF0, which uses Dictionary.Add semantics.</summary>
public static class PakPasswordDictionaryPolicy
{
    /// <summary>
    /// Adds one pak/password pair to the caller-owned dictionary. A nil Delphi
    /// dictionary is a no-op; an existing key raises instead of replacing it.
    /// </summary>
    public static void AddUnique(IDictionary<string, string>? dictionary, string key, string value)
    {
        if (dictionary is null)
            return;
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(value);
        dictionary.Add(key, value);
    }
}
