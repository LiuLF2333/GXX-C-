using System.ComponentModel;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>Managed counterpart to CheckPrevious.pas's packed shared record.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct InstanceInfo
{
    public nint PreviousHandle;
    public int RunCounter;
}

/// <summary>
/// Handle for a named shared memory mapping. Implementations must preserve the
/// native record layout and provide visibility to all processes with this name.
/// </summary>
public interface IInstanceMapping : IDisposable
{
    InstanceInfo Read();
    void Write(InstanceInfo info);
}

/// <summary>Platform boundary makes the single-instance policy deterministic in tests.</summary>
public interface IInstanceMappingPlatform
{
    IInstanceMapping CreateOrOpen(string name, int byteLength, out bool alreadyExists);
    IInstanceMapping? Open(string name, int byteLength);
    bool IsIconic(nint windowHandle);
    void Restore(nint windowHandle);
    void SetForeground(nint windowHandle);
}

/// <summary>
/// Port of CheckPrevious.pas. Returns false when this process should continue;
/// returns true when the prior instance should be restored/focused. A guard is
/// for one application lifecycle and should be disposed at shutdown.
/// </summary>
public sealed class CheckPrevious : IDisposable
{
    private const int InstanceInfoSizeX86 = 8;
    private const int InstanceInfoSizeX64 = 12;
    private readonly IInstanceMappingPlatform _platform;
    private readonly object _lifecycleLock = new();
    private IInstanceMapping? _mapping;
    private string? _mappingName;
    private bool _removeMe = true;
    private bool _initialized;
    private bool _disposed;

    public CheckPrevious(IInstanceMappingPlatform? platform = null) =>
        _platform = platform ?? new Win32InstanceMappingPlatform();

    public string? MappingName { get { lock (_lifecycleLock) return _mappingName; } }

    public bool RestoreIfRunning(nint appHandle, int maxInstances = 1, string? applicationPath = null)
    {
        lock (_lifecycleLock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_initialized) throw new InvalidOperationException("RestoreIfRunning may only be called once per guard instance.");
            _initialized = true;

            string path = applicationPath ?? Environment.ProcessPath ?? AppContext.BaseDirectory;
            string name = path.Replace("\\", string.Empty, StringComparison.Ordinal);
            _mappingName = name;
            int byteLength = IntPtr.Size == 8 ? InstanceInfoSizeX64 : InstanceInfoSizeX86;

            // Delphi calls CreateFileMapping first to detect ERROR_ALREADY_EXISTS.
            IInstanceMapping created = _platform.CreateOrOpen(name, byteLength, out bool alreadyExists);
            if (!alreadyExists)
            {
                _mapping = created;
                _mapping.Write(new InstanceInfo { PreviousHandle = appHandle, RunCounter = 1 });
                return false;
            }

            // The Delphi existing-instance branch replaces the create handle with
            // OpenFileMapping. Close the temporary handle rather than leak it.
            created.Dispose();

            IInstanceMapping? mapping = _platform.Open(name, byteLength);
            if (mapping is null) return true; // Delphi leaves Result=True if OpenFileMapping fails.
            _mapping = mapping;
            InstanceInfo info = mapping.Read();
            if (info.RunCounter >= maxInstances)
            {
                _removeMe = false;
                if (_platform.IsIconic(info.PreviousHandle)) _platform.Restore(info.PreviousHandle);
                _platform.SetForeground(info.PreviousHandle);
                return true;
            }

            info.PreviousHandle = appHandle;
            info.RunCounter = unchecked(info.RunCounter + 1);
            mapping.Write(info);
            return false;
        }
    }

    /// <summary>
    /// The Delphi CloseFileMap implementation is commented out; it intentionally
    /// leaves mapping cleanup to unit finalization/process teardown.
    /// </summary>
    public void CloseFileMap() { }

    /// <summary>Matches the unit finalization: decrement one admitted instance.</summary>
    public void Dispose()
    {
        lock (_lifecycleLock)
        {
            if (_disposed) return;
            _disposed = true;
            if (_removeMe && _initialized && _mappingName is not null)
            {
                using IInstanceMapping? mapping = _platform.Open(_mappingName,
                    IntPtr.Size == 8 ? InstanceInfoSizeX64 : InstanceInfoSizeX86);
                if (mapping is null) throw new Win32Exception(Marshal.GetLastWin32Error(), "Unable to reopen the shared instance mapping during shutdown.");
                InstanceInfo info = mapping.Read();
                info.RunCounter = unchecked(info.RunCounter - 1);
                mapping.Write(info);
            }
            _mapping?.Dispose();
            _mapping = null;
        }
        GC.SuppressFinalize(this);
    }
}

