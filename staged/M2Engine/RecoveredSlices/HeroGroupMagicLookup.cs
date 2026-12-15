namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Host adapter for TSmartObject.m_UserMagics. Delphi FindMagic(Word) indexes
/// this array directly; it does not search each user's MagicInfo.wMagicId.
/// </summary>
public interface IHeroUserMagicTable
{
    int Count { get; }
    object? GetAt(int index);
}

/// <summary>Result of the THeroObject.FindGroupMagic lookup.</summary>
public sealed record HeroGroupMagicLookupResult(int MagicId, object? UserMagic);

/// <summary>
/// Exact lookup slice for THeroObject.GetGroupMagicId and FindGroupMagic.
/// The owner job and hero job jointly select a group-magic array index. A missing
/// owner or an unsupported job maps to zero, and FindGroupMagic still calls
/// FindMagic(0), matching the Delphi two-step implementation.
/// </summary>
public static class HeroGroupMagicLookup
{
    public static int GetGroupMagicId(int? masterJob, int heroJob)
    {
        if (masterJob is null) return 0;

        return (masterJob.Value, heroJob) switch
        {
            (0, 0) => 60,
            (0, 1) => 62,
            (0, 2) => 61,
            (1, 0) => 62,
            (1, 1) => 65,
            (1, 2) => 64,
            (2, 0) => 61,
            (2, 1) => 64,
            (2, 2) => 63,
            _ => 0
        };
    }

    /// <summary>
    /// Matches THeroObject.FindGroupMagic: calculate the group ID, then call
    /// TSmartObject.FindMagic, which returns the object at that array index if
    /// the index is below the table length, or nil otherwise.
    /// </summary>
    public static HeroGroupMagicLookupResult FindGroupMagic(
        int? masterJob,
        int heroJob,
        IHeroUserMagicTable magicTable)
    {
        ArgumentNullException.ThrowIfNull(magicTable);

        int magicId = GetGroupMagicId(masterJob, heroJob);
        object? magic = magicId < magicTable.Count ? magicTable.GetAt(magicId) : null;
        return new HeroGroupMagicLookupResult(magicId, magic);
    }
}
