// Staged C# port of GameOfGeeM2/M2Engine/PluginManager.pas.
//
// Native plugins use the Delphi PluginInterface ABI.  In particular TAppFuncDef
// is a very large, compiler-layout-dependent record with hundreds of function
// pointers.  The host must provide that exact record and its callback thunks
// through IPluginRuntime.CreateAppFunctionTable; this code deliberately does
// not guess the Delphi record layout or pretend that an arbitrary DLL is a .NET
// assembly.  Native plugins must also match process architecture and calling
// convention.  The legacy source's memory-loaded embedded plugins are provided
// by the host adapter because MemoryModuleEx is Delphi-specific.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

public interface IPluginAppFunctionTable : IDisposable
{
    /// <summary>Pointer to the exact native PluginInterface.TAppFuncDef.</summary>
    nint Pointer { get; }
    int Size { get; }
    uint Crc { get; }
}

public interface IPluginRuntime
{
    string PluginDirectory { get; }
    Encoding LegacyEncoding { get; }
    void Log(string message, bool showDialog = true);

    /// <summary>
    /// Creates the native callback table matching this Delphi build. The returned
    /// table owns all callback thunks and memory until it is disposed.
    /// </summary>
    bool CreateAppFunctionTable(Plugin plugin, int featureFlag,
        out IPluginAppFunctionTable? table, out string error);

    /// <summary>Loads the optional resource-backed plugins through MemoryModuleEx.</summary>
    void LoadEmbeddedInternalPlugins(PluginManager manager, string settingsFile);
}

/// <summary>
/// Native-library boundary used by file-backed plugins. The default uses
/// NativeLibrary; an adapter can supply MemoryModuleEx for embedded DLLs and
/// tests can exercise Init/export/unload sequencing without native fixtures.
/// </summary>
public interface IPluginNativeLibrary
{
    nint Load(string path);
    bool TryGetExport(nint module, string name, out nint address);
    void Free(nint module);
}

public sealed class NativePluginLibrary : IPluginNativeLibrary
{
    public nint Load(string path) => NativeLibrary.Load(path);
    public bool TryGetExport(nint module, string name, out nint address) => NativeLibrary.TryGetExport(module, name, out address);
    public void Free(nint module) => NativeLibrary.Free(module);
}

/// <summary>Optional bridge for VCL menus created by a native plugin.</summary>
public interface IPluginMenuRuntime
{
    void RemovePluginMenus(Plugin plugin);
}

/// <summary>
/// A managed plugin supplied by the C# host.  This is deliberately a separate
/// path from <see cref="IPluginRuntime.CreateAppFunctionTable"/>: managed
/// plugins receive managed hook delegates and never receive a pointer to a
/// guessed Delphi <c>TAppFuncDef</c>.  The host owns assembly loading and may
/// use the plugin's <see cref="IDisposable.Dispose"/> implementation to unload
/// its managed resources.
/// </summary>
public interface IManagedPlugin : IDisposable
{
    string Name { get; }
    string Description { get; }
    PluginHookSet Hooks { get; }
}

public sealed class PluginMenuItem
{
    public PluginMenuItem(string caption, Action? onClick = null)
    {
        Caption = caption;
        OnClick = onClick;
    }
    public string Caption { get; set; }
    public Action? OnClick { get; }
    public PluginMenuItem? Parent { get; internal set; }
    public List<PluginMenuItem> Items { get; } = new();
}

/// <summary>
/// Managed view of the exported native hook addresses. The native runtime fills
/// this from GetProcAddress/MemoryGetProcAddress after the DLL has been loaded.
/// </summary>
public sealed class PluginHookSet
{
    public PluginAbi.GetIpLocal? HookGetIPLocal { get; init; }
    public PluginAbi.EngineSignal? HookEngineReadyToStart { get; init; }
    public PluginAbi.EngineSignal? HookEngineStartComplete { get; init; }
    public PluginAbi.EngineReload? HookEngineReloadComplete { get; init; }
    public PluginAbi.LoadFile? HookLoadScriptFile { get; init; }
    public PluginAbi.LoadFile? HookCloneCommonFile { get; init; }
    public PluginAbi.ChangeFile? HookChangeCommonFile { get; init; }
    public PluginAbi.TransformBuffer? HookDecryptScriptFile { get; init; }
    public PluginAbi.TransformBuffer? HookDecryptScriptLine { get; init; }
    public PluginAbi.LoadCommand? HookNpcLoadConditionCmd { get; init; }
    public PluginAbi.ProcessScript? HookNpcConditionProcess { get; init; }
    public PluginAbi.LoadCommand? HookNpcLoadActionCmd { get; init; }
    public PluginAbi.ProcessAction? HookNpcActionProcess { get; init; }
    public PluginAbi.UserSelect? HookUserSelect { get; init; }
    public PluginAbi.UserCommand? HookUserCommand { get; init; }
    public PluginAbi.GetVariableText? HookGetVariableText { get; init; }
    public PluginAbi.ObjectAction? HookBaseObjectCreate { get; init; }
    public PluginAbi.ObjectAction? HookBaseObjectRecalAbilBegin { get; init; }
    public PluginAbi.ObjectAction? HookBaseObjectRecalAbilEnd { get; init; }
    public PluginAbi.ObjectAction? HookBaseObjectRun { get; init; }
    public PluginAbi.ObjectProcessMessage? HookBaseObjectProcessMsg { get; init; }
    public PluginAbi.ObjectStruck? HookBaseObjectStruck { get; init; }
    public PluginAbi.ObjectMagicStruck? HookBaseObjectMagicStruck { get; init; }
    public PluginAbi.ObjectAttack? HookBaseObjectAttack { get; init; }
    public PluginAbi.ObjectAttack? HookBaseObjectMagicAttack { get; init; }
    public PluginAbi.ObjectAction? HookBaseObjectDie { get; init; }
    public PluginAbi.ObjectAction? HookBaseObjectMakeGhost { get; init; }
    public PluginAbi.ObjectAction? HookBaseObjectFree { get; init; }
    public PluginAbi.ObjectAction? HookPlayerCreate { get; init; }
    public PluginAbi.ObjectAction? HookPlayerLogin1 { get; init; }
    public PluginAbi.ObjectAction? HookPlayerLogin2 { get; init; }
    public PluginAbi.ObjectAction? HookPlayerLogin3 { get; init; }
    public PluginAbi.ObjectAction? HookPlayerLogin4 { get; init; }
    public PluginAbi.ObjectAction? HookPlayerRun { get; init; }
    public PluginAbi.PlayerViewNewObject? HookPlayerViewRangeNewObject { get; init; }
    public PluginAbi.PlayerProcessMessage? HookPlayerProcessMsgBegin { get; init; }
    public PluginAbi.PlayerProcessMessage? HookPlayerProcessMsgEnd { get; init; }
    public PluginAbi.ObjectAction? HookPlayerFree { get; init; }
    public PluginAbi.DummyRunBegin? HookDummyObjectRunBegin { get; init; }
    public PluginAbi.ObjectAction? HookDummyObjectRunEnd { get; init; }
    public PluginAbi.ObjectAction? HookHeroObjectCreate { get; init; }
    public PluginAbi.ObjectAction? HookHeroObjectFree { get; init; }
}

public sealed class PluginScriptCommandParam
{
    public object? Npc { get; init; }
    public object? PlayObject { get; init; }
    public object? BaseObject { get; init; }
    public int CommandCode { get; init; }
    public string[] RawParameters { get; init; } = new string[10];
    public string[] Parameters { get; init; } = new string[10];
    public int[] NumericParameters { get; init; } = new int[10];
}

/// <summary>
/// Native layout declared by PluginInterface.TScriptCmdParam. String pointers
/// remain valid only for the duration of a plugin callback.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct NativeScriptCommandParam
{
    public nint Npc;
    public nint PlayObject;
    public nint BaseObject;
    public int CommandCode;
    public nint Raw01; public nint Raw02; public nint Raw03; public nint Raw04; public nint Raw05;
    public nint Raw06; public nint Raw07; public nint Raw08; public nint Raw09; public nint Raw10;
    public nint Param01; public int Number01;
    public nint Param02; public int Number02;
    public nint Param03; public int Number03;
    public nint Param04; public int Number04;
    public nint Param05; public int Number05;
    public nint Param06; public int Number06;
    public nint Param07; public int Number07;
    public nint Param08; public int Number08;
    public nint Param09; public int Number09;
    public nint Param10; public int Number10;
}

internal sealed class PinnedScriptCommandParam : IDisposable
{
    private readonly List<nint> _strings = new();
    public nint Pointer { get; }

