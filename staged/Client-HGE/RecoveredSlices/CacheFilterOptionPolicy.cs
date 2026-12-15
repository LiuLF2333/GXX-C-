namespace GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;

using GameOfGeeM2.CSharp.ClientHge;

/// <summary>Pure projection of TIECache.UpdateFilterOptionValue.</summary>
public static class CacheFilterOptionPolicy
{
    private static readonly CacheEntryFilterOptions[] Options =
    {
        CacheEntryFilterOptions.NormalEntry, CacheEntryFilterOptions.StableEntry,
        CacheEntryFilterOptions.StickyEntry, CacheEntryFilterOptions.CookieEntry,
        CacheEntryFilterOptions.UrlHistoryEntry, CacheEntryFilterOptions.TrackOfflineEntry,
        CacheEntryFilterOptions.TrackOnlineEntry, CacheEntryFilterOptions.SparseEntry,
        CacheEntryFilterOptions.OcxEntry
    };

    private static readonly uint[] Values =
    {
        0x00000001, 0x00000002, 0x00000004, 0x00100000, 0x00200000,
        0x00000010, 0x00000020, 0x00010000, 0x00020000
    };

    public static uint ToNativeMask(CacheEntryFilterOptions options)
    {
        uint mask = 0;
        for (int i = 0; i < Values.Length; i++)
        {
            if ((options & Options[i]) != 0)
                mask = unchecked(mask + Values[i]);
        }
        return mask;
    }
}
