namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>Value projection of one Delphi pTMonInfo row.</summary>
public sealed record MonsterMetadataRecord(string Name, byte Race, byte RaceImage, ushort Appearance);

/// <summary>
/// Read-only access to the engine's MonsterList in its existing sorted order.
/// The host must hold the same read lock used by MonsterList while the returned
/// lease is alive, and CompareAnsiText must match Delphi AnsiCompareText for the
/// active Windows ANSI locale.
/// </summary>
public interface IMonsterMetadataSource
{
    IDisposable AcquireReadLock();
    int Count { get; }
    MonsterMetadataRecord GetAt(int index);
    int CompareAnsiText(string left, string right);
}

/// <summary>
/// Ports UsrEngn's FindMonster and its four race metadata/name lookups without
/// copying or re-sorting the source catalog. FindMonster is a case-insensitive
/// binary search that continues left after a hit and returns the first matching
/// index (the lower bound), just like the Delphi implementation.
/// </summary>
public sealed class MonsterMetadataLookup
{
    private readonly IMonsterMetadataSource _source;

    public MonsterMetadataLookup(IMonsterMetadataSource source) =>
        _source = source ?? throw new ArgumentNullException(nameof(source));

    public bool FindMonster(string? monsterName, out int index)
    {
        using (_source.AcquireReadLock())
            return FindMonsterLocked(monsterName ?? string.Empty, out index);
    }

    public MonsterMetadataRecord? GetMonInfo(string? monsterName)
    {
        using (_source.AcquireReadLock())
        {
            bool found = FindMonsterLocked(monsterName ?? string.Empty, out int index);
            return found ? _source.GetAt(index) : null;
        }
    }

    public int GetMonRace(string? monsterName) => GetMonInfo(monsterName)?.Race ?? -1;

    public int GetMonRaceImg(string? monsterName) => GetMonInfo(monsterName)?.RaceImage ?? -1;

    /// <summary>
    /// Mirrors Delphi var parameters: on a miss the method returns false and
    /// leaves all three caller-provided values unchanged.
    /// </summary>
    public bool GetMonRaceImgAndAppr(
        string? monsterName,
        ref byte raceImage,
        ref ushort appearance,
        ref byte race)
    {
        using (_source.AcquireReadLock())
        {
            if (!FindMonsterLocked(monsterName ?? string.Empty, out int index))
                return false;

            MonsterMetadataRecord info = _source.GetAt(index);
            raceImage = info.RaceImage;
            appearance = info.Appearance;
            race = info.Race;
            return true;
        }
    }

    /// <summary>Returns the first catalog row with this race, preserving source order.</summary>
    public string GetMonName(int race)
    {
        using (_source.AcquireReadLock())
        {
            for (int i = 0; i < _source.Count; i++)
            {
                MonsterMetadataRecord info = _source.GetAt(i);
                if (info.Race == race)
                    return info.Name;
            }
        }
        return string.Empty;
    }

    private bool FindMonsterLocked(string monsterName, out int index)
    {
        int low = 0;
        int high = _source.Count - 1;
        bool found = false;

        while (low <= high)
        {
            int middle = low + ((high - low) >> 1);
            int compare = _source.CompareAnsiText(_source.GetAt(middle).Name, monsterName);
            if (compare < 0)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
                if (compare == 0)
                    found = true;
            }
        }

        index = low;
        return found;
    }
}