    public PinnedScriptCommandParam(PluginScriptCommandParam source, Encoding encoding)
    {
        var raw = new nint[10];
        var parsed = new nint[10];
        for (int i = 0; i < 10; i++)
        {
            raw[i] = StringPointer(source.RawParameters.ElementAtOrDefault(i), encoding);
            parsed[i] = StringPointer(source.Parameters.ElementAtOrDefault(i), encoding);
        }

        var native = new NativeScriptCommandParam
        {
            Npc = ObjectPointer(source.Npc),
            PlayObject = ObjectPointer(source.PlayObject),
            BaseObject = ObjectPointer(source.BaseObject),
            CommandCode = source.CommandCode,
            Raw01 = raw[0], Raw02 = raw[1], Raw03 = raw[2], Raw04 = raw[3], Raw05 = raw[4],
            Raw06 = raw[5], Raw07 = raw[6], Raw08 = raw[7], Raw09 = raw[8], Raw10 = raw[9],
            Param01 = parsed[0], Number01 = source.NumericParameters.ElementAtOrDefault(0),
            Param02 = parsed[1], Number02 = source.NumericParameters.ElementAtOrDefault(1),
            Param03 = parsed[2], Number03 = source.NumericParameters.ElementAtOrDefault(2),
            Param04 = parsed[3], Number04 = source.NumericParameters.ElementAtOrDefault(3),
            Param05 = parsed[4], Number05 = source.NumericParameters.ElementAtOrDefault(4),
            Param06 = parsed[5], Number06 = source.NumericParameters.ElementAtOrDefault(5),
            Param07 = parsed[6], Number07 = source.NumericParameters.ElementAtOrDefault(6),
            Param08 = parsed[7], Number08 = source.NumericParameters.ElementAtOrDefault(7),
            Param09 = parsed[8], Number09 = source.NumericParameters.ElementAtOrDefault(8),
            Param10 = parsed[9], Number10 = source.NumericParameters.ElementAtOrDefault(9),
        };
        Pointer = Marshal.AllocHGlobal(Marshal.SizeOf<NativeScriptCommandParam>());
        Marshal.StructureToPtr(native, Pointer, false);
    }

    private nint StringPointer(string? value, Encoding encoding)
    {
        if (string.IsNullOrEmpty(value)) return 0;
        var bytes = encoding.GetBytes(value + "\0");
        var pointer = Marshal.AllocHGlobal(bytes.Length);
        Marshal.Copy(bytes, 0, pointer, bytes.Length);
        _strings.Add(pointer);
        return pointer;
    }

    private static nint ObjectPointer(object? value) => value switch
    {
        null => 0,
        nint pointer => pointer,
        _ => throw new InvalidOperationException("Native plugin object arguments must be supplied as IntPtr handles by the engine adapter."),
    };

    public void Dispose()
    {
        Marshal.FreeHGlobal(Pointer);
        foreach (var pointer in _strings) Marshal.FreeHGlobal(pointer);
        _strings.Clear();
    }
}

public static class PluginAbi
{
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int Init(nint appFunc, uint appFuncCrc, int extParam, nint description, ref uint descriptionLength);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void UnInit();
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int GetIpLocal(nint ipAddress, nint destination, ref uint destinationLength);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void EngineSignal();
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void EngineReload(int reloadType);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int LoadFile(nint fileName, nint memoryStream);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int ChangeFile(nint fileName, byte mode, nint extension);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TransformBuffer(nint source, uint sourceLength, nint destination, ref uint destinationLength);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int LoadCommand(nint command);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int ProcessScript(nint scriptParam);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int ProcessAction(nint scriptParam, ref int sendNpcSay, ref int shouldBreak);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int UserSelect(nint merchant, nint player, nint label, nint message);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int UserCommand(nint player, nint command, nint p1, nint p2, nint p3, nint p4, nint p5, nint p6, nint p7);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int GetVariableText(nint npc, nint player, nint variable, nint value, ref uint valueLength);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void ObjectAction(nint instance);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void ObjectProcessMessage(nint instance, ushort ident, int wParam, nint p1, nint p2, nint p3, nint msgObject, uint deliveryTime, nint message, ref int handled);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void ObjectStruck(nint instance, nint attacker);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void ObjectMagicStruck(nint instance, nint attacker, int magicIndex);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void ObjectAttack(nint instance, nint target, int magicIndex, ref int power);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void PlayerViewNewObject(nint player, nint value, int x, int y);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void PlayerProcessMessage(nint player, ushort ident, int wParam, nint p1, nint p2, nint p3, nint msgObject, uint deliveryTime, nint message, ref int handled);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void DummyRunBegin(nint dummy, ref int handled);
}

public sealed class Plugin : IDisposable
{
    private readonly PluginManager _owner;
    private readonly object _lifecycleSync = new();
    private nint _module;
    private bool _initialized;
    private bool _disposed;
    private bool _initializing;
    private bool _unloadPending;
    private bool _unloading;
    private IPluginAppFunctionTable? _appFunctionTable;
    private PluginAbi.UnInit? _hostUnInit;
    private Action? _releaseModule;
    private IManagedPlugin? _managedPlugin;
    private readonly List<PluginMenuItem> _menuItems = new();

    internal Plugin(PluginManager owner, int baseCode)
    {
        _owner = owner;
        BaseCode = baseCode;
    }

    public string FileName { get; internal set; } = string.Empty;
    public string Description { get; internal set; } = string.Empty;
    public bool IsSystemDefined { get; internal set; }
    public bool IsInitialized => _initialized;
    public int BaseCode { get; }

    public PluginAbi.GetIpLocal? HookGetIPLocal { get; private set; }
    public PluginAbi.EngineSignal? HookEngineReadyToStart { get; private set; }
    public PluginAbi.EngineSignal? HookEngineStartComplete { get; private set; }
    public PluginAbi.EngineReload? HookEngineReloadComplete { get; private set; }
    public PluginAbi.LoadFile? HookLoadScriptFile { get; private set; }
    public PluginAbi.LoadFile? HookCloneCommonFile { get; private set; }
    public PluginAbi.ChangeFile? HookChangeCommonFile { get; private set; }
    public PluginAbi.TransformBuffer? HookDecryptScriptFile { get; private set; }
    public PluginAbi.TransformBuffer? HookDecryptScriptLine { get; private set; }
    public PluginAbi.LoadCommand? HookNpcLoadConditionCmd { get; private set; }
    public PluginAbi.ProcessScript? HookNpcConditionProcess { get; private set; }
    public PluginAbi.LoadCommand? HookNpcLoadActionCmd { get; private set; }
    public PluginAbi.ProcessAction? HookNpcActionProcess { get; private set; }
    public PluginAbi.UserSelect? HookUserSelect { get; private set; }
    public PluginAbi.UserCommand? HookUserCommand { get; private set; }
    public PluginAbi.GetVariableText? HookGetVariableText { get; private set; }
    public PluginAbi.ObjectAction? HookBaseObjectCreate { get; private set; }
    public PluginAbi.ObjectAction? HookBaseObjectRecalAbilBegin { get; private set; }
    public PluginAbi.ObjectAction? HookBaseObjectRecalAbilEnd { get; private set; }
    public PluginAbi.ObjectAction? HookBaseObjectRun { get; private set; }
    public PluginAbi.ObjectProcessMessage? HookBaseObjectProcessMsg { get; private set; }
    public PluginAbi.ObjectStruck? HookBaseObjectStruck { get; private set; }
    public PluginAbi.ObjectMagicStruck? HookBaseObjectMagicStruck { get; private set; }
    public PluginAbi.ObjectAttack? HookBaseObjectAttack { get; private set; }
    public PluginAbi.ObjectAttack? HookBaseObjectMagicAttack { get; private set; }
    public PluginAbi.ObjectAction? HookBaseObjectDie { get; private set; }
    public PluginAbi.ObjectAction? HookBaseObjectMakeGhost { get; private set; }
    public PluginAbi.ObjectAction? HookBaseObjectFree { get; private set; }
    public PluginAbi.ObjectAction? HookPlayerCreate { get; private set; }
    public PluginAbi.ObjectAction? HookPlayerLogin1 { get; private set; }
    public PluginAbi.ObjectAction? HookPlayerLogin2 { get; private set; }
    public PluginAbi.ObjectAction? HookPlayerLogin3 { get; private set; }
    public PluginAbi.ObjectAction? HookPlayerLogin4 { get; private set; }
    public PluginAbi.ObjectAction? HookPlayerRun { get; private set; }
    public PluginAbi.PlayerViewNewObject? HookPlayerViewRangeNewObject { get; private set; }
    public PluginAbi.PlayerProcessMessage? HookPlayerProcessMsgBegin { get; private set; }
    public PluginAbi.PlayerProcessMessage? HookPlayerProcessMsgEnd { get; private set; }
    public PluginAbi.ObjectAction? HookPlayerFree { get; private set; }
    public PluginAbi.DummyRunBegin? HookDummyObjectRunBegin { get; private set; }
    public PluginAbi.ObjectAction? HookDummyObjectRunEnd { get; private set; }
    public PluginAbi.ObjectAction? HookHeroObjectCreate { get; private set; }
    public PluginAbi.ObjectAction? HookHeroObjectFree { get; private set; }

