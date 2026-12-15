using System;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>
/// Managed declarations for RunGatePluginInterface.pas. The plug-in ABI is explicitly Win32:
/// Delphi uses stdcall callbacks and 32-bit pointers, and the host project targets Win32.
/// Address fields are UInt32 rather than IntPtr so the declared tables keep their 32-bit layout
/// when inspected by a 64-bit build. Bind() refuses to call them outside a 32-bit process.
/// </summary>
public static class RunGatePluginAbi
{
    public const int PointerSize = 4;
    public const int ListFuncSize = 132;
    public const int MenuFuncSize = 152;
    public const int ClientContextFuncSize = 256;
    public const int RunGateFuncSize = 348;
    public const int AppFuncDefSize = 4892;
    public const int ListFuncOffset = 4;
    public const int MenuFuncOffset = 136;
    public const int ClientContextFuncOffset = 288;
    public const int RunGateFuncOffset = 544;
    public const int AppReservedOffset = 892;

    public static T Resolve<T>(uint address) where T : Delegate
    {
        if (IntPtr.Size != PointerSize)
            throw new PlatformNotSupportedException("The Delphi RunGate plug-in ABI is Win32-only.");
        if (address == 0) throw new InvalidOperationException("The plug-in function slot is null.");
        return Marshal.GetDelegateForFunctionPointer<T>(new IntPtr(unchecked((int)address)));
    }

    public static uint AddressOf(IntPtr functionPointer)
    {
        if (IntPtr.Size != PointerSize)
            throw new PlatformNotSupportedException("The Delphi RunGate plug-in ABI is Win32-only.");
        return unchecked((uint)functionPointer.ToInt32());
    }
}

// Delphi aliases _TObject, _TMenuItem, _TList and _TClientContext are opaque object pointers.
// Native classes must never cross into managed code as actual CLR object references.
public static class RunGatePluginOpaqueHandles
{
    public static IntPtr ToPointer(uint value) => new(unchecked((int)value));
    public static uint FromPointer(IntPtr value)
    {
        if (IntPtr.Size != RunGatePluginAbi.PointerSize)
            throw new PlatformNotSupportedException("Opaque Delphi plug-in handles are 32-bit.");
        return unchecked((uint)value.ToInt32());
    }
}

