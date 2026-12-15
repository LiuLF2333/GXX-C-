namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>A Delphi TComponent that can be inspected by the object dialog.</summary>
public interface IInspectableComponent
{
    string ClassName { get; }
    string Name { get; }
}

/// <summary>The tree node stored in TDxControl.Data by the designer.</summary>
public interface IObjectTreeNode
{
    string Text { get; set; }
}

/// <summary>Extra TDxControl members used when the inspector's Name property changes.</summary>
public interface IDxControlInspectable : IInspectableComponent
{
    IObjectTreeNode? DataNode { get; }
}

public interface IInspectorPropertyData
{
    string Name { get; }
    object? Instance { get; }
}

/// <summary>
/// UI and magnetic-window integration for TObjectsDlg. The Delphi form and JVCL inspector
/// remain host-owned; this contract preserves the events and ordering used by Objects.pas.
/// </summary>
public interface IObjectsDialogHost
{
    ObjectMagneticProcedure? CurrentMagneticProcedure { get; }
    bool HasMagneticWindow { get; }
    bool TryAddMagneticWindow(nint dialogHandle, nint parentHandle, out ObjectMagneticProcedure? procedure);
    void InspectorClear();
    void InspectorAdd(IInspectableComponent component, string displayName);
    void CallInheritedWindowProc(ref ObjectWindowMessage message);
    bool InvokeMagneticProcedure(nint handle, ref ObjectWindowMessage message, out bool handled);
}

public delegate bool ObjectMagneticProcedure(nint handle, ref ObjectWindowMessage message, out bool handled);

public struct ObjectWindowMessage
{
    public ObjectWindowMessage(uint message, nint wParam = 0, nint lParam = 0, nint result = 0)
    {
        Message = message;
        WParam = wParam;
        LParam = lParam;
        Result = result;
    }

    public uint Message;
    public nint WParam;
    public nint LParam;
    public nint Result;
}

public static class ObjectWindowMessages
{
    public const uint WmCommand = 0x0111;
    public const uint WmSysCommand = 0x0112;
    public const uint WmWindowPosChanged = 0x0047;
    public const uint WmEnterSizeMove = 0x0231;
    public const uint WmExitSizeMove = 0x0232;
    public const uint WmMoving = 0x0216;
    public const uint WmSizing = 0x0214;
}

/// <summary>
/// Managed port of the active TObjectsDlg behavior. It tracks the selected component, forwards
/// magnetic window messages in Delphi's before/after order and updates the designer tree when a
/// TDxControl's Name property is edited. This unit contains no drawing or hit-testing code.
/// </summary>
public sealed class TObjectsDlg
{
    private static IInspectableComponent? _selectedComponent;
    private readonly IObjectsDialogHost _host;
    private readonly nint _dialogHandle;
    private readonly nint _mainFormHandle;
    private ObjectMagneticProcedure? _magneticProcedure;
    private bool _magneticAddWindow;

    public TObjectsDlg(IObjectsDialogHost host, nint dialogHandle, nint mainFormHandle)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _dialogHandle = dialogHandle;
        _mainFormHandle = mainFormHandle;
    }

    public static IInspectableComponent? SelectedComponent => _selectedComponent;

    public void AddComponent(IInspectableComponent? component)
    {
        if (component is null || ReferenceEquals(_selectedComponent, component))
            return;
        _selectedComponent = component;
        _host.InspectorClear();
        _host.InspectorAdd(component, component.ClassName + "::" + component.Name);
    }

    public void InspectorDataValueChanged(IInspectorPropertyData? data)
    {
        if (data is null || !string.Equals(data.Name, "Name", StringComparison.Ordinal) ||
            data.Instance is not IDxControlInspectable dxControl || dxControl.DataNode is null)
            return;

        // The VCL Name setter has already changed the component's name when this event arrives.
        dxControl.DataNode.Text = dxControl.Name;
    }

    public void FormCreate()
    {
        _magneticAddWindow = false;
        _magneticProcedure = _host.CurrentMagneticProcedure;
        if (_magneticProcedure is null && _host.HasMagneticWindow && !_magneticAddWindow)
        {
            _magneticAddWindow = true;
            _host.TryAddMagneticWindow(_dialogHandle, _mainFormHandle, out _magneticProcedure);
        }
    }

    // The Delphi FormDestroy handler is empty: it does not unregister the magnetic window.
    public void FormDestroy() { }

    public void WndProc(ref ObjectWindowMessage message)
    {
        if (_magneticProcedure is null)
        {
            _host.CallInheritedWindowProc(ref message);
            return;
        }

        if (IsAfterInherited(message.Message))
        {
            _host.CallInheritedWindowProc(ref message);
            _magneticProcedure(_dialogHandle, ref message, out _);
            return;
        }

        if (IsBeforeInherited(message.Message))
        {
            _magneticProcedure(_dialogHandle, ref message, out bool handled);
            if (!handled)
                _host.CallInheritedWindowProc(ref message);
            return;
        }

        _host.CallInheritedWindowProc(ref message);
    }

    private static bool IsAfterInherited(uint message) => message is
        ObjectWindowMessages.WmSysCommand or ObjectWindowMessages.WmEnterSizeMove or
        ObjectWindowMessages.WmExitSizeMove or ObjectWindowMessages.WmWindowPosChanged or
        ObjectWindowMessages.WmCommand;

    private static bool IsBeforeInherited(uint message) => message is
        ObjectWindowMessages.WmMoving or ObjectWindowMessages.WmSizing;
}

/// <summary>
/// Optional translation of TShowComponent. Objects.pas currently comments out construction and
/// use of this worker, but its queue behavior is retained for hosts that explicitly enable it:
/// every 100 ms it takes only the newest queued component and discards earlier entries.
/// </summary>
public sealed class TShowComponent : IDisposable
{
    private readonly object _gate = new();
    private readonly List<IInspectableComponent> _pending = new();
    private readonly Action<IInspectableComponent> _update;
    private readonly Func<uint> _tickCount;
    private readonly CancellationTokenSource _stop = new();
    private readonly Task? _worker;
    private uint _addComponentTick;
    private bool _disposed;

    public TShowComponent(Action<IInspectableComponent> update, Func<uint>? tickCount = null, bool startWorker = false)
    {
        _update = update ?? throw new ArgumentNullException(nameof(update));
        _tickCount = tickCount ?? (() => unchecked((uint)Environment.TickCount));
        _addComponentTick = _tickCount();
        if (startWorker)
            _worker = Task.Run(ExecuteAsync);
    }

    public void AddComponent(IInspectableComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        ObjectDisposedException.ThrowIf(_disposed, this);
        lock (_gate)
            _pending.Add(component);
    }

    /// <summary>Runs one source-equivalent poll, useful to a UI timer and deterministic tests.</summary>
    public bool UpdateIfDue(uint now)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (unchecked(now - _addComponentTick) <= 100)
            return false;

        _addComponentTick = now;
        IInspectableComponent? latest = null;
        lock (_gate)
        {
            if (_pending.Count != 0)
            {
                latest = _pending[^1];
                _pending.Clear();
            }
        }

        if (latest is null)
            return false;
        _update(latest);
        return true;
    }

    private async Task ExecuteAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            UpdateIfDue(_tickCount());
            try { await Task.Delay(1, _stop.Token).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _stop.Cancel();
        try { _worker?.GetAwaiter().GetResult(); }
        catch (OperationCanceledException) { }
        lock (_gate) _pending.Clear();
        _stop.Dispose();
    }
}
