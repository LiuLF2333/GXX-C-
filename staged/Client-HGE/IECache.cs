// C# port of the external IE CACHE Component v1.02 documented in the Delphi source header.
// WinINet remains a Windows native dependency. This wrapper deliberately keeps
// cache groups, entry metadata, cache-file staging/commit, and stream reads at
// the native boundary so the on-disk cache format remains owned by WinINet.

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.ClientHge;

[Flags]
public enum CacheEntryFilterOptions : uint
{
    None = 0,
    NormalEntry = 0x00000001,
    StableEntry = 0x00000002,
    StickyEntry = 0x00000004,
    CookieEntry = 0x00100000,
    UrlHistoryEntry = 0x00200000,
    TrackOfflineEntry = 0x00000010,
    TrackOnlineEntry = 0x00000020,
    SparseEntry = 0x00010000,
    OcxEntry = 0x00020000
}

public enum CacheSearchPattern
{
    All,
    Cookies,
    History,
    Url
}

public sealed class CacheEntryInfo
{
    public string SourceUrlName { get; internal set; } = string.Empty;
    public string LocalFileName { get; internal set; } = string.Empty;
    public uint EntryType { get; internal set; }
    public uint UseCount { get; internal set; }
    public uint HitRate { get; internal set; }
    public ulong FileSize { get; internal set; }
    public DateTime LastModifiedTime { get; internal set; }
    public DateTime ExpireTime { get; internal set; }
    public DateTime LastAccessTime { get; internal set; }
    public DateTime LastSyncTime { get; internal set; }
    public string HeaderInfo { get; internal set; } = string.Empty;
    public string FileExtension { get; internal set; } = string.Empty;
    public uint ExemptDelta { get; internal set; }
}

public sealed class CacheGroupInfo
{
    public uint DiskUsage { get; set; }
    public uint DiskQuota { get; set; }
    public uint[] OwnerStorage { get; } = new uint[4];
    public string GroupName { get; set; } = string.Empty;
}

public sealed class CacheEntryEventArgs(CacheEntryInfo entry) : EventArgs
{
    public CacheEntryInfo Entry { get; } = entry;
    public bool Cancel { get; set; }
}

public sealed class CacheGroupEventArgs(long groupId, CacheGroupInfo group) : EventArgs
{
    public long GroupId { get; } = groupId;
    public CacheGroupInfo Group { get; } = group;
    public bool Cancel { get; set; }
}

/// <summary>
/// Managed wrapper for the original WinINet URL-cache component.
/// Returned status values are Win32 error codes; zero denotes success.
/// </summary>
public sealed class IECache : IDisposable
{
    private const uint ErrorFileNotFound = 2;
    private const uint ErrorInsufficientBuffer = 122;
    private const uint ErrorNoMoreItems = 259;
    private const uint CacheGroupAttributeGetAll = 0xFFFFFFFF;
    private const uint CacheGroupFlagNonPurgeable = 0x00000001;
    private const uint CacheGroupFlagFlushUrlOnDelete = 0x00000002;
    private const uint CacheGroupTypeInvalid = 0x00000001;
    private const uint CacheGroupReadWriteMask = 0x00000004 | 0x00000008 | 0x00000010 | 0x00000020;
    private const uint InternetCacheGroupAdd = 0;
    private const uint InternetCacheGroupRemove = 1;

    private const uint CacheEntryAttributeFc = 0x00000004;
    private const uint CacheEntryHitRateFc = 0x00000010;
    private const uint CacheEntryModTimeFc = 0x00000040;
    private const uint CacheEntryExpTimeFc = 0x00000080;
    private const uint CacheEntryAccTimeFc = 0x00000100;
    private const uint CacheEntrySyncTimeFc = 0x00000200;
    private const uint CacheEntryExemptDeltaFc = 0x00000800;

    private IntPtr _groupFindHandle;
    private IntPtr _entryFindHandle;
    private bool _disposed;

    public CacheGroupInfo GroupInfo { get; } = new();
    public CacheEntryInfo EntryInfo { get; private set; } = new();
    public byte[] Content { get; private set; } = Array.Empty<byte>();
    public CacheSearchPattern SearchPattern { get; set; }
    public event EventHandler<CacheEntryEventArgs>? EntryFound;
    public event EventHandler<CacheGroupEventArgs>? GroupFound;