[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TNotifyEventEx(IntPtr sender);

[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate IntPtr TList_Create();
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TList_Free(IntPtr list);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TList_Count(IntPtr list);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TList_Clear(IntPtr list);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TList_Add(IntPtr list, IntPtr item);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TList_Insert(IntPtr list, int index, IntPtr item);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TList_Remove(IntPtr list, IntPtr item);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TList_Delete(IntPtr list, int index);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate IntPtr TList_GetItem(IntPtr list, int index);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TList_SetItem(IntPtr list, int index, IntPtr item);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TList_IndexOf(IntPtr list, IntPtr item);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TList_Exchange(IntPtr list, int index1, int index2);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TList_CopyTo(IntPtr source, IntPtr dest);

[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TMenu_Count(IntPtr menuItem);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate IntPtr TMenu_GetItems(IntPtr menuItem, int index);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate IntPtr TMenu_Add(int plugId, IntPtr menuItem, IntPtr caption, int tag, IntPtr onClick);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate IntPtr TMenu_Insert(int plugId, IntPtr menuItem, int index, IntPtr caption, int tag, IntPtr onClick);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TMenu_GetCaption(IntPtr menuItem, IntPtr dest, ref uint destLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TMenu_SetCaption(IntPtr menuItem, IntPtr caption);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TMenu_GetEnabled(IntPtr menuItem);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TMenu_SetEnabled(IntPtr menuItem, int enabled);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TMenu_GetVisable(IntPtr menuItem);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TMenu_SetVisable(IntPtr menuItem, int visible);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TMenu_GetChecked(IntPtr menuItem);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TMenu_SetChecked(IntPtr menuItem, int value);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TMenu_GetRadioItem(IntPtr menuItem);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TMenu_SetRadioItem(IntPtr menuItem, int value);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TMenu_GetGroupIndex(IntPtr menuItem);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TMenu_SetGroupIndex(IntPtr menuItem, int value);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TMenu_GetTag(IntPtr menuItem);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TMenu_SetTag(IntPtr menuItem, int value);

[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TClientContext_GetContextID(IntPtr context);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate uint TClientContext_GetIPValue(IntPtr context);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TClientContext_GetIpAddr(IntPtr context, IntPtr dest, ref uint destLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate ushort TClientContext_GetPort(IntPtr context);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TClientContext_IsOldClient(IntPtr context);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TClientContext_IsLoginNotice(IntPtr context);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TClientContext_IsPlayGame(IntPtr context);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate long TClientContext_GetRecogId(IntPtr context);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TClientContext_GetAccount(IntPtr context, IntPtr dest, ref uint destLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TClientContext_GetChrName(IntPtr context, IntPtr dest, ref uint destLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TClientContext_GetMachineID(IntPtr context, IntPtr dest, ref uint destLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate byte TClientContext_GetJob(IntPtr context);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TClientContext_GetMoveSpeed(IntPtr context);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TClientContext_GetAttackSpeed(IntPtr context);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TClientContext_GetSpellSpeed(IntPtr context);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TClientContext_SendToClientMsg(IntPtr context, IntPtr message, IntPtr addData, int addDataLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TClientContext_SendToM2ServerMsg(IntPtr context, IntPtr message, IntPtr addData, int addDataLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TClientContext_SendToClientMsg_Ex(IntPtr context, IntPtr sendData, int sendLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TClientContext_SendToM2ServerMsg_Ex(IntPtr context, IntPtr sendData, int sendLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TClientContext_Close(IntPtr context);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TClientContext_IsWaitClose(IntPtr context);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TClientContext_LockUser(IntPtr context, int lockTime);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TClientContext_IsSendClientDllComplete(IntPtr context);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate uint TClientContext_GetSendClientDllTick(IntPtr context);

[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TRunGate_GetAppPath(IntPtr dest, ref uint destLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TRunGate_GetAppFileName(IntPtr dest, ref uint destLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TRunGate_GetPluginPath(IntPtr dest, ref uint destLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TRunGate_GetPluginFileName(IntPtr dest, ref uint destLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TRunGate_AddMainLogMsg(IntPtr msg, int level);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TRunGate_EncodeMessage(IntPtr message, IntPtr dest, ref uint destLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TRunGate_DecodeMessage(IntPtr src, uint srcLen, IntPtr message);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TRunGate_EncodeBuffer(IntPtr src, uint srcLen, IntPtr dest, ref uint destLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TRunGate_DecodeBuffer(IntPtr src, uint srcLen, IntPtr dest, ref uint destLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TRunGate_ZLibEncodeBuffer(IntPtr src, uint srcLen, IntPtr dest, ref uint destLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TRunGate_ZLibDecodeBuffer(IntPtr src, uint srcLen, IntPtr dest, ref uint destLen);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate int TRunGate_GetOnlineContextList(IntPtr list);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TRunGate_AddTempBlockIP(IntPtr ip);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TRunGate_AddBlockIP(IntPtr ip);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TRunGate_AddTempBlockMac(IntPtr mac);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TRunGate_AddBlockMac(IntPtr mac);
[UnmanagedFunctionPointer(CallingConvention.StdCall)] public delegate void TRunGate_NotifyClientDllReload();

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public unsafe struct TListFunc
{
    public uint Create, Free, Count, Clear, Add, Insert, Remove, Delete, GetItem, SetItem, IndexOf, Exchange, CopyTo;
    public fixed uint Reserved[20];
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public unsafe struct TMemuFunc
{
    public uint Count, GetItems, Add, Insert, GetCaption, SetCaption, GetEnabled, SetEnabled;
    public uint GetVisable, SetVisable, GetChecked, SetChecked, GetRadioItem, SetRadioItem;
    public uint GetGroupIndex, SetGroupIndex, GetTag, SetTag;
    public fixed uint Reserved[20];
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public unsafe struct TClientContextFunc
{
    public uint GetContextID, GetIPValue, GetIpAddr, GetPort, IsOldClient, IsLoginNotice, IsPlayGame;
    public uint GetRecogId, GetAccount, GetChrName, GetMachineID, GetJob, GetMoveSpeed, GetAttackSpeed, GetSpellSpeed;
    public uint SendToClientMsg, SendToM2ServerMsg, SendToClientMsg_Ex, SendToM2ServerMsg_Ex;
    public uint Close, IsWaitClose, LockUser, IsSendClientDllComplete, GetSendClientDllTick;
    public fixed uint Reserved[40];
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public unsafe struct TRunGateFunc
{
    public uint GetAppPath, GetAppFileName, GetPluginPath, GetPluginFileName, AddMainLogMsg;
    public uint EncodeMessage, DecodeMessage, EncodeBuffer, DecodeBuffer, ZLibEncodeBuffer, ZLibDecodeBuffer;
    public uint GetOnlineContextList, AddTempBlockIP, AddBlockIP, AddTempBlockMac, AddBlockMac, NotifyClientDllReload;
    public fixed uint Reserved[70];
}

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public unsafe struct TAppFuncDef
{
    public int PluginID;
    public TListFunc List;
    public TMemuFunc Menu;
    public TClientContextFunc Context;
    public TRunGateFunc RunGate;
    public fixed uint Reserved[1000];
}

/// <summary>
/// Typed callable view over Delphi's raw function-address tables. This layer is intentionally
/// Win32-only; ANSI pointers remain caller-owned unmanaged buffers to preserve Delphi ABI.
/// </summary>
public sealed class RunGatePluginApi
{
    private readonly object _callbackLock = new();
    private readonly System.Collections.Generic.List<Delegate> _menuCallbacks = new();

    public TAppFuncDef Definition { get; }
    public TListApi List { get; }
    public TMenuApi Menu { get; }
    public TClientContextApi Context { get; }
    public TRunGateApi RunGate { get; }

    public RunGatePluginApi(in TAppFuncDef definition)
    {
        if (IntPtr.Size != 4)
            throw new PlatformNotSupportedException("RunGatePluginInterface is a Win32 stdcall plug-in ABI.");
        Definition = definition;
        List = new TListApi(definition.List);
        Menu = new TMenuApi(definition.Menu, RootMenuCallback);
        Context = new TClientContextApi(definition.Context);
        RunGate = new TRunGateApi(definition.RunGate);
    }

    private void RootMenuCallback(Delegate callback)
    {
        lock (_callbackLock) _menuCallbacks.Add(callback);
    }

    /// <summary>Call only after the host has removed every menu created with this API.</summary>
    public void ReleaseMenuCallbackRoots()
    {
        lock (_callbackLock) _menuCallbacks.Clear();
    }
}

public readonly unsafe struct TListApi
{
    private readonly TListFunc _f;
    internal TListApi(TListFunc f) => _f = f;
    private T Get<T>(uint address) where T : Delegate => RunGatePluginAbi.Resolve<T>(address);
    public IntPtr Create() => Get<TList_Create>(_f.Create)();
    public void Free(IntPtr list) => Get<TList_Free>(_f.Free)(list);
    public int Count(IntPtr list) => Get<TList_Count>(_f.Count)(list);
    public void Clear(IntPtr list) => Get<TList_Clear>(_f.Clear)(list);
    public void Add(IntPtr list, IntPtr item) => Get<TList_Add>(_f.Add)(list, item);
    public void Insert(IntPtr list, int index, IntPtr item) => Get<TList_Insert>(_f.Insert)(list, index, item);
    public void Remove(IntPtr list, IntPtr item) => Get<TList_Remove>(_f.Remove)(list, item);
    public void Delete(IntPtr list, int index) => Get<TList_Delete>(_f.Delete)(list, index);
    public IntPtr GetItem(IntPtr list, int index) => Get<TList_GetItem>(_f.GetItem)(list, index);
    public void SetItem(IntPtr list, int index, IntPtr item) => Get<TList_SetItem>(_f.SetItem)(list, index, item);
    public int IndexOf(IntPtr list, IntPtr item) => Get<TList_IndexOf>(_f.IndexOf)(list, item);
    public void Exchange(IntPtr list, int index1, int index2) => Get<TList_Exchange>(_f.Exchange)(list, index1, index2);
    public void CopyTo(IntPtr source, IntPtr dest) => Get<TList_CopyTo>(_f.CopyTo)(source, dest);
}

public readonly unsafe struct TMenuApi
{
    private readonly TMemuFunc _f;
    private readonly Action<Delegate> _rootCallback;
    internal TMenuApi(TMemuFunc f, Action<Delegate> rootCallback) { _f = f; _rootCallback = rootCallback; }
    private T Get<T>(uint address) where T : Delegate => RunGatePluginAbi.Resolve<T>(address);
    public int Count(IntPtr menu) => Get<TMenu_Count>(_f.Count)(menu);
    public IntPtr GetItems(IntPtr menu, int index) => Get<TMenu_GetItems>(_f.GetItems)(menu, index);
    public IntPtr Add(int plugId, IntPtr menu, IntPtr caption, int tag, TNotifyEventEx? click)
    {
        IntPtr callback = PinCallback(click);
        return Get<TMenu_Add>(_f.Add)(plugId, menu, caption, tag, callback);
    }
    public IntPtr Insert(int plugId, IntPtr menu, int index, IntPtr caption, int tag, TNotifyEventEx? click)
    {
        IntPtr callback = PinCallback(click);
        return Get<TMenu_Insert>(_f.Insert)(plugId, menu, index, caption, tag, callback);
    }
    private IntPtr PinCallback(TNotifyEventEx? click)
    {
        if (click is null) return IntPtr.Zero;
        _rootCallback(click);
        return Marshal.GetFunctionPointerForDelegate(click);
    }
    public bool GetCaption(IntPtr menu, IntPtr dest, ref uint destLen) => Get<TMenu_GetCaption>(_f.GetCaption)(menu, dest, ref destLen) != 0;
    public void SetCaption(IntPtr menu, IntPtr caption) => Get<TMenu_SetCaption>(_f.SetCaption)(menu, caption);
    public bool GetEnabled(IntPtr menu) => Get<TMenu_GetEnabled>(_f.GetEnabled)(menu) != 0;
    public void SetEnabled(IntPtr menu, bool value) => Get<TMenu_SetEnabled>(_f.SetEnabled)(menu, value ? 1 : 0);
    public bool GetVisable(IntPtr menu) => Get<TMenu_GetVisable>(_f.GetVisable)(menu) != 0;
    public void SetVisable(IntPtr menu, bool value) => Get<TMenu_SetVisable>(_f.SetVisable)(menu, value ? 1 : 0);
    public bool GetChecked(IntPtr menu) => Get<TMenu_GetChecked>(_f.GetChecked)(menu) != 0;
    public void SetChecked(IntPtr menu, bool value) => Get<TMenu_SetChecked>(_f.SetChecked)(menu, value ? 1 : 0);
    public bool GetRadioItem(IntPtr menu) => Get<TMenu_GetRadioItem>(_f.GetRadioItem)(menu) != 0;
    public void SetRadioItem(IntPtr menu, bool value) => Get<TMenu_SetRadioItem>(_f.SetRadioItem)(menu, value ? 1 : 0);
    public int GetGroupIndex(IntPtr menu) => Get<TMenu_GetGroupIndex>(_f.GetGroupIndex)(menu);
    public void SetGroupIndex(IntPtr menu, int value) => Get<TMenu_SetGroupIndex>(_f.SetGroupIndex)(menu, value);
    public int GetTag(IntPtr menu) => Get<TMenu_GetTag>(_f.GetTag)(menu);
    public void SetTag(IntPtr menu, int value) => Get<TMenu_SetTag>(_f.SetTag)(menu, value);
}

public readonly unsafe struct TClientContextApi
{
    private readonly TClientContextFunc _f;
    internal TClientContextApi(TClientContextFunc f) => _f = f;
    private T Get<T>(uint address) where T : Delegate => RunGatePluginAbi.Resolve<T>(address);
    public int GetContextID(IntPtr context) => Get<TClientContext_GetContextID>(_f.GetContextID)(context);
    public uint GetIPValue(IntPtr context) => Get<TClientContext_GetIPValue>(_f.GetIPValue)(context);
    public bool GetIpAddr(IntPtr context, IntPtr dest, ref uint len) => Get<TClientContext_GetIpAddr>(_f.GetIpAddr)(context, dest, ref len) != 0;
    public ushort GetPort(IntPtr context) => Get<TClientContext_GetPort>(_f.GetPort)(context);
    public bool IsOldClient(IntPtr context) => Get<TClientContext_IsOldClient>(_f.IsOldClient)(context) != 0;
    public bool IsLoginNotice(IntPtr context) => Get<TClientContext_IsLoginNotice>(_f.IsLoginNotice)(context) != 0;
    public bool IsPlayGame(IntPtr context) => Get<TClientContext_IsPlayGame>(_f.IsPlayGame)(context) != 0;
    public long GetRecogId(IntPtr context) => Get<TClientContext_GetRecogId>(_f.GetRecogId)(context);
    public bool GetAccount(IntPtr context, IntPtr dest, ref uint len) => Get<TClientContext_GetAccount>(_f.GetAccount)(context, dest, ref len) != 0;
    public bool GetChrName(IntPtr context, IntPtr dest, ref uint len) => Get<TClientContext_GetChrName>(_f.GetChrName)(context, dest, ref len) != 0;
    public bool GetMachineID(IntPtr context, IntPtr dest, ref uint len) => Get<TClientContext_GetMachineID>(_f.GetMachineID)(context, dest, ref len) != 0;
    public byte GetJob(IntPtr context) => Get<TClientContext_GetJob>(_f.GetJob)(context);
    public int GetMoveSpeed(IntPtr context) => Get<TClientContext_GetMoveSpeed>(_f.GetMoveSpeed)(context);
    public int GetAttackSpeed(IntPtr context) => Get<TClientContext_GetAttackSpeed>(_f.GetAttackSpeed)(context);
    public int GetSpellSpeed(IntPtr context) => Get<TClientContext_GetSpellSpeed>(_f.GetSpellSpeed)(context);
    public void SendToClientMsg(IntPtr context, IntPtr msg, IntPtr data, int length) => Get<TClientContext_SendToClientMsg>(_f.SendToClientMsg)(context, msg, data, length);
    public void SendToM2ServerMsg(IntPtr context, IntPtr msg, IntPtr data, int length) => Get<TClientContext_SendToM2ServerMsg>(_f.SendToM2ServerMsg)(context, msg, data, length);
    public void SendToClientMsgEx(IntPtr context, IntPtr data, int length) => Get<TClientContext_SendToClientMsg_Ex>(_f.SendToClientMsg_Ex)(context, data, length);
    public void SendToM2ServerMsgEx(IntPtr context, IntPtr data, int length) => Get<TClientContext_SendToM2ServerMsg_Ex>(_f.SendToM2ServerMsg_Ex)(context, data, length);
    public void Close(IntPtr context) => Get<TClientContext_Close>(_f.Close)(context);
    public bool IsWaitClose(IntPtr context) => Get<TClientContext_IsWaitClose>(_f.IsWaitClose)(context) != 0;
    public void LockUser(IntPtr context, int time) => Get<TClientContext_LockUser>(_f.LockUser)(context, time);
    public bool IsSendClientDllComplete(IntPtr context) => Get<TClientContext_IsSendClientDllComplete>(_f.IsSendClientDllComplete)(context) != 0;
    public uint GetSendClientDllTick(IntPtr context) => Get<TClientContext_GetSendClientDllTick>(_f.GetSendClientDllTick)(context);
}

public readonly unsafe struct TRunGateApi
{
    private readonly TRunGateFunc _f;
    internal TRunGateApi(TRunGateFunc f) => _f = f;
    private T Get<T>(uint address) where T : Delegate => RunGatePluginAbi.Resolve<T>(address);
    public bool GetAppPath(IntPtr dest, ref uint len) => Get<TRunGate_GetAppPath>(_f.GetAppPath)(dest, ref len) != 0;
    public bool GetAppFileName(IntPtr dest, ref uint len) => Get<TRunGate_GetAppFileName>(_f.GetAppFileName)(dest, ref len) != 0;
    public bool GetPluginPath(IntPtr dest, ref uint len) => Get<TRunGate_GetPluginPath>(_f.GetPluginPath)(dest, ref len) != 0;
    public bool GetPluginFileName(IntPtr dest, ref uint len) => Get<TRunGate_GetPluginFileName>(_f.GetPluginFileName)(dest, ref len) != 0;
    public void AddMainLogMsg(IntPtr message, int level) => Get<TRunGate_AddMainLogMsg>(_f.AddMainLogMsg)(message, level);
    public bool EncodeMessage(IntPtr msg, IntPtr dest, ref uint len) => Get<TRunGate_EncodeMessage>(_f.EncodeMessage)(msg, dest, ref len) != 0;
    public bool DecodeMessage(IntPtr src, uint length, IntPtr msg) => Get<TRunGate_DecodeMessage>(_f.DecodeMessage)(src, length, msg) != 0;
    public bool EncodeBuffer(IntPtr src, uint length, IntPtr dest, ref uint destLen) => Get<TRunGate_EncodeBuffer>(_f.EncodeBuffer)(src, length, dest, ref destLen) != 0;
    public bool DecodeBuffer(IntPtr src, uint length, IntPtr dest, ref uint destLen) => Get<TRunGate_DecodeBuffer>(_f.DecodeBuffer)(src, length, dest, ref destLen) != 0;
    public bool ZLibEncodeBuffer(IntPtr src, uint length, IntPtr dest, ref uint destLen) => Get<TRunGate_ZLibEncodeBuffer>(_f.ZLibEncodeBuffer)(src, length, dest, ref destLen) != 0;
    public bool ZLibDecodeBuffer(IntPtr src, uint length, IntPtr dest, ref uint destLen) => Get<TRunGate_ZLibDecodeBuffer>(_f.ZLibDecodeBuffer)(src, length, dest, ref destLen) != 0;
    public int GetOnlineContextList(IntPtr list) => Get<TRunGate_GetOnlineContextList>(_f.GetOnlineContextList)(list);
    public void AddTempBlockIP(IntPtr ip) => Get<TRunGate_AddTempBlockIP>(_f.AddTempBlockIP)(ip);
    public void AddBlockIP(IntPtr ip) => Get<TRunGate_AddBlockIP>(_f.AddBlockIP)(ip);
    public void AddTempBlockMac(IntPtr mac) => Get<TRunGate_AddTempBlockMac>(_f.AddTempBlockMac)(mac);
    public void AddBlockMac(IntPtr mac) => Get<TRunGate_AddBlockMac>(_f.AddBlockMac)(mac);
    public void NotifyClientDllReload() => Get<TRunGate_NotifyClientDllReload>(_f.NotifyClientDllReload)();
}