    public IReadOnlyList<PluginMenuItem> MenuItems => _menuItems;

    /// <summary>
    /// Completes registration for a resource/memory-loaded plugin. The host must
    /// create the AppFunc table and call the plugin's Init export first.
    /// </summary>
    public void CompleteHostInitialization(string description, PluginHookSet hooks,
        IPluginAppFunctionTable appFunctionTable, PluginAbi.UnInit? unInit, Action? releaseModule)
    {
        ArgumentNullException.ThrowIfNull(hooks);
        ArgumentNullException.ThrowIfNull(appFunctionTable);
        lock (_lifecycleSync)
        {
            ThrowIfDisposed();
            if (_initialized) throw new InvalidOperationException("Plugin is already initialized.");
            _appFunctionTable = appFunctionTable;
            _hostUnInit = unInit;
            _releaseModule = releaseModule;
            IsSystemDefined = true;
            Description = description ?? string.Empty;
            ApplyHooks(hooks);
            _initialized = true;
            try { _owner.Attach(this); }
            catch
            {
                _initialized = false;
                throw;
            }
        }
    }

    /// <summary>
    /// Registers a plugin implemented by the managed host.  No native module,
    /// callback table, or ABI pointer is involved in this path.
    /// </summary>
    internal void CompleteManagedInitialization(IManagedPlugin managedPlugin)
    {
        ArgumentNullException.ThrowIfNull(managedPlugin);
        PluginHookSet hooks = managedPlugin.Hooks ?? throw new ArgumentNullException(nameof(managedPlugin.Hooks));
        lock (_lifecycleSync)
        {
            ThrowIfDisposed();
            if (_initialized) throw new InvalidOperationException("Plugin is already initialized.");
            _managedPlugin = managedPlugin;
            FileName = managedPlugin.Name ?? string.Empty;
            Description = managedPlugin.Description ?? string.Empty;
            IsSystemDefined = false;
            ApplyHooks(hooks);
            _initialized = true;
            try { _owner.Attach(this); }
            catch
            {
                _initialized = false;
                throw;
            }
        }
    }

    private void ApplyHooks(PluginHookSet hooks)
    {
        HookGetIPLocal = hooks.HookGetIPLocal;
        HookEngineReadyToStart = hooks.HookEngineReadyToStart;
        HookEngineStartComplete = hooks.HookEngineStartComplete;
        HookEngineReloadComplete = hooks.HookEngineReloadComplete;
        HookLoadScriptFile = hooks.HookLoadScriptFile;
        HookCloneCommonFile = hooks.HookCloneCommonFile;
        HookChangeCommonFile = hooks.HookChangeCommonFile;
        HookDecryptScriptFile = hooks.HookDecryptScriptFile;
        HookDecryptScriptLine = hooks.HookDecryptScriptLine;
        HookNpcLoadConditionCmd = hooks.HookNpcLoadConditionCmd;
        HookNpcConditionProcess = hooks.HookNpcConditionProcess;
        HookNpcLoadActionCmd = hooks.HookNpcLoadActionCmd;
        HookNpcActionProcess = hooks.HookNpcActionProcess;
        HookUserSelect = hooks.HookUserSelect;
        HookUserCommand = hooks.HookUserCommand;
        HookGetVariableText = hooks.HookGetVariableText;
        HookBaseObjectCreate = hooks.HookBaseObjectCreate;
        HookBaseObjectRecalAbilBegin = hooks.HookBaseObjectRecalAbilBegin;
        HookBaseObjectRecalAbilEnd = hooks.HookBaseObjectRecalAbilEnd;
        HookBaseObjectRun = hooks.HookBaseObjectRun;
        HookBaseObjectProcessMsg = hooks.HookBaseObjectProcessMsg;
        HookBaseObjectStruck = hooks.HookBaseObjectStruck;
        HookBaseObjectMagicStruck = hooks.HookBaseObjectMagicStruck;
        HookBaseObjectAttack = hooks.HookBaseObjectAttack;
        HookBaseObjectMagicAttack = hooks.HookBaseObjectMagicAttack;
        HookBaseObjectDie = hooks.HookBaseObjectDie;
        HookBaseObjectMakeGhost = hooks.HookBaseObjectMakeGhost;
        HookBaseObjectFree = hooks.HookBaseObjectFree;
        HookPlayerCreate = hooks.HookPlayerCreate;
        HookPlayerLogin1 = hooks.HookPlayerLogin1;
        HookPlayerLogin2 = hooks.HookPlayerLogin2;
        HookPlayerLogin3 = hooks.HookPlayerLogin3;
        HookPlayerLogin4 = hooks.HookPlayerLogin4;
        HookPlayerRun = hooks.HookPlayerRun;
        HookPlayerViewRangeNewObject = hooks.HookPlayerViewRangeNewObject;
        HookPlayerProcessMsgBegin = hooks.HookPlayerProcessMsgBegin;
        HookPlayerProcessMsgEnd = hooks.HookPlayerProcessMsgEnd;
        HookPlayerFree = hooks.HookPlayerFree;
        HookDummyObjectRunBegin = hooks.HookDummyObjectRunBegin;
        HookDummyObjectRunEnd = hooks.HookDummyObjectRunEnd;
        HookHeroObjectCreate = hooks.HookHeroObjectCreate;
        HookHeroObjectFree = hooks.HookHeroObjectFree;
    }

    public void AbortHostInitialization(IPluginAppFunctionTable? appFunctionTable, Action? releaseModule)
    {
        lock (_lifecycleSync)
        {
            if (_initialized) throw new InvalidOperationException("An initialized plugin must be disposed normally.");
            if (_disposed) return;
            _appFunctionTable = appFunctionTable;
            _releaseModule = releaseModule;
            IsSystemDefined = true;
            Dispose();
        }
    }

    public PluginMenuItem AddMenu(string caption, PluginMenuItem? parent = null, Action? onClick = null)
    {
        var item = new PluginMenuItem(caption, onClick) { Parent = parent };
        if (parent is null || !IsRegisteredMenu(parent)) _menuItems.Add(item);
        else parent.Items.Add(item);
        return item;
    }

    private bool IsRegisteredMenu(PluginMenuItem candidate)
    {
        var pending = new Stack<PluginMenuItem>(_menuItems);
        while (pending.Count > 0)
        {
            PluginMenuItem current = pending.Pop();
            if (ReferenceEquals(current, candidate)) return true;
            foreach (PluginMenuItem child in current.Items) pending.Push(child);
        }
        return false;
    }

    public int IndexOfMenu(PluginMenuItem item, PluginMenuItem? parent = null)
    {
        var list = parent?.Items ?? _menuItems;
        return list.IndexOf(item);
    }

    public string GetRegisterMenus()
    {
        var lines = new List<string>();
        void Visit(PluginMenuItem item, int depth)
        {
            lines.Add(new string('\t', depth) + item.Caption);
            foreach (var child in item.Items) Visit(child, depth + 1);
        }
        foreach (var item in _menuItems) Visit(item, 0);
        return string.Concat(lines.Select(line => Environment.NewLine + line));
    }