    public CacheEntryFilterOptions FilterOptions { get; set; } =
        CacheEntryFilterOptions.NormalEntry | CacheEntryFilterOptions.CookieEntry |
        CacheEntryFilterOptions.UrlHistoryEntry | CacheEntryFilterOptions.TrackOfflineEntry |
        CacheEntryFilterOptions.TrackOnlineEntry | CacheEntryFilterOptions.StickyEntry;

    public bool LibraryFound => Native.IsAvailable;

    public long CreateGroup()
    {
        if (!Native.IsAvailable) return ErrorFileNotFound;
        long id = Native.CreateUrlCacheGroup(0, IntPtr.Zero);
        return id != 0 ? id : Native.LastError;
    }

    public uint DeleteGroup(long groupId)
    {
        if (!Native.IsAvailable) return ErrorFileNotFound;
        return Native.DeleteUrlCacheGroup(groupId, CacheGroupFlagFlushUrlOnDelete, IntPtr.Zero)
            ? 0 : Native.LastError;
    }

    public uint GetGroupInfo(long groupId)
    {
        if (!Native.IsAvailable) return ErrorFileNotFound;
        Native.NativeGroupInfo native = Native.NativeGroupInfo.Create();
        uint size = (uint)Marshal.SizeOf<Native.NativeGroupInfo>();
        if (!Native.GetUrlCacheGroupAttributeA(groupId, 0, CacheGroupAttributeGetAll,
                ref native, ref size, IntPtr.Zero)) return Native.LastError;

        GroupInfo.DiskUsage = native.DiskUsage;
        GroupInfo.DiskQuota = native.DiskQuota;
        Array.Copy(native.OwnerStorage ?? Array.Empty<uint>(), GroupInfo.OwnerStorage,
            Math.Min(4, native.OwnerStorage?.Length ?? 0));
        GroupInfo.GroupName = native.GroupName ?? string.Empty;
        return 0;
    }

    public uint SetGroupInfo(long groupId)
    {
        if (!Native.IsAvailable) return ErrorFileNotFound;
        Native.NativeGroupInfo native = Native.NativeGroupInfo.Create();
        native.GroupSize = (uint)Marshal.SizeOf<Native.NativeGroupInfo>();
        native.GroupFlags = CacheGroupFlagNonPurgeable;
        native.GroupType = CacheGroupTypeInvalid;
        native.DiskQuota = GroupInfo.DiskQuota;
        Array.Copy(GroupInfo.OwnerStorage, native.OwnerStorage!, 4);
        native.GroupName = GroupInfo.GroupName.Length >= 120
            ? GroupInfo.GroupName[..119] : GroupInfo.GroupName;
        return Native.SetUrlCacheGroupAttributeA(groupId, 0, CacheGroupReadWriteMask,
            ref native, IntPtr.Zero) ? 0 : Native.LastError;
    }

    public uint AddUrlToGroup(long groupId, string url) => SetUrlGroup(groupId, url, InternetCacheGroupAdd);
    public uint RemoveUrlFromGroup(long groupId, string url) => SetUrlGroup(groupId, url, InternetCacheGroupRemove);

    private static uint SetUrlGroup(long groupId, string url, uint operation)
    {
        if (!Native.IsAvailable) return ErrorFileNotFound;
        return Native.SetUrlCacheEntryGroupA(url, operation, groupId, IntPtr.Zero, 0, IntPtr.Zero)
            ? 0 : Native.LastError;
    }

    public uint FindFirstGroup(out long groupId)
    {
        groupId = 0;
        if (!Native.IsAvailable) return ErrorFileNotFound;
        _groupFindHandle = Native.FindFirstUrlCacheGroup(0, 0, IntPtr.Zero, 0, ref groupId, IntPtr.Zero);
        if (_groupFindHandle == IntPtr.Zero) return Native.LastError;
        GetGroupInfo(groupId);
        return 0;
    }

    public bool FindNextGroup(out long groupId)
    {
        groupId = 0;
        if (!Native.IsAvailable || _groupFindHandle == IntPtr.Zero) return false;
        if (!Native.FindNextUrlCacheGroup(_groupFindHandle, ref groupId, IntPtr.Zero)) return false;
        GetGroupInfo(groupId);
        return true;
    }

    public uint RetrieveGroups()
    {
        uint status = FindFirstGroup(out long groupId);
        if (status != 0) return status;
        bool cancel = false;
        do
        {
            var args = new CacheGroupEventArgs(groupId, GroupInfo);
            GroupFound?.Invoke(this, args);
            cancel = args.Cancel;
            if (cancel || !FindNextGroup(out groupId)) break;
        } while (true);
        return 0;
    }

