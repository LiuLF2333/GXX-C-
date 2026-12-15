using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>Equivalent to Delphi's WM_DROPFILES notification.</summary>
public static class ShellDropConstants
{
    public const uint WM_DROPFILES = 0x0233;
    public const int FCP_FILEOPEN = 10000000;

    // The Delphi source queried each path with MaxByte (255), although it allocated
    // MAX_PATH characters. Keep the observable per-file query limit.
    public const uint LegacyPathBufferCharacters = 255;
}

public readonly record struct ShellWindowMessage(uint Message, nuint WParam, nint LParam);

/// <summary>
/// Subclasses the owner window. Returning null from the callback forwards a message
/// to the original window procedure; a value consumes it and becomes the result.
/// </summary>
public interface IShellDropWindowHost
{
    bool IsWinControl(object owner);
    IntPtr GetHandle(object owner);
    void AcceptFiles(IntPtr windowHandle, bool accept);
    IDisposable InstallWindowProcedure(IntPtr windowHandle, Func<ShellWindowMessage, nint?> callback);
}

/// <summary>Owns the Shell HDROP query and release calls for one WM_DROPFILES message.</summary>
public interface IShellDragDropApi
{
    uint QueryFileCount(IntPtr dropHandle);
    string QueryFileName(IntPtr dropHandle, uint fileIndex, uint bufferCharacters);
    void FinishDrop(IntPtr dropHandle);
}

/// <summary>
/// Managed port of the Common/DragFromShell Delphi component. Each HDROP passed to
/// WM_DROPFILES remains owned by the Shell until FinishDrop; the component releases it
/// exactly once even when a subscriber throws.
/// </summary>
public sealed class TDragFromShell : IDisposable
{
    private readonly object _owner;
    private readonly IntPtr _ownerHandle;
    private readonly IShellDropWindowHost _windowHost;
    private readonly IShellDragDropApi _shell;
    private IDisposable? _windowProcedure;
    private bool _disposed;

    public TDragFromShell(object owner, IShellDropWindowHost windowHost, IShellDragDropApi shell)
    {
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        _windowHost = windowHost ?? throw new ArgumentNullException(nameof(windowHost));
        _shell = shell ?? throw new ArgumentNullException(nameof(shell));

        if (!_windowHost.IsWinControl(owner))
            throw new InvalidOperationException("The DragFromShell's Owner must be a TWinControl");

        _ownerHandle = _windowHost.GetHandle(owner);
        if (_ownerHandle == IntPtr.Zero)
            throw new InvalidOperationException("The owner control does not have a window handle.");

        _windowHost.AcceptFiles(_ownerHandle, accept: true);
        try
        {
            _windowProcedure = _windowHost.InstallWindowProcedure(_ownerHandle, HandleWindowMessage)
                ?? throw new InvalidOperationException("The window host returned no subclass lease.");
        }
        catch
        {
            _windowHost.AcceptFiles(_ownerHandle, accept: false);
            throw;
        }
    }

    public event EventHandler<ShellFileDropEventArgs>? OnShellDragDrop;

    /// <summary>Returns null for ordinary messages so the host forwards them unchanged.</summary>
    public nint? HandleWindowMessage(ShellWindowMessage message)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (message.Message != ShellDropConstants.WM_DROPFILES)
            return null;

        var dropHandle = unchecked((IntPtr)(long)message.WParam);
        try
        {
            uint count = _shell.QueryFileCount(dropHandle);
            for (uint index = 0; index < count; index++)
            {
                string fileName = _shell.QueryFileName(
                    dropHandle, index, ShellDropConstants.LegacyPathBufferCharacters);
                OnShellDragDrop?.Invoke(this, new ShellFileDropEventArgs(fileName));
            }
        }
        finally
        {
            _shell.FinishDrop(dropHandle);
        }

        // Delphi consumes WM_DROPFILES instead of chaining the prior procedure.
        return 0;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        try
        {
            _windowHost.AcceptFiles(_ownerHandle, accept: false);
        }
        finally
        {
            _windowProcedure?.Dispose();
            _windowProcedure = null;
            GC.SuppressFinalize(this);
        }
    }
}

public sealed class ShellFileDropEventArgs(string fileName) : EventArgs
{
    public string FileName { get; } = fileName ?? throw new ArgumentNullException(nameof(fileName));
}

/// <summary>Win32 implementation of the native HDROP query/ownership operations.</summary>
public sealed class Win32ShellDragDropApi : IShellDragDropApi
{
    public uint QueryFileCount(IntPtr dropHandle) => DragQueryFileW(dropHandle, uint.MaxValue, null, 0);

    public string QueryFileName(IntPtr dropHandle, uint fileIndex, uint bufferCharacters)
    {
        if (bufferCharacters == 0 || bufferCharacters > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(bufferCharacters));
        var buffer = new StringBuilder(checked((int)bufferCharacters));
        _ = DragQueryFileW(dropHandle, fileIndex, buffer, bufferCharacters);
        return buffer.ToString();
    }

    public void FinishDrop(IntPtr dropHandle) => DragFinish(dropHandle);

    [DllImport("shell32.dll", EntryPoint = "DragQueryFileW", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern uint DragQueryFileW(IntPtr dropHandle, uint fileIndex, [Out] StringBuilder? fileName, uint characters);

    [DllImport("shell32.dll", EntryPoint = "DragFinish", ExactSpelling = true)]
    private static extern void DragFinish(IntPtr dropHandle);
}

/// <summary>WinForms window subclass adapter that restores the previous procedure on dispose.</summary>
public sealed class WinFormsShellDropWindowHost : IShellDropWindowHost
{
    public bool IsWinControl(object owner) => owner is Control;

    public IntPtr GetHandle(object owner)
    {
        if (owner is not Control control)
            throw new ArgumentException("Owner must be a WinForms Control.", nameof(owner));
        return control.Handle;
    }

    public void AcceptFiles(IntPtr windowHandle, bool accept) => DragAcceptFiles(windowHandle, accept);

    public IDisposable InstallWindowProcedure(IntPtr windowHandle, Func<ShellWindowMessage, nint?> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var subclass = new DropWindow(callback);
        subclass.AssignHandle(windowHandle);
        return subclass;
    }

    private sealed class DropWindow(Func<ShellWindowMessage, nint?> callback) : NativeWindow, IDisposable
    {
        protected override void WndProc(ref Message message)
        {
            var result = callback(new ShellWindowMessage(
                unchecked((uint)message.Msg), unchecked((nuint)message.WParam), message.LParam));
            if (result.HasValue)
            {
                message.Result = result.Value;
                return;
            }
            base.WndProc(ref message);
        }

        public void Dispose() => ReleaseHandle();
    }

    [DllImport("shell32.dll", EntryPoint = "DragAcceptFiles", ExactSpelling = true)]
    private static extern void DragAcceptFiles(IntPtr windowHandle, [MarshalAs(UnmanagedType.Bool)] bool accept);
}
