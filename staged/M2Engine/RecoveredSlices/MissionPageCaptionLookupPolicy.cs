namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Delphi M2Share.GetMissionPageCaption lookup over the persisted caption list.</summary>
public static class MissionPageCaptionLookupPolicy
{
    /// <summary>Scans in list order and stops at the first runtime-supplied text match.</summary>
    public static bool Contains(
        string? caption,
        IReadOnlyList<string?> savedCaptions,
        Func<string?, string?, bool> compareText)
    {
        ArgumentNullException.ThrowIfNull(savedCaptions);
        ArgumentNullException.ThrowIfNull(compareText);

        for (int i = 0; i < savedCaptions.Count; i++)
        {
            if (compareText(caption, savedCaptions[i]))
                return true;
        }

        return false;
    }
}