    internal bool TryLoad(string path, IPluginAppFunctionTable appFunctionTable, out string error)
    {
        lock (_lifecycleSync)
        {
            error = string.Empty;
            if (_disposed)
            {
                error = "Plugin is disposed.";
                return false;
            }
            if (_initializing || _initialized)
            {
                error = "Plugin is already initialized.";
                return false;
            }
            _initializing = true;
            bool loaded = false;
            try
            {
                _appFunctionTable = appFunctionTable;
                M2PluginAbi.EnsureSupportedProcessArchitecture();
                _module = _owner.NativeLibrary.Load(path);
                if (!TryGetExport("Init", out PluginAbi.Init? init))
                {
                    error = "The DLL does not export Init.";
                    return false;
                }

                var description = Marshal.AllocHGlobal(400);
                try
                {
                    for (int i = 0; i < 400; i++) Marshal.WriteByte(description, i, 0);
                    uint length = 400;
                    if (init!(appFunctionTable.Pointer, appFunctionTable.Crc, 0, description, ref length) == 0)
                    {
                        error = $"Plugin initialization failed [{FileName}].";
                        return false;
                    }
                    // Init succeeded, so even a later export-binding failure must
                    // run UnInit before releasing the module and callback table.
                    _initialized = true;

                    // Delphi assigns the zero-filled fixed-size PlugDesc array to a
                    // string and ignores the returned PlugDescLen. Keep that NUL
                    // terminated contract while bounding the read to 400 bytes.
                    var bytes = new byte[400];
                    Marshal.Copy(description, bytes, 0, bytes.Length);
                    Description = DecodePluginDescription(bytes, _owner.Runtime.LegacyEncoding);
                }
                finally { Marshal.FreeHGlobal(description); }

                if (_disposed || _unloadPending)
                {
                    error = _disposed
                        ? "Plugin was disposed during initialization."
                        : "Plugin was unloaded during initialization.";
                    return false;
                }
                BindExports();
                if (_disposed || _unloadPending)
                {
                    error = _disposed
                        ? "Plugin was disposed during initialization."
                        : "Plugin was unloaded during initialization.";
                    return false;
                }
                _owner.Attach(this);
                loaded = true;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
            finally
            {
                _initializing = false;
                if (!loaded || _unloadPending)
                {
                    _unloadPending = false;
                    UnloadCore();
                }
            }
        }
    }

    internal static string DecodePluginDescription(byte[] buffer, Encoding encoding)
    {
        int terminator = Array.IndexOf(buffer, (byte)0);
        return encoding.GetString(buffer, 0, terminator < 0 ? buffer.Length : terminator);
    }

    private bool TryGetExport<T>(string name, out T? value) where T : Delegate
    {
        value = null;
        if (_module == 0 || !_owner.NativeLibrary.TryGetExport(_module, name, out var address)) return false;
        value = Marshal.GetDelegateForFunctionPointer<T>(address);
        return true;
    }

    private void BindExports()
    {
        TryGetExport("HookGetIPLocal", out PluginAbi.GetIpLocal? d); HookGetIPLocal = d;
        TryGetExport("HookEngineReadyToStart", out PluginAbi.EngineSignal? d1); HookEngineReadyToStart = d1;
        TryGetExport("HookEngineStartComplete", out PluginAbi.EngineSignal? d2); HookEngineStartComplete = d2;
        TryGetExport("HookEngineReloadComplete", out PluginAbi.EngineReload? d3); HookEngineReloadComplete = d3;
        TryGetExport("HookLoadScriptFile", out PluginAbi.LoadFile? d4); HookLoadScriptFile = d4;
        TryGetExport("HookCloneCommonFile", out PluginAbi.LoadFile? d5); HookCloneCommonFile = d5;
        TryGetExport("HookChangeCommonFile", out PluginAbi.ChangeFile? d6); HookChangeCommonFile = d6;
        TryGetExport("HookDecryptScriptFile", out PluginAbi.TransformBuffer? d7); HookDecryptScriptFile = d7;
        TryGetExport("HookDecryptScriptLine", out PluginAbi.TransformBuffer? d8); HookDecryptScriptLine = d8;
        TryGetExport("HookNpcLoadConditionCmd", out PluginAbi.LoadCommand? d9); HookNpcLoadConditionCmd = d9;
        TryGetExport("HookNpcConditionProcess", out PluginAbi.ProcessScript? d10); HookNpcConditionProcess = d10;
        TryGetExport("HookNpcLoadActionCmd", out PluginAbi.LoadCommand? d11); HookNpcLoadActionCmd = d11;
        TryGetExport("HookNpcActionProcess", out PluginAbi.ProcessAction? d12); HookNpcActionProcess = d12;
        TryGetExport("HookUserSelect", out PluginAbi.UserSelect? d13); HookUserSelect = d13;
        TryGetExport("HookUserCommand", out PluginAbi.UserCommand? d14); HookUserCommand = d14;
        TryGetExport("HookGetVariableText", out PluginAbi.GetVariableText? d15); HookGetVariableText = d15;
        TryGetExport("HookBaseObjectCreate", out PluginAbi.ObjectAction? d16); HookBaseObjectCreate = d16;
        TryGetExport("HookBaseObjectRecalAbilBegin", out PluginAbi.ObjectAction? d17); HookBaseObjectRecalAbilBegin = d17;
        TryGetExport("HookBaseObjectRecalAbilEnd", out PluginAbi.ObjectAction? d18); HookBaseObjectRecalAbilEnd = d18;
        TryGetExport("HookBaseObjectRun", out PluginAbi.ObjectAction? d19); HookBaseObjectRun = d19;
        TryGetExport("HookBaseObjectProcessMsg", out PluginAbi.ObjectProcessMessage? d20); HookBaseObjectProcessMsg = d20;
        TryGetExport("HookBaseObjectStruck", out PluginAbi.ObjectStruck? d21); HookBaseObjectStruck = d21;
        TryGetExport("HookBaseObjectMagicStruck", out PluginAbi.ObjectMagicStruck? d22); HookBaseObjectMagicStruck = d22;
        TryGetExport("HookBaseObjectAttack", out PluginAbi.ObjectAttack? d23); HookBaseObjectAttack = d23;
        TryGetExport("HookBaseObjectMagicAttack", out PluginAbi.ObjectAttack? d24); HookBaseObjectMagicAttack = d24;
        TryGetExport("HookBaseObjectDie", out PluginAbi.ObjectAction? d25); HookBaseObjectDie = d25;
        TryGetExport("HookBaseObjectMakeGhost", out PluginAbi.ObjectAction? d26); HookBaseObjectMakeGhost = d26;
        TryGetExport("HookBaseObjectFree", out PluginAbi.ObjectAction? d27); HookBaseObjectFree = d27;
        TryGetExport("HookPlayerCreate", out PluginAbi.ObjectAction? d28); HookPlayerCreate = d28;
        TryGetExport("HookPlayerLogin1", out PluginAbi.ObjectAction? d29); HookPlayerLogin1 = d29;
        TryGetExport("HookPlayerLogin2", out PluginAbi.ObjectAction? d30); HookPlayerLogin2 = d30;
        TryGetExport("HookPlayerLogin3", out PluginAbi.ObjectAction? d31); HookPlayerLogin3 = d31;
        TryGetExport("HookPlayerLogin4", out PluginAbi.ObjectAction? d32); HookPlayerLogin4 = d32;
        TryGetExport("HookPlayerRun", out PluginAbi.ObjectAction? d33); HookPlayerRun = d33;
        TryGetExport("HookPlayerViewRangeNewObject", out PluginAbi.PlayerViewNewObject? d34); HookPlayerViewRangeNewObject = d34;
        TryGetExport("HookPlayerProcessMsgBegin", out PluginAbi.PlayerProcessMessage? d35); HookPlayerProcessMsgBegin = d35;
        TryGetExport("HookPlayerProcessMsgEnd", out PluginAbi.PlayerProcessMessage? d36); HookPlayerProcessMsgEnd = d36;
        TryGetExport("HookPlayerFree", out PluginAbi.ObjectAction? d37); HookPlayerFree = d37;
        TryGetExport("HookDummyObjectRunBegin", out PluginAbi.DummyRunBegin? d38); HookDummyObjectRunBegin = d38;
        TryGetExport("HookDummyObjectRunEnd", out PluginAbi.ObjectAction? d39); HookDummyObjectRunEnd = d39;
        TryGetExport("HookHeroObjectCreate", out PluginAbi.ObjectAction? d40); HookHeroObjectCreate = d40;
        TryGetExport("HookHeroObjectFree", out PluginAbi.ObjectAction? d41); HookHeroObjectFree = d41;
    }

    internal bool HasAnyHook =>
        HookGetIPLocal is not null || HookEngineReadyToStart is not null || HookEngineStartComplete is not null ||
        HookEngineReloadComplete is not null || HookLoadScriptFile is not null || HookCloneCommonFile is not null ||
        HookChangeCommonFile is not null || HookDecryptScriptFile is not null || HookDecryptScriptLine is not null ||
        HookNpcLoadConditionCmd is not null || HookNpcConditionProcess is not null || HookNpcLoadActionCmd is not null ||
        HookNpcActionProcess is not null || HookUserSelect is not null || HookUserCommand is not null ||
        HookGetVariableText is not null || HookBaseObjectCreate is not null ||
        HookBaseObjectRecalAbilBegin is not null || HookBaseObjectRecalAbilEnd is not null ||
        HookBaseObjectRun is not null || HookBaseObjectProcessMsg is not null ||
        HookBaseObjectStruck is not null || HookBaseObjectMagicStruck is not null ||
        HookBaseObjectAttack is not null || HookBaseObjectMagicAttack is not null ||
        HookBaseObjectDie is not null || HookBaseObjectMakeGhost is not null ||
        HookBaseObjectFree is not null || HookPlayerCreate is not null ||
        HookPlayerLogin1 is not null || HookPlayerLogin2 is not null ||
        HookPlayerLogin3 is not null || HookPlayerLogin4 is not null ||
        HookPlayerRun is not null || HookPlayerViewRangeNewObject is not null ||
        HookPlayerProcessMsgBegin is not null || HookPlayerProcessMsgEnd is not null ||
        HookPlayerFree is not null || HookDummyObjectRunBegin is not null ||
        HookDummyObjectRunEnd is not null || HookHeroObjectCreate is not null ||
        HookHeroObjectFree is not null;

    internal void Unload()
    {
        lock (_lifecycleSync)
        {
            if (_initializing)
            {
                _unloadPending = true;
                return;
            }
            UnloadCore();
        }
    }

    private void UnloadCore()
    {
        if (_unloading) return;
        _unloading = true;
        try
        {
            UnloadCoreWorker();
        }
        finally
        {
            _unloadPending = false;
            _unloading = false;
        }
    }

    private void UnloadCoreWorker()
    {
        try { _owner.Detach(this); }
        catch (Exception ex) { LogCleanupError("Detach", ex); }

        if (!_initialized && _module == 0 && _releaseModule is null &&
            _appFunctionTable is null && _managedPlugin is null && !HasAnyHook && _menuItems.Count == 0)
        {
            return;
        }

        try
        {
            if (_hostUnInit is not null)
                _hostUnInit();
            else if (_initialized && _module != 0 && _owner.NativeLibrary.TryGetExport(_module, "UnInit", out var address))
                Marshal.GetDelegateForFunctionPointer<PluginAbi.UnInit>(address)();
        }
        catch (Exception ex) { LogCleanupError("UnInit", ex); }
        finally
        {
            _initialized = false;

            nint module = _module;
            _module = 0;
            if (module != 0 && !IsSystemDefined)
            {
                try { _owner.NativeLibrary.Free(module); }
                catch (Exception ex) { LogCleanupError("NativeLibrary.Free", ex); }
            }

            Action? release = _releaseModule;
            _releaseModule = null;
            if (release is not null)
            {
                try { release(); }
                catch (Exception ex) { LogCleanupError("ReleaseModule", ex); }
            }

            IPluginAppFunctionTable? table = _appFunctionTable;
            _appFunctionTable = null;
            if (table is not null)
            {
                try { table.Dispose(); }
                catch (Exception ex) { LogCleanupError("AppFunctionTable.Dispose", ex); }
            }
            _hostUnInit = null;

            IManagedPlugin? managed = _managedPlugin;
            _managedPlugin = null;
            if (managed is not null)
            {
                try { managed.Dispose(); }
                catch (Exception ex) { LogCleanupError("ManagedPlugin.Dispose", ex); }
            }

            ClearHookDelegates();
            if (_owner.Runtime is IPluginMenuRuntime menuRuntime)
            {
                try { menuRuntime.RemovePluginMenus(this); }
                catch (Exception ex) { LogCleanupError("RemovePluginMenus", ex); }
            }
            _menuItems.Clear();
        }
    }

    private void LogCleanupError(string operation, Exception exception)
    {
        try { _owner.LogHookError(this, operation, exception); }
        catch { }
    }

    private void ClearHookDelegates()
    {
        HookGetIPLocal = null; HookEngineReadyToStart = null; HookEngineStartComplete = null;
        HookEngineReloadComplete = null; HookLoadScriptFile = null; HookCloneCommonFile = null;
        HookChangeCommonFile = null; HookDecryptScriptFile = null; HookDecryptScriptLine = null;
        HookNpcLoadConditionCmd = null; HookNpcConditionProcess = null; HookNpcLoadActionCmd = null;
        HookNpcActionProcess = null; HookUserSelect = null; HookUserCommand = null; HookGetVariableText = null;
        HookBaseObjectCreate = null; HookBaseObjectRecalAbilBegin = null; HookBaseObjectRecalAbilEnd = null;
        HookBaseObjectRun = null; HookBaseObjectProcessMsg = null; HookBaseObjectStruck = null;
        HookBaseObjectMagicStruck = null; HookBaseObjectAttack = null; HookBaseObjectMagicAttack = null;
        HookBaseObjectDie = null; HookBaseObjectMakeGhost = null; HookBaseObjectFree = null;
        HookPlayerCreate = null; HookPlayerLogin1 = null; HookPlayerLogin2 = null; HookPlayerLogin3 = null;
        HookPlayerLogin4 = null; HookPlayerRun = null; HookPlayerViewRangeNewObject = null;
        HookPlayerProcessMsgBegin = null; HookPlayerProcessMsgEnd = null; HookPlayerFree = null;
        HookDummyObjectRunBegin = null; HookDummyObjectRunEnd = null; HookHeroObjectCreate = null; HookHeroObjectFree = null;
    }

    public void Dispose()
    {
        lock (_lifecycleSync)
        {
            if (_disposed) return;
            _disposed = true;
            if (_initializing)
            {
                _unloadPending = true;
            }
            else
            {
                UnloadCore();
            }
        }
        GC.SuppressFinalize(this);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(Plugin));
    }
}

