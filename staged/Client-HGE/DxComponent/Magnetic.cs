using System;
using System.Collections.Generic;
using System.Linq;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent.Magnetic;

/// <summary>Win32 RECT represented with the same left/top/right/bottom edges.</summary>
public readonly record struct MagneticRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;

    public MagneticRect Offset(int dx, int dy) => new(Left + dx, Top + dy, Right + dx, Bottom + dy);
}

public readonly record struct MagneticPoint(int X, int Y);

/// <summary>Delegate signature supplied to the Delphi-compatible per-form message hook.</summary>
public delegate bool TSubClass_Proc(nint hwnd, uint message, ref MagneticMessage msg, ref bool handled);

/// <summary>One registered form and its explicit snap parent.</summary>
public sealed class MagneticWindowInfo
{
    internal MagneticWindowInfo(nint handle, nint parentHandle)
    {
        Handle = handle;
        ParentHandle = parentHandle;
    }

    public nint Handle { get; }
    public nint ParentHandle { get; internal set; }
    public bool Glue { get; internal set; }
}

/// <summary>
/// Operations formerly performed by user32. Keeping them behind this contract lets a WinForms
/// adapter supply actual HWND visibility, cursor and deferred-position behavior while tests use
/// a deterministic virtual desktop.
/// </summary>
public interface IMagneticWindowHost
{
    bool IsWindow(nint handle);
    bool IsWindowVisible(nint handle);
    bool IsZoomed(nint handle);
    MagneticRect GetWindowRect(nint handle);
    MagneticRect GetWorkArea();
    MagneticPoint GetCursorPosition();
    void DeferWindowPositions(IReadOnlyList<MagneticWindowPosition> positions);
}

public readonly record struct MagneticWindowPosition(nint Handle, int X, int Y);

/// <summary>The Win32 messages consumed by the legacy magnetic-form handler.</summary>
public static class MagneticMessages
{
    public const uint WmCommand = 0x0111;
    public const uint WmSysCommand = 0x0112;
    public const uint WmWindowPosChanged = 0x0047;
    public const uint WmEnterSizeMove = 0x0231;
    public const uint WmExitSizeMove = 0x0232;
    public const uint WmMoving = 0x0216;
    public const uint WmSizing = 0x0214;

    public const int ScMinimize = 0xF020;
    public const int ScRestore = 0xF120;

    public const int SwpHideWindow = 0x0080;
    public const int SwpShowWindow = 0x0040;

    public const int WmszLeft = 1;
    public const int WmszRight = 2;
    public const int WmszTop = 3;
    public const int WmszTopLeft = 4;
    public const int WmszTopRight = 5;
    public const int WmszBottom = 6;
    public const int WmszBottomLeft = 7;
    public const int WmszBottomRight = 8;
}

/// <summary>
/// Managed translation of the TMagnetic window registry and snapping algorithms in
/// Client-HGE/DxComponent/Magnetic.pas. The HWND/message pump remains host-owned. Rectangle
/// comparisons, strict SnapWidth thresholds, glue ancestry, child dragging and the original
/// last-matching-edge offset behavior are retained.
/// </summary>
public sealed class TMagnetic : IDisposable
{
    public const int DesktopRectIndex = 0;
    public const int DefaultSnapWidth = 10;

    private readonly IMagneticWindowHost _host;
    private readonly List<MagneticWindowInfo> _windows = new();
    private readonly List<MagneticRect> _rectangles = new();
    private MagneticPoint _anchor;
    private MagneticPoint _offset;
    private MagneticPoint _currentCursor;
    private MagneticPoint _lastCursor;
    private bool _disposed;

    public static TMagnetic? MagneticWnd { get; set; }

    public TMagnetic(IMagneticWindowHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        SnapWidth = DefaultSnapWidth;
        MagneticWnd = this;
        // Delphi arrays reserve entry zero for the desktop work area. The parallel window-info
        // entry is a zero handle and is deliberately not a normal registered window.
        _windows.Add(new MagneticWindowInfo(0, 0));
        _rectangles.Add(default);
    }