/// <summary>Windows named paging-file mapping and foreground-window operations.</summary>
public sealed class Win32InstanceMappingPlatform : IInstanceMappingPlatform
{
    private const uint PageReadWrite = 0x04;
    private const uint FileMapAllAccess = 0x000F001F;
    private static readonly nint InvalidHandleValue = new(-1);

    public IInstanceMapping CreateOrOpen(string name, int byteLength, out bool alreadyExists)
    {
        EnsureWindows();
        nint handle = Native.CreateFileMappingW(InvalidHandleValue, 0, PageReadWrite, 0, checked((uint)byteLength), name);
        if (handle == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
        alreadyExists = Marshal.GetLastWin32Error() == Native.ErrorAlreadyExists;
        try { return new Win32Mapping(handle, byteLength); }
        catch { Native.CloseHandle(handle); throw; }
    }

    public IInstanceMapping? Open(string name, int byteLength)
    {
        EnsureWindows();
        nint handle = Native.OpenFileMappingW(FileMapAllAccess, false, name);
        if (handle == 0) return null;
        try { return new Win32Mapping(handle, byteLength); }
        catch { Native.CloseHandle(handle); throw; }
    }

    public bool IsIconic(nint windowHandle) { EnsureWindows(); return Native.IsIconic(windowHandle); }
    public void Restore(nint windowHandle) { EnsureWindows(); Native.ShowWindow(windowHandle, 9); }
    public void SetForeground(nint windowHandle) { EnsureWindows(); Native.SetForegroundWindow(windowHandle); }

    private static void EnsureWindows()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("CheckPrevious named mappings and window activation require Windows.");
    }

    private sealed class Win32Mapping : IInstanceMapping
    {
        private nint _handle;
        private nint _view;
        private readonly int _size;

        public Win32Mapping(nint handle, int size)
        {
            _handle = handle;
            _size = size;
            _view = Native.MapViewOfFile(handle, FileMapAllAccess, 0, 0, (nuint)size);
            if (_view == 0) throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        public InstanceInfo Read()
        {
            if (_view == 0) throw new ObjectDisposedException(nameof(Win32Mapping));
            return Marshal.PtrToStructure<InstanceInfo>(_view);
        }

        public void Write(InstanceInfo info)
        {
            if (_view == 0) throw new ObjectDisposedException(nameof(Win32Mapping));
            Marshal.StructureToPtr(info, _view, false);
        }

        public void Dispose()
        {
            if (_view != 0) { Native.UnmapViewOfFile(_view); _view = 0; }
            if (_handle != 0) { Native.CloseHandle(_handle); _handle = 0; }
        }
    }

    private static class Native
    {
        internal const int ErrorAlreadyExists = 183;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern nint CreateFileMappingW(nint file, nint attributes, uint protect, uint maximumSizeHigh, uint maximumSizeLow, string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern nint OpenFileMappingW(uint desiredAccess, [MarshalAs(UnmanagedType.Bool)] bool inheritHandle, string name);
        [DllImport("kernel32.dll", SetLastError = true)]
        internal static extern nint MapViewOfFile(nint mapping, uint desiredAccess, uint offsetHigh, uint offsetLow, nuint bytesToMap);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool UnmapViewOfFile(nint address);
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CloseHandle(nint handle);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsIconic(nint windowHandle);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool ShowWindow(nint windowHandle, int command);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetForegroundWindow(nint windowHandle);
    }
}