public sealed class PluginManager : IDisposable
{
    public const int MaxNpcCommandHookCount = 500;
    private readonly List<Plugin> _loaded = new();
    private readonly List<PluginEntry> _configured = new();
    private readonly List<(string Name, Plugin Owner)> _conditionCommands = new();
    private readonly List<(string Name, Plugin Owner)> _actionCommands = new();
    private readonly object _sync = new();
    private Plugin? _ipLocalPlugin;
    private Plugin? _scriptFilePlugin;
    private Plugin? _commonFilePlugin;
    private Plugin? _decryptFilePlugin;
    private Plugin? _decryptLinePlugin;
    private int _nextBaseCode;
    private bool _disposed;

    public PluginManager(IPluginRuntime runtime, IPluginNativeLibrary? nativeLibrary = null)
    {
        Runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        NativeLibrary = nativeLibrary ?? new NativePluginLibrary();
    }
    public IPluginRuntime Runtime { get; }
    public IPluginNativeLibrary NativeLibrary { get; }
    public int Count { get { lock (_sync) return _loaded.Count; } }
    public IReadOnlyList<Plugin> Items { get { lock (_sync) return _loaded.ToArray(); } }
    public IReadOnlyList<string> ConfiguredPlugins { get { lock (_sync) return _configured.Select(e => e.Name).ToArray(); } }

    private sealed class PluginEntry
    {
        public required string Name { get; init; }
        public Plugin? Plugin { get; set; }
        public bool Loading { get; set; }
    }

    internal Plugin AddPlugin()
    {
        lock (_sync)
        {
            ThrowIfDisposedLocked();
            return AddPluginLocked();
        }
    }

    private Plugin AddPluginLocked()
    {
        var plugin = new Plugin(this, _nextBaseCode);
        _nextBaseCode = checked(_nextBaseCode + MaxNpcCommandHookCount);
        _loaded.Add(plugin);
        return plugin;
    }

    internal void Detach(Plugin plugin)
    {
        lock (_sync)
        {
            _loaded.Remove(plugin);
            if (ReferenceEquals(_ipLocalPlugin, plugin)) _ipLocalPlugin = null;
            if (ReferenceEquals(_scriptFilePlugin, plugin)) _scriptFilePlugin = null;
            if (ReferenceEquals(_commonFilePlugin, plugin)) _commonFilePlugin = null;
            if (ReferenceEquals(_decryptFilePlugin, plugin)) _decryptFilePlugin = null;
            if (ReferenceEquals(_decryptLinePlugin, plugin)) _decryptLinePlugin = null;
            foreach (var entry in _configured.Where(entry => ReferenceEquals(entry.Plugin, plugin))) entry.Plugin = null;
            _conditionCommands.RemoveAll(entry => ReferenceEquals(entry.Owner, plugin));
            _actionCommands.RemoveAll(entry => ReferenceEquals(entry.Owner, plugin));
        }
    }

    internal void Attach(Plugin plugin)
    {
        lock (_sync)
        {
            ThrowIfDisposedLocked();
            if (!_loaded.Contains(plugin))
                throw new InvalidOperationException("Plugin is no longer registered.");
            if (plugin.HookGetIPLocal is not null) _ipLocalPlugin = plugin;
            if (plugin.HookLoadScriptFile is not null) _scriptFilePlugin = plugin;
            if (plugin.HookCloneCommonFile is not null) _commonFilePlugin = plugin;
            if (plugin.HookDecryptScriptFile is not null) _decryptFilePlugin = plugin;
            if (plugin.HookDecryptScriptLine is not null) _decryptLinePlugin = plugin;
        }
    }

    public void Clear()
    {
        while (true)
        {
            Plugin? plugin;
            lock (_sync)
            {
                if (_loaded.Count == 0)
                {
                    _conditionCommands.Clear();
                    _actionCommands.Clear();
                    return;
                }
                plugin = _loaded[0];
            }
            try { plugin.Dispose(); }
            finally
            {
                lock (_sync) _loaded.Remove(plugin);
            }
        }
    }

    /// <summary>Matches the original list behavior: remove ownership entry without disposing the plugin.</summary>
    public void Remove(Plugin plugin)
    {
        lock (_sync) _loaded.Remove(plugin);
    }

