namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Read-only access to the ordered custom-monster configuration list.</summary>
/// <remarks>
/// The owner must return a lease for the same read lock used by its Delphi-style
/// custom-monster list. The list is scanned in place and is not sorted or copied.
/// </remarks>
public interface ICustomMonsterAppearanceSource
{
    IDisposable AcquireReadLock();
    int Count { get; }
    ushort GetAppearanceAt(int index);
}

/// <summary>
/// The metadata/configuration match consumed by CreateBaseObjectByRace's custom-monster branch.
/// ConfigIndex points into the source list and remains meaningful only while the configuration
/// catalog is unchanged; callers that need the live config should reacquire it under its lock.
/// </summary>
public readonly record struct MonsterAppearanceMatch(
    string MonsterName,
    int BaseRaceCode,
    byte RaceImage,
    ushort Appearance,
    byte MonsterRace,
    int ConfigIndex,
    bool IsAnimal);

/// <summary>
/// Ports the custom-monster appearance lookup branch in UsrEngn.CreateBaseObjectByRace.
/// Only base race codes 154, 155, 156, 157 and 159 enter the branch. It reuses the
/// source-specific MonsterMetadataLookup policy, requires RaceImage 156, then scans the
/// custom config list in physical order and selects the first matching MonsterAppr.
/// No monster construction is attempted here.
/// </summary>
public sealed class MonsterAppearanceLookup
{
    private static readonly HashSet<int> SupportedBaseRaceCodes = [154, 155, 156, 157, 159];
    private readonly MonsterMetadataLookup _metadata;
    private readonly ICustomMonsterAppearanceSource _customMonsters;

    public MonsterAppearanceLookup(
        MonsterMetadataLookup metadata,
        ICustomMonsterAppearanceSource customMonsters)
    {
        _metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
        _customMonsters = customMonsters ?? throw new ArgumentNullException(nameof(customMonsters));
    }

    /// <summary>
    /// Returns the first configuration matching the monster's appearance. A miss leaves
    /// catalogs untouched past the lookup that failed and returns null. For base race 157,
    /// the result carries the source's animal/body-drop specialization flag.
    /// </summary>
    public MonsterAppearanceMatch? FindCustomAppearance(string? monsterName, int baseRaceCode)
    {
        if (!SupportedBaseRaceCodes.Contains(baseRaceCode))
            return null;

        byte raceImage = 0;
        ushort appearance = 0;
        byte monsterRace = 0;
        if (!_metadata.GetMonRaceImgAndAppr(monsterName, ref raceImage, ref appearance, ref monsterRace) ||
            raceImage != 156)
            return null;

        using (_customMonsters.AcquireReadLock())
        {
            for (int index = 0; index < _customMonsters.Count; index++)
            {
                if (_customMonsters.GetAppearanceAt(index) == appearance)
                {
                    return new MonsterAppearanceMatch(
                        monsterName ?? string.Empty,
                        baseRaceCode,
                        raceImage,
                        appearance,
                        monsterRace,
                        index,
                        IsAnimal: baseRaceCode == 157);
                }
            }
        }

        return null;
    }
}