    public int SnapWidth { get; set; }
    public IReadOnlyList<MagneticWindowInfo> Windows => _windows.Skip(1).ToArray();

    /// <summary>Equivalent to the Delphi Subclass_Proc function pointer.</summary>
    public bool WindowProc(nint hwnd, uint message, ref MagneticMessage msg, out bool handled)
    {
        int result = msg.Result;
        MagneticRect rectangle = msg.Rectangle;
        HandleMessage(hwnd, message, msg.WParam, msg.LParam, msg.Flags, ref rectangle, ref result,
            out handled);
        msg.Rectangle = rectangle;
        msg.Result = result;
        return !_disposed;
    }

    /// <summary>
    /// Processes one hooked message. For WM_SIZING and WM_MOVING, the proposed RECT is passed by
    /// reference and updated in place, matching the Delphi message handler contract.
    /// </summary>
    public bool HandleMessage(nint hwnd, uint message, int wParam, nint lParam, int windowPositionFlags,
        ref MagneticRect rect, ref int result, out bool handled)
    {
        handled = false;
        if (_disposed) return false;

        switch (message)
        {
            case MagneticMessages.WmEnterSizeMove:
                BeginInteractiveMove(hwnd);
                break;
            case MagneticMessages.WmSizing:
                SizeRect(hwnd, ref rect, wParam);
                handled = true;
                result = 1;
                break;
            case MagneticMessages.WmMoving:
                MoveRect(hwnd, ref rect);
                handled = true;
                result = 1;
                break;
            case MagneticMessages.WmExitSizeMove:
                CheckGlueing();
                break;
            case MagneticMessages.WmWindowPosChanged:
                if ((windowPositionFlags & MagneticMessages.SwpShowWindow) != 0 ||
                    (windowPositionFlags & MagneticMessages.SwpHideWindow) != 0)
                    CheckGlueing();
                break;
            case MagneticMessages.WmSysCommand:
                if (wParam == MagneticMessages.ScMinimize || wParam == MagneticMessages.ScRestore)
                    CheckGlueing();
                break;
            case MagneticMessages.WmCommand:
                CheckGlueing();
                break;
        }

        // Delphi's Subclass_Proc returns True for every message whenever MagneticWnd exists,
        // including messages this object's handler does not consume.
        return true;
    }

    public bool AddWindow(nint handle, nint parentHandle, out TSubClass_Proc? callback)
    {
        bool ok = AddWindow(handle, parentHandle);
        callback = ok ? WindowProcDelegate : null;
        return ok;
    }

    /// <summary>Registers a top-level or magnetically-parented window once.</summary>
    public bool AddWindow(nint handle, nint parentHandle)
    {
        ThrowIfDisposed();
        if (_windows.Skip(1).Any(w => w.Handle == handle)) return false;
        if (!_host.IsWindow(handle) || (parentHandle != 0 && !_host.IsWindow(parentHandle))) return false;
        if (parentHandle == handle) parentHandle = 0;

        _windows.Add(new MagneticWindowInfo(handle, parentHandle));
        _rectangles.Add(default);
        CheckGlueing();
        return true;
    }

    /// <summary>Removes a registered window and clears references to it as a snap parent.</summary>
    public bool RemoveWindow(nint handle)
    {
        ThrowIfDisposed();
        int index = FindWindowIndex(handle);
        if (index < 0) return false;

        _windows.RemoveAt(index);
        _rectangles.RemoveAt(index);
        foreach (MagneticWindowInfo window in _windows.Skip(1))
        {
            if (window.ParentHandle == handle) window.ParentHandle = 0;
        }

        CheckGlueing();
        return true;
    }