    public void LoadPluginList()
    {
        ThrowIfDisposed();
        string pluginDirectory = Runtime.PluginDirectory;
        Directory.CreateDirectory(pluginDirectory);
        string settingsFile = Path.Combine(AppContext.BaseDirectory, "系统插件.ini");
        try { Runtime.LoadEmbeddedInternalPlugins(this, settingsFile); }
        catch (Exception ex) { Runtime.Log($"Embedded plugin loading failed: {ex.Message}", false); }
        ThrowIfDisposed();

        string listFile = Path.Combine(pluginDirectory, "PlugList.txt");
        if (!File.Exists(listFile)) return;
        var names = File.ReadAllLines(listFile, Runtime.LegacyEncoding);
        foreach (string rawLine in names)
        {
            string name = DelphiTrim(rawLine);
            if (name.Length == 0 || name[0] == ';') continue;
            int index;
            lock (_sync)
            {
                ThrowIfDisposedLocked();
                _configured.Add(new PluginEntry { Name = name });
                index = _configured.Count - 1;
            }
            LoadPlugin(index);
        }
    }

    private static string DelphiTrim(string value)
    {
        int start = 0;
        int end = value.Length;
        while (start < end && value[start] <= '\u0020') start++;
        while (end > start && value[end - 1] <= '\u0020') end--;
        return value.Substring(start, end - start);
    }

    public Plugin? LoadPlugin(int index)
    {
        PluginEntry? entry;
        lock (_sync)
        {
            ThrowIfDisposedLocked();
            if ((uint)index >= (uint)_configured.Count) return null;
            entry = _configured[index];
            if (entry.Plugin is not null || entry.Loading) return null;
            entry.Loading = true;
        }

        try
        {
            if (!TryResolveConfiguredPluginPath(Runtime.PluginDirectory, entry.Name, out string path))
            {
                Runtime.Log($"Plugin path rejected [{entry.Name}]: configured paths must stay inside the plugin directory.", false);
                return null;
            }
            if (!File.Exists(path)) return null;

            Plugin plugin = AddPlugin();
            plugin.FileName = entry.Name;

            IPluginAppFunctionTable? appTable = null;
            try
            {
                if (!Runtime.CreateAppFunctionTable(plugin, -1, out appTable, out string tableError) || appTable is null)
                {
                    Runtime.Log($"Plugin ABI table unavailable [{entry.Name}]: {tableError}", false);
                    DisposeTableBestEffort(appTable);
                    Remove(plugin);
                    plugin.Dispose();
                    return null;
                }
            }
            catch (Exception ex)
            {
                Runtime.Log($"Plugin ABI table creation failed [{entry.Name}]; {ex.Message}", false);
                DisposeTableBestEffort(appTable);
                Remove(plugin);
                plugin.Dispose();
                return null;
            }

            bool canceled;
            lock (_sync) canceled = _disposed || !_loaded.Contains(plugin);
            if (canceled)
            {
                DisposeTableBestEffort(appTable);
                Remove(plugin);
                plugin.Dispose();
                return null;
            }

            if (!plugin.TryLoad(path, appTable, out string error))
            {
                Runtime.Log($"Plugin load/init failed [{entry.Name}]; {error}", false);
                Remove(plugin);
                plugin.Dispose();
                return null;
            }

            bool committed = false;
            lock (_sync)
            {
                if (!_disposed && _loaded.Contains(plugin))
                {
                    entry.Plugin = plugin;
                    committed = true;
                }
            }
            if (!committed)
            {
                Remove(plugin);
                plugin.Dispose();
                return null;
            }

            lock (_sync)
            {
                RegisterCommand(plugin, plugin.HookNpcLoadConditionCmd, _conditionCommands);
                RegisterCommand(plugin, plugin.HookNpcLoadActionCmd, _actionCommands);
            }
            return plugin;
        }
        finally
        {
            lock (_sync) entry.Loading = false;
        }
    }

    private void DisposeTableBestEffort(IPluginAppFunctionTable? table)
    {
        if (table is null) return;
        try { table.Dispose(); }
        catch (Exception ex) { Runtime.Log($"Plugin ABI table disposal failed: {ex.Message}", false); }
    }

    /// <summary>
    /// Resolves a PlugList entry beneath the configured plugin directory. Delphi
    /// formed this path by concatenating the directory and entry, so entries were
    /// relative names; Path.Combine would otherwise let a rooted entry replace
    /// the trusted directory entirely. Canonical containment also rejects ../
    /// traversal while preserving ordinary nested relative plugin paths.
    /// </summary>
    internal static bool TryResolveConfiguredPluginPath(string pluginDirectory, string entryName, out string path)
    {
        path = string.Empty;
        if (string.IsNullOrWhiteSpace(pluginDirectory) || string.IsNullOrWhiteSpace(entryName) ||
            Path.IsPathRooted(entryName))
            return false;

        try
        {
            string root = Path.GetFullPath(pluginDirectory);
            string candidate = Path.GetFullPath(Path.Combine(root, entryName));
            string relative = Path.GetRelativePath(root, candidate);
            if (Path.IsPathRooted(relative) || relative == ".." ||
                relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) ||
                relative.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal))
                return false;

            // Do not let a symlink/junction inside the plugin directory redirect
            // a lexically-contained entry to an arbitrary DLL elsewhere.
            string current = root;
            foreach (string component in relative.Split(
                         [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar],
                         StringSplitOptions.RemoveEmptyEntries))
            {
                current = Path.Combine(current, component);
                if (!File.Exists(current) && !Directory.Exists(current))
                    continue;
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    return false;
            }

