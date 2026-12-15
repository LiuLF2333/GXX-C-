namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Form boundary for the MemoWil/MemoWzl line collections accessed by this handler.</summary>
public interface ITFrmFilesDlgWilDedupForm
{
    IReadOnlyList<string> WilLines { get; }
    IReadOnlyList<string> WzlLines { get; }
    void AssignWilLines(IReadOnlyList<string> lines);
}

/// <summary>
/// Recovered translation of TFrmFilesDlg.ButtonDelWilClick. It copies both memo line lists,
/// scans Wil from the end, removes each row having any case-insensitive SameText match in Wzl,
/// then assigns the filtered copy back to MemoWil. It deliberately does not mutate the separate
/// global resource lists; the Delphi handler works on MemoWil/MemoWzl copies only.
/// </summary>
public static class TFrmFilesDlg_ButtonDelWilClick
{
    /// <summary>
    /// Uses the supplied comparer to model Delphi SysUtils.SameText under the application's
    /// active locale (normally StringComparer.CurrentCultureIgnoreCase).
    /// </summary>
    public static void Execute(ITFrmFilesDlgWilDedupForm form, IEqualityComparer<string> sameTextComparer)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(sameTextComparer);

        var wil = new List<string>(form.WilLines);
        var wzl = new List<string>(form.WzlLines);
        for (int i = wil.Count - 1; i >= 0; i--)
        {
            for (int j = 0; j < wzl.Count; j++)
            {
                if (!sameTextComparer.Equals(wil[i], wzl[j])) continue;
                wil.RemoveAt(i);
                break;
            }
        }

        form.AssignWilLines(wil);
    }

    /// <summary>Default SameText-style comparer for callers whose Delphi process uses current locale semantics.</summary>
    public static IEqualityComparer<string> CurrentLocaleSameText { get; } = StringComparer.CurrentCultureIgnoreCase;
}
