using GameOfGeeM2.CSharp.ClientHge;
using GameOfGeeM2.CSharp.ClientHge.RecoveredSlices;
static void Check(bool b,string m){if(!b)throw new Exception(m);}
Check(CacheFilterOptionPolicy.ToNativeMask(CacheEntryFilterOptions.None)==0,"none");
Check(CacheFilterOptionPolicy.ToNativeMask(CacheEntryFilterOptions.NormalEntry)==1,"normal");
var all=CacheEntryFilterOptions.NormalEntry|CacheEntryFilterOptions.StableEntry|CacheEntryFilterOptions.StickyEntry|CacheEntryFilterOptions.CookieEntry|CacheEntryFilterOptions.UrlHistoryEntry|CacheEntryFilterOptions.TrackOfflineEntry|CacheEntryFilterOptions.TrackOnlineEntry|CacheEntryFilterOptions.SparseEntry|CacheEntryFilterOptions.OcxEntry;
Check(CacheFilterOptionPolicy.ToNativeMask(all)==0x00330037,"all mapped bits");
Check(CacheFilterOptionPolicy.ToNativeMask((CacheEntryFilterOptions)(1u<<31))==0,"unknown bit ignored");
Check(CacheFilterOptionPolicy.ToNativeMask(CacheEntryFilterOptions.CookieEntry|CacheEntryFilterOptions.UrlHistoryEntry)==0x00300000,"sparse selection");
Console.WriteLine("CacheFilterOptionPolicy checks passed.");
