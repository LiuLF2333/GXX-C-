namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Preserves TItemEffects.SaveToFile's legacy exception boundary: errors from
/// TStringList.SaveToFile are swallowed, while work before the save still runs
/// outside this policy and remains observable to the caller.
/// </summary>
public static class Wave6ItemEffectsSaveFailurePolicy
{
    public static void SaveSilently(Action saveToFile)
    {
        ArgumentNullException.ThrowIfNull(saveToFile);
        try
        {
            saveToFile();
        }
        catch
        {
            // ItemEffects.pas has an intentionally empty except block here.
        }
    }
}
