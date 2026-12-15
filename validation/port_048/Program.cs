using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

var pointerSize = IntPtr.Size;
var script = Marshal.SizeOf<TScriptCmdParam>();
var memory = Marshal.SizeOf<TMemoryFunc>();
var list = Marshal.SizeOf<TListFunc>();
var strings = Marshal.SizeOf<TStringListFunc>();
var memStream = Marshal.SizeOf<TMemoryStreamFunc>();
var menu = Marshal.SizeOf<TMemuFunc>();
var ini = Marshal.SizeOf<TIniFileFunc>();
var magic = Marshal.SizeOf<TMagicACListFunc>();
var map = Marshal.SizeOf<TMapManagerFunc>();
var envir = Marshal.SizeOf<TEnvirnomentFunc>();
var engine = Marshal.SizeOf<TM2EngineFunc>();
var baseObj = Marshal.SizeOf<TBaseObjectFunc>();
var smart = Marshal.SizeOf<TSmartObjectFunc>();
var player = Marshal.SizeOf<TPlayObjectFunc>();
var dummy = Marshal.SizeOf<TDummyObjectFunc>();
var hero = Marshal.SizeOf<THeroObjectFunc>();
var npc = Marshal.SizeOf<TNormNpcFunc>();
var user = Marshal.SizeOf<TUserEngineFunc>();
var guildManager = Marshal.SizeOf<TGuildManagerFunc>();
var guild = Marshal.SizeOf<TGuildFunc>();
var app = Marshal.SizeOf<TAppFuncDef>();

// The Delphi M2Server project is Win32-only. Keep the managed declarations
// useful for inspection on x64, but only a 32-bit process may cross the native
// plug-in boundary.
Check(M2PluginAbi.NativePointerSize == 4, "M2 native pointer width");
Check(M2PluginAbi.AppFunctionPointerCount == 3003, "M2 AppFunc pointer slot count");
if (IntPtr.Size == M2PluginAbi.NativePointerSize)
{
    Check(app == M2PluginAbi.AppFunctionTableSize, $"Win32 TAppFuncDef: {app}");
    M2PluginAbi.EnsureSupportedProcessArchitecture();
}
else
{
    var rejectedArchitecture = false;
    try { M2PluginAbi.EnsureSupportedProcessArchitecture(); }
    catch (PlatformNotSupportedException) { rejectedArchitecture = true; }
    Check(rejectedArchitecture, "non-Win32 process must reject native M2 plug-ins");
}

Check(script == 34 * pointerSize, $"TScriptCmdParam: {script}");
Check(memory == 7 * pointerSize, $"TMemoryFunc: {memory}");
Check(list == 33 * pointerSize, $"TListFunc: {list}");
Check(strings == 48 * pointerSize, $"TStringListFunc: {strings}");
Check(memStream == 33 * pointerSize, $"TMemoryStreamFunc: {memStream}");
Check(menu == 46 * pointerSize, $"TMemuFunc: {menu}");
Check(ini == 40 * pointerSize, $"TIniFileFunc: {ini}");
Check(magic == 13 * pointerSize, $"TMagicACListFunc: {magic}");
Check(map == 42 * pointerSize, $"TMapManagerFunc: {map}");
Check(envir == 125 * pointerSize, $"TEnvirnomentFunc: {envir}");
Check(engine == 126 * pointerSize, $"TM2EngineFunc: {engine}");
Check(baseObj == 285 * pointerSize, $"TBaseObjectFunc: {baseObj}");
Check(smart == 203 * pointerSize, $"TSmartObjectFunc: {smart}");
Check(player == 259 * pointerSize, $"TPlayObjectFunc: {player}");
Check(dummy == 103 * pointerSize, $"TDummyObjectFunc: {dummy}");
Check(hero == 133 * pointerSize, $"THeroObjectFunc: {hero}");
Check(npc == 118 * pointerSize, $"TNormNpcFunc: {npc}");
Check(user == 153 * pointerSize, $"TUserEngineFunc: {user}");
Check(guildManager == 104 * pointerSize, $"TGuildManagerFunc: {guildManager}");
Check(guild == 131 * pointerSize, $"TGuildFunc: {guild}");
Check(Marshal.OffsetOf<TAppFuncDef>(nameof(TAppFuncDef.PluginID)).ToInt32() == 0, "PluginID offset");
Check(Marshal.OffsetOf<TAppFuncDef>(nameof(TAppFuncDef.Memory)).ToInt32() == pointerSize, "Memory offset");
Check(app == 3003 * pointerSize, $"TAppFuncDef: {app}");

// Exercise the managed bridge itself without manufacturing any Delphi object.
// AddressOf/Resolve are the only safe way for a managed host to retain or call
// a callback slot; a zero slot must be rejected before it reaches the marshaler.
var callbackCount = 0;
TNotifyEventEx callback = _ => callbackCount++;
if (IntPtr.Size == M2PluginAbi.NativePointerSize)
{
    var callbackAddress = M2PluginAbi.AddressOf(callback);
    Check(callbackAddress != IntPtr.Zero, "callback thunk address");
    var resolved = M2PluginAbi.Resolve<TNotifyEventEx>(callbackAddress);
    resolved(IntPtr.Zero);
    Check(callbackCount == 1, "resolved callback invocation");
    var rejectedNullSlot = false;
    try { _ = M2PluginAbi.Resolve<TNotifyEventEx>(IntPtr.Zero); }
    catch (InvalidOperationException) { rejectedNullSlot = true; }
    Check(rejectedNullSlot, "null callback slot must be rejected");
}
else
{
    var rejectedAddressOf = false;
    try { _ = M2PluginAbi.AddressOf(callback); }
    catch (PlatformNotSupportedException) { rejectedAddressOf = true; }
    Check(rejectedAddressOf, "non-Win32 process must reject callback thunk creation");
    var rejectedResolve = false;
    try { _ = M2PluginAbi.Resolve<TNotifyEventEx>((IntPtr)1); }
    catch (PlatformNotSupportedException) { rejectedResolve = true; }
    Check(rejectedResolve, "non-Win32 process must reject native callback resolution");
}

var opaqueValue = pointerSize == 8 ? unchecked((nuint)0x1234_5678_9ABC_DEF0UL) : (nuint)0x1234_5678U;
var opaqueHandle = M2PluginOpaqueHandles.FromAddress(opaqueValue);
Check(M2PluginOpaqueHandles.ToAddress(opaqueHandle) == opaqueValue, "opaque handle round-trip");
Console.WriteLine($"M2 PluginInterface managed projection passed ({pointerSize * 8}-bit): " +
    $"native ABI is Win32 with TAppFuncDef={M2PluginAbi.AppFunctionTableSize} bytes; " +
    "all 20 function-table sizes, callback bridge, and opaque handle checks passed.");