    public uint CreateEntry(string url, string fileExtension, uint expectedFileSize, out string fileName)
    {
        fileName = string.Empty;
        if (!Native.IsAvailable) return ErrorFileNotFound;
        var path = new StringBuilder(260);
        if (!Native.CreateUrlCacheEntryA(url, expectedFileSize, fileExtension, path, 0)) return Native.LastError;
        fileName = path.ToString();
        return 0;
    }

    public uint CopyFileToCache(string url, string sourceFileName, uint cacheType, DateTime expire)
    {
        if (!Native.IsAvailable || !File.Exists(sourceFileName)) return ErrorFileNotFound;
        var info = new FileInfo(sourceFileName);
        string extension = Path.GetExtension(sourceFileName).TrimStart('.');
        uint status = CreateEntry(url, extension, checked((uint)Math.Min(info.Length, uint.MaxValue)), out string cachePath);
        if (status != 0) return status;
        try
        {
            File.Copy(sourceFileName, cachePath, true);
            return Native.CommitUrlCacheEntryA(url, cachePath, ToFileTime(expire), ToFileTime(DateTime.Now),
                cacheType, IntPtr.Zero, 0, extension, 0) ? 0 : Native.LastError;
        }
        catch (IOException)
        {
            return Native.LastError != 0 ? Native.LastError : ErrorFileNotFound;
        }
        catch (UnauthorizedAccessException)
        {
            return Native.LastError != 0 ? Native.LastError : ErrorFileNotFound;
        }
    }

    public uint DeleteEntry(string url)
    {
        if (!Native.IsAvailable) return 0; // matches the Delphi component's no-library behavior
        if (!Native.DeleteUrlCacheEntryA(url)) return Native.LastError;
        ClearEntryValues();
        return 0;
    }

