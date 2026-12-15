using System.Buffers.Binary;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var window = new FakeWindowHost();
var shell = new FakeShellApi(
    ["C:\\one.txt", "D:\\two.txt"]);
var owner = new object();
using (var drop = new TDragFromShell(owner, window, shell))
{
    var seen = new List<string>();
    drop.OnShellDragDrop += (_, args) => seen.Add(args.FileName);
    Check(window.Accepted && window.Handle == new IntPtr(42), "owner registered for shell drops");

    var ordinaryResult = drop.HandleWindowMessage(new ShellWindowMessage(0x0010, 0, 0));
    Check(ordinaryResult is null, "non-drop message is forwarded to prior WndProc");
    var consumed = drop.HandleWindowMessage(new ShellWindowMessage(
        ShellDropConstants.WM_DROPFILES, 0x1234, 0));
    Check(consumed == 0, "WM_DROPFILES consumed");
    Check(seen.SequenceEqual(shell.Paths), "each path delivered in native order");
    Check(shell.Queries.SequenceEqual(new uint[] { 0, 1 }), "per-path query indexes");
    Check(shell.BufferRequests.All(size => size == 255), "legacy MaxByte path limit retained");
    Check(shell.FinishedHandles.SequenceEqual(new[] { new IntPtr(0x1234) }), "HDROP released once");
}
Check(!window.Accepted && window.Restored, "drop acceptance disabled and previous WndProc restored");

var throwingWindow = new FakeWindowHost();
var throwingShell = new FakeShellApi(["C:\\boom.txt"]);
using (var drop = new TDragFromShell(new object(), throwingWindow, throwingShell))
{
    drop.OnShellDragDrop += (_, _) => throw new ApplicationException("subscriber failure");
    try
    {
        drop.HandleWindowMessage(new ShellWindowMessage(ShellDropConstants.WM_DROPFILES, 77, 0));
        throw new InvalidOperationException("subscriber exception should propagate");
    }
    catch (ApplicationException) { }
    Check(throwingShell.FinishedHandles.SequenceEqual(new[] { new IntPtr(77) }), "HDROP freed on callback exception");
}

var invalidOwnerRejected = false;
try { _ = new TDragFromShell(new object(), new FakeWindowHost { ValidOwner = false }, new FakeShellApi([])); }
catch (InvalidOperationException) { invalidOwnerRejected = true; }
Check(invalidOwnerRejected, "non-window-control owner rejected");

if (OperatingSystem.IsWindows())
{
    var native = new Win32ShellDragDropApi();
    var hdrop = BuildUnicodeDropHandle(["C:\\中文\\one.txt", "D:\\two.txt"]);
    bool finished = false;
    try
    {
        Check(native.QueryFileCount(hdrop) == 2, "native DROPFILES count decoded");
        Check(native.QueryFileName(hdrop, 0, 255) == "C:\\中文\\one.txt", "native Unicode path decoded");
        Check(native.QueryFileName(hdrop, 1, 255) == "D:\\two.txt", "native second path decoded");
        native.FinishDrop(hdrop);
        finished = true;
    }
    finally
    {
        if (!finished) GlobalFree(hdrop);
    }
}

Console.WriteLine("DragFromShell checks passed.");

static IntPtr BuildUnicodeDropHandle(IReadOnlyList<string> paths)
{
    byte[] names = System.Text.Encoding.Unicode.GetBytes(string.Join('\0', paths) + "\0\0");
    byte[] bytes = new byte[20 + names.Length]; // DROPFILES header, followed by UTF-16 paths.
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0, 4), 20); // pFiles
    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16, 4), 1); // fWide
    names.CopyTo(bytes, 20);

    IntPtr handle = GlobalAlloc(0x0042, (nuint)bytes.Length); // GMEM_MOVEABLE | GMEM_ZEROINIT
    if (handle == IntPtr.Zero) throw new InvalidOperationException("GlobalAlloc failed.");
    IntPtr data = GlobalLock(handle);
    if (data == IntPtr.Zero)
    {
        GlobalFree(handle);
        throw new InvalidOperationException("GlobalLock failed.");
    }
    try { Marshal.Copy(bytes, 0, data, bytes.Length); }
    finally { GlobalUnlock(handle); }
    return handle;
}

[DllImport("kernel32.dll", SetLastError = true)]
static extern IntPtr GlobalAlloc(uint flags, nuint bytes);
[DllImport("kernel32.dll", SetLastError = true)]
static extern IntPtr GlobalLock(IntPtr handle);
[DllImport("kernel32.dll", SetLastError = true)]
static extern bool GlobalUnlock(IntPtr handle);
[DllImport("kernel32.dll", SetLastError = true)]
static extern IntPtr GlobalFree(IntPtr handle);

sealed class FakeWindowHost : IShellDropWindowHost
{
    public bool ValidOwner { get; init; } = true;
    public bool Accepted { get; private set; }
    public bool Restored { get; private set; }
    public IntPtr Handle { get; private set; }
    public bool IsWinControl(object owner) => ValidOwner;
    public IntPtr GetHandle(object owner) => Handle = new IntPtr(42);
    public void AcceptFiles(IntPtr windowHandle, bool accept) => Accepted = accept;
    public IDisposable InstallWindowProcedure(IntPtr windowHandle, Func<ShellWindowMessage, nint?> callback)
    {
        Handle = windowHandle;
        return new RestoreToken(() => Restored = true);
    }

    private sealed class RestoreToken(Action release) : IDisposable
    {
        private Action? _release = release;
        public void Dispose() => Interlocked.Exchange(ref _release, null)?.Invoke();
    }
}

sealed class FakeShellApi(IReadOnlyList<string> paths) : IShellDragDropApi
{
    public IReadOnlyList<string> Paths { get; } = paths;
    public List<uint> Queries { get; } = [];
    public List<uint> BufferRequests { get; } = [];
    public List<IntPtr> FinishedHandles { get; } = [];
    public uint QueryFileCount(IntPtr dropHandle) => checked((uint)Paths.Count);
    public string QueryFileName(IntPtr dropHandle, uint fileIndex, uint bufferCharacters)
    {
        Queries.Add(fileIndex);
        BufferRequests.Add(bufferCharacters);
        return Paths[checked((int)fileIndex)];
    }
    public void FinishDrop(IntPtr dropHandle) => FinishedHandles.Add(dropHandle);
}