    public void CheckGlueing()
    {
        ThrowIfDisposed();
        _rectangles[DesktopRectIndex] = _host.GetWorkArea();

        for (int i = 1; i < _windows.Count; i++)
        {
            MagneticWindowInfo info = _windows[i];
            _rectangles[i] = _host.GetWindowRect(info.Handle);
            info.Glue = false;
        }

        // Direct parent connections.
        for (int i = 1; i < _windows.Count; i++)
        {
            MagneticWindowInfo info = _windows[i];
            if (!_host.IsWindowVisible(info.Handle) || info.ParentHandle == 0) continue;
            int parentIndex = FindWindowIndex(info.ParentHandle);
            // Original indexes the parent array result directly and assumes registration. A
            // missing parent is treated as disconnected here instead of dereferencing -1.
            if (parentIndex >= 0)
                info.Glue = WindowsConnected(_rectangles[parentIndex], _rectangles[i]);
        }

        // Repeated propagation attaches siblings at increasingly deep snap levels.
        for (int pass = 1; pass < _windows.Count; pass++)
        {
            for (int i = 1; i < _windows.Count; i++)
            {
                MagneticWindowInfo first = _windows[i];
                if (!_host.IsWindowVisible(first.Handle) || !first.Glue) continue;

                for (int j = 1; j < _windows.Count; j++)
                {
                    MagneticWindowInfo second = _windows[j];
                    if (i == j || !_host.IsWindowVisible(second.Handle)) continue;
                    if (first.ParentHandle == second.ParentHandle && !second.Glue &&
                        WindowsConnected(_rectangles[i], _rectangles[j]))
                        second.Glue = true;
                }
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (ReferenceEquals(MagneticWnd, this)) MagneticWnd = null;
        _windows.Clear();
        _rectangles.Clear();
    }

    private bool WindowProcDelegate(nint hwnd, uint message, ref MagneticMessage msg, ref bool handled)
    {
        int result = msg.Result;
        MagneticRect rectangle = msg.Rectangle;
        bool registered = HandleMessage(hwnd, message, msg.WParam, msg.LParam, msg.Flags,
            ref rectangle, ref result, out handled);
        msg.Rectangle = rectangle;
        msg.Result = result;
        return registered;
    }

    private void BeginInteractiveMove(nint hwnd)
    {
        _rectangles[DesktopRectIndex] = _host.GetWorkArea();
        for (int i = 1; i < _windows.Count; i++)
        {
            MagneticWindowInfo info = _windows[i];
            _rectangles[i] = _host.IsZoomed(info.Handle)
                ? _rectangles[DesktopRectIndex]
                : _host.GetWindowRect(info.Handle);

            if (info.Handle == hwnd)
            {
                _anchor = _host.GetCursorPosition();
                _lastCursor = _anchor;
                _offset = new MagneticPoint(_rectangles[i].Left - _lastCursor.X,
                    _rectangles[i].Top - _lastCursor.Y);
            }
        }
    }

    private void SizeRect(nint handle, ref MagneticRect proposed, int edge)
    {
        MagneticRect original = proposed;
        for (int i = 0; i < _windows.Count; i++)
        {
            MagneticRect other = _rectangles[i];
            if (i != DesktopRectIndex && !_host.IsWindowVisible(_windows[i].Handle)) continue;
            if (_windows[i].Handle == handle) continue;

            if (proposed.Top < other.Bottom + SnapWidth && proposed.Bottom > other.Top - SnapWidth)
            {
                if (edge is MagneticMessages.WmszLeft or MagneticMessages.WmszTopLeft or MagneticMessages.WmszBottomLeft)
                {
                    if (AbsDistance(original.Left, other.Left) < SnapWidth) proposed = proposed with { Left = other.Left };
                    if (AbsDistance(original.Left, other.Right) < SnapWidth) proposed = proposed with { Left = other.Right };
                }
                else if (edge is MagneticMessages.WmszRight or MagneticMessages.WmszTopRight or MagneticMessages.WmszBottomRight)
                {
                    if (AbsDistance(original.Right, other.Left) < SnapWidth) proposed = proposed with { Right = other.Left };
                    if (AbsDistance(original.Right, other.Right) < SnapWidth) proposed = proposed with { Right = other.Right };
                }
            }

            if (proposed.Left < other.Right + SnapWidth && proposed.Right > other.Left - SnapWidth)
            {
                if (edge is MagneticMessages.WmszTop or MagneticMessages.WmszTopLeft or MagneticMessages.WmszTopRight)
                {
                    if (AbsDistance(original.Top, other.Top) < SnapWidth) proposed = proposed with { Top = other.Top };
                    if (AbsDistance(original.Top, other.Bottom) < SnapWidth) proposed = proposed with { Top = other.Bottom };
                }
                else if (edge is MagneticMessages.WmszBottom or MagneticMessages.WmszBottomLeft or MagneticMessages.WmszBottomRight)
                {
                    if (AbsDistance(original.Bottom, other.Top) < SnapWidth) proposed = proposed with { Bottom = other.Top };
                    if (AbsDistance(original.Bottom, other.Bottom) < SnapWidth) proposed = proposed with { Bottom = other.Bottom };
                }
            }
        }
    }

    private void MoveRect(nint handle, ref MagneticRect proposed)
    {
        _currentCursor = _host.GetCursorPosition();
        proposed = proposed.Offset((_currentCursor.X - proposed.Left) + _offset.X, 0);
        proposed = proposed.Offset(0, (_currentCursor.Y - proposed.Top) + _offset.Y);
        int offsetX = 0, offsetY = 0;

        // Snap the dragged parent to desktop/other independent windows first. As in Delphi,
        // the last matching edge wins; this is observable when several windows are nearby.
        for (int i = 0; i < _windows.Count; i++)
        {
            if (i != DesktopRectIndex && !_host.IsWindowVisible(_windows[i].Handle)) continue;
            if (_windows[i].Handle == handle) continue;
            MagneticWindowInfo candidate = _windows[i];
            if (candidate.Glue && candidate.ParentHandle == handle) continue;
            MagneticRect other = _rectangles[i];

            if (proposed.Top < other.Bottom + SnapWidth && proposed.Bottom > other.Top - SnapWidth)
            {
                if (AbsDistance(proposed.Left, other.Left) < SnapWidth) offsetX = other.Left - proposed.Left;
                if (AbsDistance(proposed.Left, other.Right) < SnapWidth) offsetX = other.Right - proposed.Left;
                if (AbsDistance(proposed.Right, other.Left) < SnapWidth) offsetX = other.Left - proposed.Right;
                if (AbsDistance(proposed.Right, other.Right) < SnapWidth) offsetX = other.Right - proposed.Right;
            }

            if (proposed.Left < other.Right + SnapWidth && proposed.Right > other.Left - SnapWidth)
            {
                if (AbsDistance(proposed.Top, other.Top) < SnapWidth) offsetY = other.Top - proposed.Top;
                if (AbsDistance(proposed.Top, other.Bottom) < SnapWidth) offsetY = other.Bottom - proposed.Top;
                if (AbsDistance(proposed.Bottom, other.Top) < SnapWidth) offsetY = other.Top - proposed.Bottom;
                if (AbsDistance(proposed.Bottom, other.Bottom) < SnapWidth) offsetY = other.Bottom - proposed.Bottom;
            }
        }

        // While dragging a snapped child, the parent acts as the current window too; the source
        // snaps parent/child edges using the proposed moving rectangle before applying offsets.
        for (int i = 1; i < _windows.Count; i++)
        {
            MagneticWindowInfo child = _windows[i];
            if (!_host.IsWindowVisible(child.Handle) || !child.Glue || child.ParentHandle != handle) continue;
            MagneticRect childRect = _rectangles[i].Offset(_currentCursor.X - _anchor.X,
                _currentCursor.Y - _anchor.Y);

            for (int j = 0; j < _windows.Count; j++)
            {
                // Delphi calls IsWindowVisible for every inner-loop candidate, including
                // index zero whose HWND is null. Windows returns false for that handle,
                // so attached children are not snapped against the desktop work area here.
                if (i == j || j == DesktopRectIndex || !_host.IsWindowVisible(_windows[j].Handle)) continue;
                MagneticWindowInfo otherInfo = _windows[j];
                if (otherInfo.Glue || otherInfo.Handle == handle) continue;
                MagneticRect other = _rectangles[j];

                if (childRect.Top < other.Bottom + SnapWidth && childRect.Bottom > other.Top - SnapWidth)
                {
                    if (AbsDistance(childRect.Left, other.Left) < SnapWidth) offsetX = other.Left - childRect.Left;
                    if (AbsDistance(childRect.Left, other.Right) < SnapWidth) offsetX = other.Right - childRect.Left;
                    if (AbsDistance(childRect.Right, other.Left) < SnapWidth) offsetX = other.Left - childRect.Right;
                    if (AbsDistance(childRect.Right, other.Right) < SnapWidth) offsetX = other.Right - childRect.Right;
                }
                if (childRect.Left < other.Right + SnapWidth && childRect.Right > other.Left - SnapWidth)
                {
                    if (AbsDistance(childRect.Top, other.Top) < SnapWidth) offsetY = other.Top - childRect.Top;
                    if (AbsDistance(childRect.Top, other.Bottom) < SnapWidth) offsetY = other.Bottom - childRect.Top;
                    if (AbsDistance(childRect.Bottom, other.Top) < SnapWidth) offsetY = other.Top - childRect.Bottom;
                    if (AbsDistance(childRect.Bottom, other.Bottom) < SnapWidth) offsetY = other.Bottom - childRect.Bottom;
                }
            }
        }

        proposed = proposed.Offset(offsetX, offsetY);

        var moves = new List<MagneticWindowPosition>();
        int parentIndex = FindWindowIndex(handle);
        if (parentIndex >= 0)
        {
            for (int i = 1; i < _windows.Count; i++)
            {
                MagneticWindowInfo child = _windows[i];
                if (!_host.IsWindowVisible(child.Handle) || child.ParentHandle != handle || !child.Glue) continue;
                MagneticRect oldChild = _rectangles[i];
                MagneticRect oldParent = _rectangles[parentIndex];
                moves.Add(new MagneticWindowPosition(child.Handle,
                    oldChild.Left - (oldParent.Left - proposed.Left),
                    oldChild.Top - (oldParent.Top - proposed.Top)));
            }
        }

        // The Delphi code always pairs BeginDeferWindowPos with EndDeferWindowPos, even when
        // every registered child is hidden or there are no children to move. Keep that host
        // lifecycle observable for adapters that manage the native HDWP batch.
        _host.DeferWindowPositions(moves);
        _lastCursor = _currentCursor;
    }

    private static bool WindowsConnected(MagneticRect a, MagneticRect b)
    {
        int unionLeft = Math.Min(a.Left, b.Left), unionTop = Math.Min(a.Top, b.Top);
        int unionRight = Math.Max(a.Right, b.Right), unionBottom = Math.Max(a.Bottom, b.Bottom);
        if (unionRight - unionLeft > a.Width + b.Width || unionBottom - unionTop > a.Height + b.Height)
            return false;
        return a.Left == b.Left || a.Left == b.Right || a.Right == b.Left || a.Right == b.Right ||
               a.Top == b.Top || a.Top == b.Bottom || a.Bottom == b.Top || a.Bottom == b.Bottom;
    }

    private int FindWindowIndex(nint handle)
    {
        for (int i = 1; i < _windows.Count; i++)
            if (_windows[i].Handle == handle) return i;
        return -1;
    }

    private static int AbsDistance(int a, int b) => Math.Abs(a - b);

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(TMagnetic));
    }
}

/// <summary>Managed copy of the per-message fields used by the old hook callback.</summary>
public struct MagneticMessage
{
    public int WParam { get; set; }
    public nint LParam { get; set; }
    public int Flags { get; set; }
    public int Result { get; set; }
    public MagneticRect Rectangle { get; set; }
}