    public uint GetEntryInfo(string url)
    {
        if (!Native.IsAvailable) return ErrorFileNotFound;
        uint size = 0;
        Native.GetUrlCacheEntryInfoExA(url, IntPtr.Zero, ref size, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0);
        if (size == 0) return Native.LastError;
        IntPtr buffer = Marshal.AllocHGlobal(checked((int)size));
        try
        {
            if (!Native.GetUrlCacheEntryInfoExA(url, buffer, ref size, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0))
                return Native.LastError;
            EntryInfo = ReadEntryInfo(buffer);
            return 0;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public uint SetEntryInfo(string url)
    {
        if (!Native.IsAvailable) return ErrorFileNotFound;
        Native.NativeCacheEntryInfo info = Native.NativeCacheEntryInfo.Create();
        info.CacheEntryType = EntryInfo.EntryType;
        info.HitRate = EntryInfo.HitRate;
        info.LastModifiedTime = ToFileTime(EntryInfo.LastModifiedTime);
        info.ExpireTime = ToFileTime(EntryInfo.ExpireTime);
        info.LastAccessTime = ToFileTime(EntryInfo.LastAccessTime);
        info.LastSyncTime = ToFileTime(EntryInfo.LastSyncTime);
        info.Reserved = EntryInfo.ExemptDelta;
        uint fields = CacheEntryAttributeFc | CacheEntryHitRateFc | CacheEntryModTimeFc |
                      CacheEntryExpTimeFc | CacheEntryAccTimeFc | CacheEntrySyncTimeFc |
                      CacheEntryExemptDeltaFc;
        return Native.SetUrlCacheEntryInfoA(url, ref info, fields) ? 0 : Native.LastError;
    }

    public uint GetEntryContent(string url)
    {
        if (!Native.IsAvailable) return ErrorFileNotFound;
        uint infoSize = 0;
        IntPtr initial = Native.RetrieveUrlCacheEntryStreamA(url, IntPtr.Zero, ref infoSize, true, 0);
        if (initial != IntPtr.Zero) Native.UnlockUrlCacheEntryStream(initial, 0);
        if (infoSize == 0) return Native.LastError;

        IntPtr entryBuffer = Marshal.AllocHGlobal(checked((int)infoSize));
        IntPtr stream = IntPtr.Zero;
        try
        {
            stream = Native.RetrieveUrlCacheEntryStreamA(url, entryBuffer, ref infoSize, true, 0);
            if (stream == IntPtr.Zero) return Native.LastError;
            EntryInfo = ReadEntryInfo(entryBuffer);
            if (EntryInfo.FileSize > int.MaxValue - 1) return 8; // ERROR_NOT_ENOUGH_MEMORY
            int length = (int)EntryInfo.FileSize;
            var content = new byte[length + 1];
            int offset = 0;
            while (offset < length)
            {
                uint requested = (uint)(length - offset);
                IntPtr chunk = Marshal.AllocHGlobal(checked((int)requested));
                try
                {
                    if (!Native.ReadUrlCacheEntryStream(stream, (uint)offset, chunk, ref requested, 0))
                        return Native.LastError;
                    if (requested == 0) break;
                    Marshal.Copy(chunk, content, offset, checked((int)requested));
                    offset += checked((int)requested);
                }
                finally { Marshal.FreeHGlobal(chunk); }
            }
            Content = content;
            return 0;
        }
        finally
        {
            if (stream != IntPtr.Zero) Native.UnlockUrlCacheEntryStream(stream, 0);
            Marshal.FreeHGlobal(entryBuffer);
        }
    }

    public uint FindFirstEntry(long groupId)
    {
        if (!Native.IsAvailable) return ErrorFileNotFound;
        if (_entryFindHandle != IntPtr.Zero) CloseFindEntry();
        uint size = 0;
        string? pattern = GetSearchPattern();
        Native.FindFirstUrlCacheEntryExA(pattern, 0, (uint)FilterOptions, groupId,
            IntPtr.Zero, ref size, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (size == 0) return Native.LastError;
        IntPtr buffer = Marshal.AllocHGlobal(checked((int)size));
        try
        {
            _entryFindHandle = Native.FindFirstUrlCacheEntryExA(pattern, 0, (uint)FilterOptions,
                groupId, buffer, ref size, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (_entryFindHandle == IntPtr.Zero) return Native.LastError;
            EntryInfo = ReadEntryInfo(buffer);
            return 0;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public uint FindNextEntry()
    {
        if (!Native.IsAvailable || _entryFindHandle == IntPtr.Zero) return ErrorFileNotFound;
        uint size = 0;
        Native.FindNextUrlCacheEntryExA(_entryFindHandle, IntPtr.Zero, ref size,
            IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        if (size == 0) return Native.LastError;
        IntPtr buffer = Marshal.AllocHGlobal(checked((int)size));
        try
        {
            if (!Native.FindNextUrlCacheEntryExA(_entryFindHandle, buffer, ref size,
                    IntPtr.Zero, IntPtr.Zero, IntPtr.Zero)) return Native.LastError;
            EntryInfo = ReadEntryInfo(buffer);
            return 0;
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    public bool CloseFindEntry()
    {
        if (!Native.IsAvailable || _entryFindHandle == IntPtr.Zero) return false;
        IntPtr handle = _entryFindHandle;
        _entryFindHandle = IntPtr.Zero;
        return Native.FindCloseUrlCache(handle);
    }

    public void RetrieveEntries(long groupId)
    {
        uint status = FindFirstEntry(groupId);
        try
        {
            while (status == 0)
            {
                var args = new CacheEntryEventArgs(EntryInfo);
                EntryFound?.Invoke(this, args);
                if (args.Cancel) break;
                status = FindNextEntry();
            }
        }
        finally { CloseFindEntry(); }
    }

    public void ClearAllEntries()
    {
        if (!Native.IsAvailable) return;
        uint status = FindFirstEntry(0);
        while (status == 0)
        {
            string url = EntryInfo.SourceUrlName;
            DeleteEntry(url);
            status = FindNextEntry();
            if (status == ErrorNoMoreItems) break;
        }
        CloseFindEntry();
    }

    public void ClearEntryValues()
    {
        EntryInfo = new CacheEntryInfo();
        Content = Array.Empty<byte>();
    }

    private string? GetSearchPattern() => SearchPattern switch
    {
        CacheSearchPattern.All => null,
        CacheSearchPattern.Cookies => "Cookie:",
        CacheSearchPattern.History => "Visited:",
        CacheSearchPattern.Url => string.Empty,
        _ => null
    };

    private static CacheEntryInfo ReadEntryInfo(IntPtr pointer)
    {
        var value = Marshal.PtrToStructure<Native.NativeCacheEntryInfo>(pointer);
        ulong size = ((ulong)value.SizeHigh << 32) | value.SizeLow;
        return new CacheEntryInfo
        {
            SourceUrlName = PtrToAnsi(value.SourceUrlName),
            LocalFileName = PtrToAnsi(value.LocalFileName),
            EntryType = value.CacheEntryType,
            UseCount = value.UseCount,
            HitRate = value.HitRate,
            FileSize = size,
            LastModifiedTime = FromFileTime(value.LastModifiedTime),
            ExpireTime = FromFileTime(value.ExpireTime),
            LastAccessTime = FromFileTime(value.LastAccessTime),
            LastSyncTime = FromFileTime(value.LastSyncTime),
            HeaderInfo = PtrToAnsi(value.HeaderInfo),
            FileExtension = PtrToAnsi(value.FileExtension),
            ExemptDelta = value.ReservedFields.Reserved
        };
    }

    private static string PtrToAnsi(IntPtr pointer) => pointer == IntPtr.Zero
        ? string.Empty : Marshal.PtrToStringAnsi(pointer) ?? string.Empty;

    private static System.Runtime.InteropServices.ComTypes.FILETIME ToFileTime(DateTime value)
    {
        long ticks = (value == default ? DateTime.FromFileTime(0) : value).ToFileTime();
        return new System.Runtime.InteropServices.ComTypes.FILETIME
        {
            dwLowDateTime = unchecked((int)ticks),
            dwHighDateTime = unchecked((int)(ticks >> 32))
        };
    }

    private static DateTime FromFileTime(System.Runtime.InteropServices.ComTypes.FILETIME value)
    {
        long ticks = ((long)value.dwHighDateTime << 32) | (uint)value.dwLowDateTime;
        try { return DateTime.FromFileTime(ticks); }
        catch (ArgumentOutOfRangeException) { return default; }
    }

    public void Dispose()
    {
        if (_disposed) return;
        CloseFindEntry();
        if (_groupFindHandle != IntPtr.Zero && Native.IsAvailable)
        {
            Native.FindCloseUrlCache(_groupFindHandle);
            _groupFindHandle = IntPtr.Zero;
        }
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    private static class Native
    {
        private const string WinInet = "wininet.dll";
        internal static readonly bool IsAvailable = Probe();
        internal static uint LastError => unchecked((uint)Marshal.GetLastWin32Error());

        private static bool Probe()
        {
            if (!OperatingSystem.IsWindows()) return false;
            if (!NativeLibrary.TryLoad(WinInet, out IntPtr module)) return false;
            try
            {
                string[] exports = { "FindFirstUrlCacheGroup", "FindNextUrlCacheGroup",
                    "GetUrlCacheGroupAttributeA", "SetUrlCacheGroupAttributeA",
                    "FindFirstUrlCacheEntryExA" };
                foreach (string export in exports)
                    if (!NativeLibrary.TryGetExport(module, export, out _)) return false;
                return true;
            }
            finally { NativeLibrary.Free(module); }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        internal struct NativeGroupInfo
        {
            public uint GroupSize, GroupFlags, GroupType, DiskUsage, DiskQuota;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)] public uint[]? OwnerStorage;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 120)] public string? GroupName;
            internal static NativeGroupInfo Create() => new()
            {
                OwnerStorage = new uint[4], GroupName = string.Empty
            };
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct NativeCacheEntryInfo
        {
            public uint StructSize;
            public IntPtr SourceUrlName;
            public IntPtr LocalFileName;
            public uint CacheEntryType, UseCount, HitRate, SizeLow, SizeHigh;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastModifiedTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME ExpireTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastSyncTime;
            public IntPtr HeaderInfo;
            public uint HeaderInfoSize;
            public IntPtr FileExtension;
            public NativeCacheEntryReserved ReservedFields;

            // WinINet declares these names as a DWORD union, so both map to the
            // same four bytes in the native cache-entry structure.
            public uint Reserved { readonly get => ReservedFields.Reserved; set => ReservedFields.Reserved = value; }
            public uint ExemptDelta { readonly get => ReservedFields.ExemptDelta; set => ReservedFields.ExemptDelta = value; }

            internal static NativeCacheEntryInfo Create() => new()
            {
                StructSize = (uint)Marshal.SizeOf<NativeCacheEntryInfo>()
            };
        }

        [StructLayout(LayoutKind.Explicit, Size = sizeof(uint))]
        internal struct NativeCacheEntryReserved
        {
            [FieldOffset(0)] public uint Reserved;
            [FieldOffset(0)] public uint ExemptDelta;
        }

        [DllImport(WinInet, ExactSpelling = true, SetLastError = true)]
        internal static extern IntPtr FindFirstUrlCacheGroup(uint flags, uint filter,
            IntPtr searchCondition, uint searchConditionSize, ref long groupId, IntPtr reserved);

        [DllImport(WinInet, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool FindNextUrlCacheGroup(IntPtr findHandle, ref long groupId, IntPtr reserved);

        [DllImport(WinInet, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetUrlCacheGroupAttributeA(long groupId, uint flags, uint attributes,
            ref Native.NativeGroupInfo groupInfo, ref uint groupInfoSize, IntPtr reserved);

        [DllImport(WinInet, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetUrlCacheGroupAttributeA(long groupId, uint flags, uint attributes,
            ref Native.NativeGroupInfo groupInfo, IntPtr reserved);

        [DllImport(WinInet, ExactSpelling = true, CharSet = CharSet.Ansi, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetUrlCacheEntryGroupA(string url, uint flags, long groupId,
            IntPtr groupAttributes, uint reserved, IntPtr reserved2);

        [DllImport(WinInet, ExactSpelling = true, CharSet = CharSet.Ansi, SetLastError = true)]
        internal static extern long CreateUrlCacheGroup(uint flags, IntPtr reserved);

        [DllImport(WinInet, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool DeleteUrlCacheGroup(long groupId, uint flags, IntPtr reserved);

        [DllImport(WinInet, ExactSpelling = true, CharSet = CharSet.Ansi, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CreateUrlCacheEntryA(string url, uint expectedFileSize,
            string fileExtension, StringBuilder fileName, uint reserved);

        [DllImport(WinInet, ExactSpelling = true, CharSet = CharSet.Ansi, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CommitUrlCacheEntryA(string url, string localFileName,
            System.Runtime.InteropServices.ComTypes.FILETIME expireTime,
            System.Runtime.InteropServices.ComTypes.FILETIME lastModifiedTime, uint cacheEntryType,
            IntPtr headerInfo, uint headerSize, string fileExtension, uint reserved);

        [DllImport(WinInet, ExactSpelling = true, CharSet = CharSet.Ansi, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool DeleteUrlCacheEntryA(string url);

        [DllImport(WinInet, ExactSpelling = true, CharSet = CharSet.Ansi, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool GetUrlCacheEntryInfoExA(string url, IntPtr cacheEntryInfo,
            ref uint cacheEntryInfoSize, IntPtr reserved, IntPtr groupId, IntPtr reserved2, uint flags);

        [DllImport(WinInet, ExactSpelling = true, CharSet = CharSet.Ansi, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetUrlCacheEntryInfoA(string url, ref NativeCacheEntryInfo cacheEntryInfo,
            uint fieldControl);

        [DllImport(WinInet, ExactSpelling = true, CharSet = CharSet.Ansi, SetLastError = true)]
        internal static extern IntPtr FindFirstUrlCacheEntryExA(string? urlSearchPattern, uint flags,
            uint filter, long groupId, IntPtr firstCacheEntryInfo, ref uint entryInfoBufferSize,
            IntPtr reserved, IntPtr firstCacheEntry, IntPtr reserved2);

        [DllImport(WinInet, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool FindNextUrlCacheEntryExA(IntPtr findHandle, IntPtr cacheEntryInfo,
            ref uint entryInfoBufferSize, IntPtr reserved, IntPtr reserved2, IntPtr reserved3);

        [DllImport(WinInet, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool FindCloseUrlCache(IntPtr findHandle);

        [DllImport(WinInet, ExactSpelling = true, CharSet = CharSet.Ansi, SetLastError = true)]
        internal static extern IntPtr RetrieveUrlCacheEntryStreamA(string url, IntPtr cacheEntryInfo,
            ref uint cacheEntryInfoBufferSize, [MarshalAs(UnmanagedType.Bool)] bool randomRead, uint reserved);

        [DllImport(WinInet, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool ReadUrlCacheEntryStream(IntPtr stream, uint location,
            IntPtr buffer, ref uint bufferSize, uint reserved);

        [DllImport(WinInet, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool UnlockUrlCacheEntryStream(IntPtr stream, uint reserved);
    }
}