            path = candidate;
            return true;
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return false;
        }
    }

    private void RegisterCommand(Plugin plugin, PluginAbi.LoadCommand? loader, List<(string Name, Plugin Owner)> list)
    {
        // Actual command names are registered lazily when scripts are parsed.
        _ = plugin; _ = loader; _ = list;
    }

    public int HookNpcLoadConditionCmd(string command) => RegisterNpcCommand(command, isCondition: true);
    public int HookNpcLoadActionCmd(string command) => RegisterNpcCommand(command, isCondition: false);

    private int RegisterNpcCommand(string command, bool isCondition)
    {
        var plugins = LoadedSnapshot();
        foreach (var plugin in plugins)
        {
            if (!IsDispatchable(plugin)) continue;
            var hook = isCondition ? plugin.HookNpcLoadConditionCmd : plugin.HookNpcLoadActionCmd;
            if (hook is null) continue;
            try
            {
                int ret = InvokeAnsiCommand(hook, command);
                if (ret is > 0 and <= MaxNpcCommandHookCount)
                {
                    var list = isCondition ? _conditionCommands : _actionCommands;
                    lock (_sync)
                    {
                        if (!list.Any(entry => string.Equals(entry.Name, command, StringComparison.OrdinalIgnoreCase)))
                            list.Add((command, plugin));
                        list.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
                    }
                    return checked(2000 + plugin.BaseCode + ret);
                }
            }
            catch (Exception ex) { LogHookError(plugin, isCondition ? "HookNpcLoadConditionCmd" : "HookNpcLoadActionCmd", ex); }
        }
        return 0;
    }

    public bool HookNpcConditionProcess(int commandCode, PluginScriptCommandParam parameters)
    {
        int code = commandCode - 2000;
        if (code < 0) return false;
        Plugin? plugin = FindCommandOwner(code);
        if (plugin?.HookNpcConditionProcess is null) return false;
        try
        {
            parameters = CopyWithCommandCode(parameters, code - plugin.BaseCode);
            using var native = new PinnedScriptCommandParam(parameters, Runtime.LegacyEncoding);
            return plugin.HookNpcConditionProcess(native.Pointer) != 0;
        }
        catch (Exception ex) { LogHookError(plugin, "HookNpcConditionProcess", ex); return false; }
    }

    public bool HookNpcActionProcess(int commandCode, PluginScriptCommandParam parameters, ref bool sendNpcSay, ref bool shouldBreak)
    {
        int code = commandCode - 2000;
        if (code < 0) return false;
        Plugin? plugin = FindCommandOwner(code);
        if (plugin?.HookNpcActionProcess is null) return false;
        try
        {
            parameters = CopyWithCommandCode(parameters, code - plugin.BaseCode);
            using var native = new PinnedScriptCommandParam(parameters, Runtime.LegacyEncoding);
            int send = sendNpcSay ? 1 : 0, brk = shouldBreak ? 1 : 0;
            try { return plugin.HookNpcActionProcess(native.Pointer, ref send, ref brk) != 0; }
            finally
            {
                sendNpcSay = send != 0;
                shouldBreak = brk != 0;
            }
        }
        catch (Exception ex) { LogHookError(plugin, "HookNpcActionProcess", ex); return false; }
    }

    private static PluginScriptCommandParam CopyWithCommandCode(PluginScriptCommandParam source, int commandCode) => new()
    {
        Npc = source.Npc, PlayObject = source.PlayObject, BaseObject = source.BaseObject,
        CommandCode = commandCode, RawParameters = source.RawParameters.ToArray(),
        Parameters = source.Parameters.ToArray(), NumericParameters = source.NumericParameters.ToArray()
    };

    private Plugin? FindCommandOwner(int code)
    {
        lock (_sync) return _loaded.FirstOrDefault(p => code > p.BaseCode && code <= p.BaseCode + MaxNpcCommandHookCount);
    }

    public string GetHookConditionCmdList(Plugin? plugin = null) => GetCommandList(_conditionCommands, plugin);
    public string GetHookActionCmdList(Plugin? plugin = null) => GetCommandList(_actionCommands, plugin);
    private string GetCommandList(List<(string Name, Plugin Owner)> list, Plugin? plugin)
    {
        lock (_sync) return string.Join(Environment.NewLine, list.Where(e => plugin is null || ReferenceEquals(e.Owner, plugin)).Select(e => e.Name));
    }

    public bool IsCheckGetIPLocalHook => GetIPLocalPlugin()?.HookGetIPLocal is not null;
    public bool IsCheckLoadScriptFileHook => GetScriptFilePlugin()?.HookLoadScriptFile is not null;
    public bool IsCheckCommonFileHook => GetCommonFilePlugin()?.HookCloneCommonFile is not null;
    public bool IsCheckDecryptScriptFileHook => GetDecryptFilePlugin()?.HookDecryptScriptFile is not null;
    public bool IsCheckDecryptScriptLineHook => GetDecryptLinePlugin()?.HookDecryptScriptLine is not null;

    public bool HookGetIPLocal(nint ip, nint destination, ref uint destinationLength)
    {
        var plugin = GetIPLocalPlugin();
        if (plugin?.HookGetIPLocal is null) return false;
        try { return plugin.HookGetIPLocal(ip, destination, ref destinationLength) != 0; }
        catch (Exception ex) { LogHookError(plugin, "HookGetIPLocal", ex); return false; }
    }
    public bool HookLoadScriptFile(nint fileName, nint memoryStream) => InvokeSingle(GetScriptFilePlugin(), p => p.HookLoadScriptFile?.Invoke(fileName, memoryStream) ?? 0, "HookLoadScriptFile");
    public bool HookCloneCommonFile(nint fileName, nint memoryStream) => InvokeSingle(GetCommonFilePlugin(), p => p.HookCloneCommonFile?.Invoke(fileName, memoryStream) ?? 0, "HookCloneCommonFile");
    public bool HookChangeCommonFile(nint fileName, byte mode, nint extension) => InvokeSingle(GetCommonFilePlugin(), p => p.HookChangeCommonFile?.Invoke(fileName, mode, extension) ?? 0, "HookChangeCommonFile");
    public bool HookDecryptScriptFile(nint source, uint sourceLength, nint destination, ref uint destinationLength)
    {
        var plugin = GetDecryptFilePlugin();
        if (plugin?.HookDecryptScriptFile is null) return false;
        try { return plugin.HookDecryptScriptFile(source, sourceLength, destination, ref destinationLength) != 0; }
        catch (Exception ex) { LogHookError(plugin, "HookDecryptScriptFile", ex); return false; }
    }
    public bool HookDecryptScriptLine(nint source, uint sourceLength, nint destination, ref uint destinationLength)
    {
        var plugin = GetDecryptLinePlugin();
        if (plugin?.HookDecryptScriptLine is null) return false;
        try { return plugin.HookDecryptScriptLine(source, sourceLength, destination, ref destinationLength) != 0; }
        catch (Exception ex) { LogHookError(plugin, "HookDecryptScriptLine", ex); return false; }
    }
    public bool HookUserCommand(nint player, nint command, nint p1, nint p2, nint p3, nint p4, nint p5, nint p6, nint p7) => InvokePriority(p => p.HookUserCommand?.Invoke(player, command, p1, p2, p3, p4, p5, p6, p7) ?? 0, "HookUserCommand");
    public bool HookGetVariableText(nint npc, nint player, nint variable, nint value, ref uint length)
    {
        foreach (var plugin in LoadedSnapshot())
        {
            if (!IsDispatchable(plugin)) continue;
            if (plugin.HookGetVariableText is null) continue;
            try { if (plugin.HookGetVariableText(npc, player, variable, value, ref length) != 0) return true; }
            catch (Exception ex) { LogHookError(plugin, "HookGetVariableText", ex); }
        }
        return false;
    }
    public void HookUserSelect(nint merchant, nint player, nint label, nint message) => InvokeUntilHandled(p => p.HookUserSelect?.Invoke(merchant, player, label, message) ?? 0, "HookUserSelect");

    public void HookEngineReadyToStart() => Broadcast(p => p.HookEngineReadyToStart?.Invoke(), "HookEngineReadyToStart");
    public void HookEngineStartComplete() => Broadcast(p => p.HookEngineStartComplete?.Invoke(), "HookEngineStartComplete");
    public void HookEngineReloadComplete(int reloadType) => Broadcast(p => p.HookEngineReloadComplete?.Invoke(reloadType), "HookEngineReloadComplete");
    public void HookBaseObjectCreate(nint value) => Broadcast(p => p.HookBaseObjectCreate?.Invoke(value), "HookBaseObjectCreate");
    public void HookBaseObjectRecalAbilBegin(nint value) => Broadcast(p => p.HookBaseObjectRecalAbilBegin?.Invoke(value), "HookBaseObjectRecalAbilBegin");
    public void HookBaseObjectRecalAbilEnd(nint value) => Broadcast(p => p.HookBaseObjectRecalAbilEnd?.Invoke(value), "HookBaseObjectRecalAbilEnd");
    public void HookBaseObjectRun(nint value) => Broadcast(p => p.HookBaseObjectRun?.Invoke(value), "HookBaseObjectRun");
    public void HookBaseObjectDie(nint value) => Broadcast(p => p.HookBaseObjectDie?.Invoke(value), "HookBaseObjectDie");
    public void HookBaseObjectMakeGhost(nint value) => Broadcast(p => p.HookBaseObjectMakeGhost?.Invoke(value), "HookBaseObjectMakeGhost");
    public void HookBaseObjectFree(nint value) => Broadcast(p => p.HookBaseObjectFree?.Invoke(value), "HookBaseObjectFree");
    public void HookPlayerCreate(nint value) => Broadcast(p => p.HookPlayerCreate?.Invoke(value), "HookPlayerCreate");
    public void HookPlayerLogin1(nint value) => Broadcast(p => p.HookPlayerLogin1?.Invoke(value), "HookPlayerLogin1");
    public void HookPlayerLogin2(nint value) => Broadcast(p => p.HookPlayerLogin2?.Invoke(value), "HookPlayerLogin2");
    public void HookPlayerLogin3(nint value) => Broadcast(p => p.HookPlayerLogin3?.Invoke(value), "HookPlayerLogin3");
    public void HookPlayerLogin4(nint value) => Broadcast(p => p.HookPlayerLogin4?.Invoke(value), "HookPlayerLogin4");
    public void HookPlayerRun(nint value) => Broadcast(p => p.HookPlayerRun?.Invoke(value), "HookPlayerRun");
    public void HookPlayerFree(nint value) => Broadcast(p => p.HookPlayerFree?.Invoke(value), "HookPlayerFree");
    public void HookDummyObjectRunEnd(nint value) => Broadcast(p => p.HookDummyObjectRunEnd?.Invoke(value), "HookDummyObjectRunEnd");
    public void HookHeroObjectCreate(nint value) => Broadcast(p => p.HookHeroObjectCreate?.Invoke(value), "HookHeroObjectCreate");
    public void HookHeroObjectFree(nint value) => Broadcast(p => p.HookHeroObjectFree?.Invoke(value), "HookHeroObjectFree");

    public void HookBaseObjectStruck(nint value, nint attacker) => Broadcast(p => p.HookBaseObjectStruck?.Invoke(value, attacker), "HookBaseObjectStruck");
    public void HookBaseObjectMagicStruck(nint value, nint attacker, int magic) => Broadcast(p => p.HookBaseObjectMagicStruck?.Invoke(value, attacker, magic), "HookBaseObjectMagicStruck");
    public void HookBaseObjectAttack(nint value, nint target, int magic, ref int power) => InvokeAttackHooks(p => p.HookBaseObjectAttack, "HookBaseObjectAttack", value, target, magic, ref power);
    public void HookBaseObjectMagicAttack(nint value, nint target, int magic, ref int power) => InvokeAttackHooks(p => p.HookBaseObjectMagicAttack, "HookBaseObjectMagicAttack", value, target, magic, ref power);
    public void HookPlayerViewRangeNewObject(nint player, nint value, int x, int y) => Broadcast(p => p.HookPlayerViewRangeNewObject?.Invoke(player, value, x, y), "HookPlayerViewRangeNewObject");
    public void HookBaseObjectProcessMsg(nint value, ushort ident, int wParam, nint p1, nint p2, nint p3, nint msgObject, uint deliveryTime, nint message)
    {
        int handled = 0;
        foreach (var plugin in LoadedSnapshot())
        {
            if (!IsDispatchable(plugin)) continue;
            var hook = plugin.HookBaseObjectProcessMsg;
            if (hook is null) continue;
            try { hook(value, ident, wParam, p1, p2, p3, msgObject, deliveryTime, message, ref handled); if (handled != 0) break; }
            catch (Exception ex) { LogHookError(plugin, "HookBaseObjectProcessMsg", ex); }
        }
    }
    public void HookPlayerProcessMsgBegin(nint player, ushort ident, int wParam, nint p1, nint p2, nint p3, nint msgObject, uint deliveryTime, nint message, ref bool handled)
        => InvokeMessageHooks(p => p.HookPlayerProcessMsgBegin, "HookPlayerProcessMsgBegin", player, ident, wParam, p1, p2, p3, msgObject, deliveryTime, message, ref handled);
    public void HookPlayerProcessMsgEnd(nint player, ushort ident, int wParam, nint p1, nint p2, nint p3, nint msgObject, uint deliveryTime, nint message, ref bool handled)
        => InvokeMessageHooks(p => p.HookPlayerProcessMsgEnd, "HookPlayerProcessMsgEnd", player, ident, wParam, p1, p2, p3, msgObject, deliveryTime, message, ref handled);
    public void HookDummyObjectRunBegin(nint dummy, ref bool handled)
    {
        int flag = handled ? 1 : 0;
        foreach (var plugin in LoadedSnapshot())
        {
            if (!IsDispatchable(plugin)) continue;
            if (plugin.HookDummyObjectRunBegin is null) continue;
            try { plugin.HookDummyObjectRunBegin(dummy, ref flag); if (flag != 0) break; }
            catch (Exception ex) { LogHookError(plugin, "HookDummyObjectRunBegin", ex); }
        }
        handled = flag != 0;
    }

    private void InvokeMessageHooks(Func<Plugin, PluginAbi.PlayerProcessMessage?> select, string name, nint player, ushort ident, int wParam, nint p1, nint p2, nint p3, nint msgObject, uint deliveryTime, nint message, ref bool handled)
    {
        int flag = handled ? 1 : 0;
        foreach (var plugin in LoadedSnapshot())
        {
            if (!IsDispatchable(plugin)) continue;
            var hook = select(plugin); if (hook is null) continue;
            try { hook(player, ident, wParam, p1, p2, p3, msgObject, deliveryTime, message, ref flag); if (flag != 0) break; }
            catch (Exception ex) { LogHookError(plugin, name, ex); }
        }
        handled = flag != 0;
    }

    private bool InvokeSingle(Plugin? plugin, Func<Plugin, int> call, string name)
    {
        if (plugin is null) return false;
        try { return call(plugin) != 0; }
        catch (Exception ex) { LogHookError(plugin, name, ex); return false; }
    }
    private bool InvokePriority(Func<Plugin, int> call, string name)
    {
        foreach (var plugin in LoadedSnapshot())
        {
            if (!IsDispatchable(plugin)) continue;
            try { if (call(plugin) != 0) return true; }
            catch (Exception ex) { LogHookError(plugin, name, ex); }
        }
        return false;
    }
    private void InvokeUntilHandled(Func<Plugin, int> call, string name)
    {
        foreach (var plugin in LoadedSnapshot())
        {
            if (!IsDispatchable(plugin)) continue;
            try { if (call(plugin) != 0) break; }
            catch (Exception ex) { LogHookError(plugin, name, ex); }
        }
    }
    private void Broadcast(Action<Plugin> call, string name)
    {
        foreach (var plugin in LoadedSnapshot())
        {
            if (!IsDispatchable(plugin)) continue;
            try { call(plugin); }
            catch (Exception ex) { LogHookError(plugin, name, ex); }
        }
    }
    private void InvokeAttackHooks(Func<Plugin, PluginAbi.ObjectAttack?> select, string name, nint value, nint target, int magic, ref int power)
    {
        foreach (var plugin in LoadedSnapshot())
        {
            if (!IsDispatchable(plugin)) continue;
            var hook = select(plugin); if (hook is null) continue;
            try { hook(value, target, magic, ref power); }
            catch (Exception ex) { LogHookError(plugin, name, ex); }
        }
    }

    private Plugin[] LoadedSnapshot() { lock (_sync) return _disposed ? Array.Empty<Plugin>() : _loaded.ToArray(); }
    private bool IsDispatchable(Plugin plugin) { lock (_sync) return !_disposed && _loaded.Contains(plugin); }
    private Plugin? GetIPLocalPlugin() { lock (_sync) return _disposed ? null : _ipLocalPlugin; }
    private Plugin? GetScriptFilePlugin() { lock (_sync) return _disposed ? null : _scriptFilePlugin; }
    private Plugin? GetCommonFilePlugin() { lock (_sync) return _disposed ? null : _commonFilePlugin; }
    private Plugin? GetDecryptFilePlugin() { lock (_sync) return _disposed ? null : _decryptFilePlugin; }
    private Plugin? GetDecryptLinePlugin() { lock (_sync) return _disposed ? null : _decryptLinePlugin; }

    internal void LogHookError(Plugin plugin, string hook, Exception exception) =>
        Runtime.Log($"{hook} error [{plugin.FileName}]; {exception.Message}");
    private int InvokeAnsiCommand(PluginAbi.LoadCommand hook, string value)
    {
        byte[] bytes = Runtime.LegacyEncoding.GetBytes(value + "\0");
        nint pointer = Marshal.AllocHGlobal(bytes.Length);
        try
        {
            Marshal.Copy(bytes, 0, pointer, bytes.Length);
            return hook(pointer);
        }
        finally { Marshal.FreeHGlobal(pointer); }
    }

    /// <summary>Entry point for an adapter that initializes a resource-loaded module.</summary>
    public Plugin AddEmbeddedPlugin(string pluginName, string description, PluginHookSet hooks,
        IPluginAppFunctionTable functionTable, PluginAbi.UnInit? unInit, Action? releaseModule)
    {
        var plugin = CreateEmbeddedPlugin(pluginName);
        try
        {
            plugin.CompleteHostInitialization(description, hooks, functionTable, unInit, releaseModule);
            return plugin;
        }
        catch
        {
            try { plugin.AbortHostInitialization(functionTable, releaseModule); }
            catch { plugin.Dispose(); }
            throw;
        }
    }

    /// <summary>
    /// Registers an already-created managed plugin.  The plugin's implementation
    /// is responsible for loading any managed assembly; this manager only owns
    /// its lifetime after registration and dispatches its managed delegates.
    /// </summary>
    public Plugin AddManagedPlugin(IManagedPlugin managedPlugin)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(managedPlugin);
        ArgumentException.ThrowIfNullOrWhiteSpace(managedPlugin.Name);
        var plugin = AddPlugin();
        try
        {
            plugin.CompleteManagedInitialization(managedPlugin);
            lock (_sync)
            {
                ThrowIfDisposedLocked();
                if (!_loaded.Contains(plugin))
                    throw new InvalidOperationException("Managed plugin was removed during initialization.");
                _configured.Add(new PluginEntry { Name = managedPlugin.Name, Plugin = plugin });
            }
            return plugin;
        }
        catch
        {
            Remove(plugin);
            plugin.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Allocates the plugin identity before native Init is called. The host can
    /// use it to populate AppFunc.PluginID and then call CompleteHostInitialization.
    /// </summary>
    public Plugin CreateEmbeddedPlugin(string pluginName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(pluginName);
        lock (_sync)
        {
            ThrowIfDisposedLocked();
            var plugin = AddPluginLocked();
            plugin.FileName = pluginName;
            plugin.IsSystemDefined = true;
            _configured.Add(new PluginEntry { Name = pluginName, Plugin = plugin });
            return plugin;
        }
    }

    public void Dispose()
    {
        Plugin[] snapshot;
        lock (_sync)
        {
            if (_disposed) return;
            _disposed = true;
            snapshot = _loaded.ToArray();
            _loaded.Clear();
            _ipLocalPlugin = null;
            _scriptFilePlugin = null;
            _commonFilePlugin = null;
            _decryptFilePlugin = null;
            _decryptLinePlugin = null;
            _conditionCommands.Clear();
            _actionCommands.Clear();
            foreach (var entry in _configured) entry.Plugin = null;
        }
        foreach (var plugin in snapshot) plugin.Dispose();
        GC.SuppressFinalize(this);
    }

    private void ThrowIfDisposed()
    {
        lock (_sync) ThrowIfDisposedLocked();
    }

    private void ThrowIfDisposedLocked()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(PluginManager));
    }
}
