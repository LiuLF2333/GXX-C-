using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace GameOfGeeM2.CSharp.MicroServer;

public readonly record struct DirectoryFindEntry(string Name, bool IsDirectory);

/// <summary>
/// Ordered Win32 FindFirstFile/FindNextFile adapter. Implementations yield entries in native
/// enumeration order; a mask is applied by the underlying API, including Windows wildcard rules.
/// </summary>
public interface IDirectoryFindApi
{
    IEnumerable<DirectoryFindEntry> Enumerate(string searchPattern);
}

public interface IDirWalkSink
{
    void Accept(string fullPath);
}

public sealed class StringListSink(ICollection<string> list) : IDirWalkSink
{
    private readonly ICollection<string> _list = list ?? throw new ArgumentNullException(nameof(list));
    public void Accept(string fullPath) => _list.Add(fullPath);
}

public sealed class CountSink : IDirWalkSink
{
    public int Count { get; private set; }
    public string? Last { get; private set; }
    public void Accept(string fullPath)
    {
        Count++;
        Last = fullPath;
    }
}

/// <summary>
/// Recreates the MicroServer recursive file walk recovered from Method_72AEE0.
/// Files are delivered in FindNext order; directories are descended into immediately before
/// processing the next sibling. Non-recursive traversal deliberately ignores subdirectories.
/// </summary>
public sealed class DirectoryWalker(IDirectoryFindApi findApi)
{
    private readonly IDirectoryFindApi _findApi = findApi ?? throw new ArgumentNullException(nameof(findApi));

    public void Walk(string directory, string mask, bool recurse, IDirWalkSink sink)
    {
        ArgumentNullException.ThrowIfNull(directory);
        ArgumentNullException.ThrowIfNull(mask);
        ArgumentNullException.ThrowIfNull(sink);
        if (directory.Length == 0)
            return;

        var normalizedDirectory = directory[^1] is '\\' or '/' ? directory : directory + Path.DirectorySeparatorChar;
        WalkRecursive(normalizedDirectory, mask, recurse, sink);
    }

    public List<string> WalkToList(string directory, string mask, bool recurse)
    {
        var result = new List<string>();
        WalkToList(directory, mask, recurse, result);
        return result;
    }

    public void WalkToList(string directory, string mask, bool recurse, ICollection<string> list)
    {
        ArgumentNullException.ThrowIfNull(list);
        Walk(directory, mask, recurse, new StringListSink(list));
    }

    public int CountFiles(string directory, string mask, bool recurse)
    {
        var sink = new CountSink();
        Walk(directory, mask, recurse, sink);
        return sink.Count;
    }

    private void WalkRecursive(string directory, string mask, bool recurse, IDirWalkSink sink)
    {
        IEnumerable<DirectoryFindEntry> entries;
        try
        {
            entries = _findApi.Enumerate(directory + mask) ?? Array.Empty<DirectoryFindEntry>();
        }
        catch (DirectoryNotFoundException)
        {
            return;
        }
        catch (FileNotFoundException)
        {
            return;
        }
        catch (IOException)
        {
            return;
        }

        foreach (var entry in entries)
        {
            if (entry.Name is "." or "..")
                continue;

            if (entry.IsDirectory)
            {
                if (recurse)
                {
                    var childDirectory = directory + entry.Name + Path.DirectorySeparatorChar;
                    WalkRecursive(childDirectory, mask, recurse, sink);
                }
                continue;
            }

            sink.Accept(directory + entry.Name);
        }
    }
}

/// <summary>Production adapter backed directly by FindFirstFileW/FindNextFileW.</summary>
public sealed class Win32DirectoryFindApi : IDirectoryFindApi
{
    public IEnumerable<DirectoryFindEntry> Enumerate(string searchPattern)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Win32 FindFirstFile enumeration is Windows-only.");

        using var handle = Native.FindFirstFile(searchPattern, out var data);
        if (handle.IsInvalid)
            yield break;

        do
        {
            yield return new DirectoryFindEntry(data.FileName, (data.Attributes & Native.FileAttributeDirectory) != 0);
        }
        while (Native.FindNextFile(handle, out data));
    }

    private static class Native
    {
        internal const uint FileAttributeDirectory = 0x10;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct FindData
        {
            public uint Attributes;
            public System.Runtime.InteropServices.ComTypes.FILETIME CreationTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastAccessTime;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWriteTime;
            public uint FileSizeHigh;
            public uint FileSizeLow;
            public uint Reserved0;
            public uint Reserved1;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string FileName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] public string AlternateFileName;
        }

        [DllImport("kernel32.dll", EntryPoint = "FindFirstFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFindHandle FindFirstFileNative(string fileName, out FindData findFileData);

        [DllImport("kernel32.dll", EntryPoint = "FindNextFileW", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FindNextFileNative(SafeFindHandle findHandle, out FindData findFileData);

        [DllImport("kernel32.dll", EntryPoint = "FindClose", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool FindCloseNative(IntPtr findHandle);

        internal static SafeFindHandle FindFirstFile(string pattern, out FindData data) => FindFirstFileNative(pattern, out data);
        internal static bool FindNextFile(SafeFindHandle handle, out FindData data) => FindNextFileNative(handle, out data);

        internal sealed class SafeFindHandle : SafeHandleZeroOrMinusOneIsInvalid
        {
            private SafeFindHandle() : base(ownsHandle: true) { }
            protected override bool ReleaseHandle() => FindCloseNative(handle);
        }
    }
}
