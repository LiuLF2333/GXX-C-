// ABI declarations ported from GameOfGeeM2/M2Engine/VMProtectSDK.pas.
// These imports call the vendor's real SDK exports. No protection, licensing,
// debugger-detection, activation, or decryption logic is implemented here.

using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.M2Engine;

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TVMProtectDate
{
    public ushort wYear;
    public byte bMonth;
    public byte bDay;
}

/// <summary>
/// Packed VMProtect serial-number data record. Delphi WideChar is UTF-16 (2 bytes)
/// in the supported Windows compiler; the two fixed buffers therefore occupy 512
/// bytes each. The complete record is 1296 bytes with Pack=1.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 1296)]
public unsafe struct TVMProtectSerialNumberData
{
    public uint nState;
    public fixed char wUserName[256];
    public fixed char wEMail[256];
    public TVMProtectDate dtExpire;
    public TVMProtectDate dtMaxBuild;
    public uint bRunningTime;
    public byte nUserDataLength;
    public fixed byte bUserData[255];
}

/// <summary>VMProtect licensing state bits from the vendor SDK.</summary>
public static class VMProtectSerialState
{
    public const uint SERIAL_STATE_SUCCESS = 0;
    public const uint SERIAL_STATE_FLAG_CORRUPTED = 0x00000001;
    public const uint SERIAL_STATE_FLAG_INVALID = 0x00000002;
    public const uint SERIAL_STATE_FLAG_BLACKLISTED = 0x00000004;
    public const uint SERIAL_STATE_FLAG_DATE_EXPIRED = 0x00000008;
    public const uint SERIAL_STATE_FLAG_RUNNING_TIME_OVER = 0x00000010;
    public const uint SERIAL_STATE_FLAG_BAD_HWID = 0x00000020;
    public const uint SERIAL_STATE_FLAG_MAX_BUILD_EXPIRED = 0x00000040;
}

/// <summary>Activation result codes from the vendor SDK.</summary>
public static class VMProtectActivationResult
{
    public const int ACTIVATION_OK = 0;
    public const int ACTIVATION_SMALL_BUFFER = 1;
    public const int ACTIVATION_NO_CONNECTION = 2;
    public const int ACTIVATION_BAD_REPLY = 3;
    public const int ACTIVATION_BANNED = 4;
    public const int ACTIVATION_CORRUPTED = 5;
    public const int ACTIVATION_BAD_CODE = 6;
    public const int ACTIVATION_ALREADY_USED = 7;
    public const int ACTIVATION_SERIAL_UNKNOWN = 8;
    public const int ACTIVATION_EXPIRED = 9;
    public const int ACTIVATION_NOT_AVAILABLE = 10;
}

/// <summary>
/// Exact Win32 VMProtectSDK32.dll imports. Use the matching class for the
/// process architecture; the original Delphi unit selected this DLL under WIN32.
/// PAnsiChar/PWideChar/Pointer are represented as raw pointers to retain the SDK ABI.
/// </summary>
public static unsafe class VMProtectSDK32
{
    public const string LibraryName = "VMProtectSDK32.dll";
    private const CallingConvention Convention = CallingConvention.StdCall;

    [DllImport(LibraryName, EntryPoint = "VMProtectBegin", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBegin(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "VMProtectBeginVirtualization", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginVirtualization(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "VMProtectBeginMutation", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginMutation(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "VMProtectBeginUltra", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginUltra(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "VMProtectBeginVirtualizationLockByKey", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginVirtualizationLockByKey(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "VMProtectBeginUltraLockByKey", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginUltraLockByKey(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "VMProtectEnd", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectEnd();

    [DllImport(LibraryName, EntryPoint = "VMProtectIsProtected", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectIsProtected();
    [DllImport(LibraryName, EntryPoint = "VMProtectIsDebuggerPresent", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectIsDebuggerPresent([MarshalAs(UnmanagedType.I1)] bool checkKernelMode);
    [DllImport(LibraryName, EntryPoint = "VMProtectIsVirtualMachinePresent", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectIsVirtualMachinePresent();
    [DllImport(LibraryName, EntryPoint = "VMProtectIsValidImageCRC", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectIsValidImageCRC();
    [DllImport(LibraryName, EntryPoint = "VMProtectDecryptStringA", ExactSpelling = true, CallingConvention = Convention)] public static extern byte* VMProtectDecryptStringA(byte* value);
    [DllImport(LibraryName, EntryPoint = "VMProtectDecryptStringW", ExactSpelling = true, CallingConvention = Convention)] public static extern char* VMProtectDecryptStringW(char* value);
    [DllImport(LibraryName, EntryPoint = "VMProtectFreeString", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectFreeString(nint value);

    [DllImport(LibraryName, EntryPoint = "VMProtectSetSerialNumber", ExactSpelling = true, CallingConvention = Convention)] public static extern uint VMProtectSetSerialNumber(byte* serialNumber);
    [DllImport(LibraryName, EntryPoint = "VMProtectGetSerialNumberState", ExactSpelling = true, CallingConvention = Convention)] public static extern uint VMProtectGetSerialNumberState();
    [DllImport(LibraryName, EntryPoint = "VMProtectGetSerialNumberData", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectGetSerialNumberData(nint data, int dataSize);
    [DllImport(LibraryName, EntryPoint = "VMProtectGetCurrentHWID", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectGetCurrentHWID(byte* buffer, int bufferLen);

    [DllImport(LibraryName, EntryPoint = "VMProtectActivateLicense", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectActivateLicense(byte* activationCode, byte* buffer, int bufferLen);
    [DllImport(LibraryName, EntryPoint = "VMProtectDeactivateLicense", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectDeactivateLicense(byte* serialNumber);
    [DllImport(LibraryName, EntryPoint = "VMProtectGetOfflineActivationString", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectGetOfflineActivationString(byte* activationCode, byte* buffer, int bufferLen);
    [DllImport(LibraryName, EntryPoint = "VMProtectGetOfflineDeactivationString", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectGetOfflineDeactivationString(byte* serialNumber, byte* buffer, int bufferLen);
}

/// <summary>Exact Win64 VMProtectSDK64.dll imports selected by the original WIN64 branch.</summary>
public static unsafe class VMProtectSDK64
{
    public const string LibraryName = "VMProtectSDK64.dll";
    private const CallingConvention Convention = CallingConvention.StdCall;

    [DllImport(LibraryName, EntryPoint = "VMProtectBegin", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBegin(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "VMProtectBeginVirtualization", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginVirtualization(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "VMProtectBeginMutation", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginMutation(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "VMProtectBeginUltra", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginUltra(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "VMProtectBeginVirtualizationLockByKey", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginVirtualizationLockByKey(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "VMProtectBeginUltraLockByKey", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginUltraLockByKey(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "VMProtectEnd", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectEnd();

    [DllImport(LibraryName, EntryPoint = "VMProtectIsProtected", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectIsProtected();
    [DllImport(LibraryName, EntryPoint = "VMProtectIsDebuggerPresent", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectIsDebuggerPresent([MarshalAs(UnmanagedType.I1)] bool checkKernelMode);
    [DllImport(LibraryName, EntryPoint = "VMProtectIsVirtualMachinePresent", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectIsVirtualMachinePresent();
    [DllImport(LibraryName, EntryPoint = "VMProtectIsValidImageCRC", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectIsValidImageCRC();
    [DllImport(LibraryName, EntryPoint = "VMProtectDecryptStringA", ExactSpelling = true, CallingConvention = Convention)] public static extern byte* VMProtectDecryptStringA(byte* value);
    [DllImport(LibraryName, EntryPoint = "VMProtectDecryptStringW", ExactSpelling = true, CallingConvention = Convention)] public static extern char* VMProtectDecryptStringW(char* value);
    [DllImport(LibraryName, EntryPoint = "VMProtectFreeString", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectFreeString(nint value);

    [DllImport(LibraryName, EntryPoint = "VMProtectSetSerialNumber", ExactSpelling = true, CallingConvention = Convention)] public static extern uint VMProtectSetSerialNumber(byte* serialNumber);
    [DllImport(LibraryName, EntryPoint = "VMProtectGetSerialNumberState", ExactSpelling = true, CallingConvention = Convention)] public static extern uint VMProtectGetSerialNumberState();
    [DllImport(LibraryName, EntryPoint = "VMProtectGetSerialNumberData", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectGetSerialNumberData(nint data, int dataSize);
    [DllImport(LibraryName, EntryPoint = "VMProtectGetCurrentHWID", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectGetCurrentHWID(byte* buffer, int bufferLen);

    [DllImport(LibraryName, EntryPoint = "VMProtectActivateLicense", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectActivateLicense(byte* activationCode, byte* buffer, int bufferLen);
    [DllImport(LibraryName, EntryPoint = "VMProtectDeactivateLicense", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectDeactivateLicense(byte* serialNumber);
    [DllImport(LibraryName, EntryPoint = "VMProtectGetOfflineActivationString", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectGetOfflineActivationString(byte* activationCode, byte* buffer, int bufferLen);
    [DllImport(LibraryName, EntryPoint = "VMProtectGetOfflineDeactivationString", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectGetOfflineDeactivationString(byte* serialNumber, byte* buffer, int bufferLen);
}

/// <summary>
/// macOS cdecl imports from the DARWIN branch. The vendor library must be supplied
/// by the application as libVMProtectSDK.dylib; the original unit linked it statically.
/// </summary>
public static unsafe class VMProtectSDKMacOS
{
    public const string LibraryName = "libVMProtectSDK.dylib";
    private const CallingConvention Convention = CallingConvention.Cdecl;

    [DllImport(LibraryName, EntryPoint = "_VMProtectBegin", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBegin(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "_VMProtectBeginVirtualization", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginVirtualization(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "_VMProtectBeginMutation", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginMutation(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "_VMProtectBeginUltra", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginUltra(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "_VMProtectBeginVirtualizationLockByKey", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginVirtualizationLockByKey(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "_VMProtectBeginUltraLockByKey", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectBeginUltraLockByKey(byte* markerName);
    [DllImport(LibraryName, EntryPoint = "_VMProtectEnd", ExactSpelling = true, CallingConvention = Convention)] public static extern void VMProtectEnd();

    [DllImport(LibraryName, EntryPoint = "_VMProtectIsProtected", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectIsProtected();
    [DllImport(LibraryName, EntryPoint = "_VMProtectIsDebuggerPresent", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectIsDebuggerPresent([MarshalAs(UnmanagedType.I1)] bool checkKernelMode);
    [DllImport(LibraryName, EntryPoint = "_VMProtectIsVirtualMachinePresent", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectIsVirtualMachinePresent();
    [DllImport(LibraryName, EntryPoint = "_VMProtectIsValidImageCRC", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectIsValidImageCRC();
    [DllImport(LibraryName, EntryPoint = "_VMProtectDecryptStringA", ExactSpelling = true, CallingConvention = Convention)] public static extern byte* VMProtectDecryptStringA(byte* value);
    [DllImport(LibraryName, EntryPoint = "_VMProtectDecryptStringW", ExactSpelling = true, CallingConvention = Convention)] public static extern char* VMProtectDecryptStringW(char* value);
    [DllImport(LibraryName, EntryPoint = "_VMProtectFreeString", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectFreeString(nint value);

    [DllImport(LibraryName, EntryPoint = "_VMProtectSetSerialNumber", ExactSpelling = true, CallingConvention = Convention)] public static extern uint VMProtectSetSerialNumber(byte* serialNumber);
    [DllImport(LibraryName, EntryPoint = "_VMProtectGetSerialNumberState", ExactSpelling = true, CallingConvention = Convention)] public static extern uint VMProtectGetSerialNumberState();
    [DllImport(LibraryName, EntryPoint = "_VMProtectGetSerialNumberData", ExactSpelling = true, CallingConvention = Convention)] [return: MarshalAs(UnmanagedType.I1)] public static extern bool VMProtectGetSerialNumberData(nint data, int dataSize);
    [DllImport(LibraryName, EntryPoint = "_VMProtectGetCurrentHWID", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectGetCurrentHWID(byte* buffer, int bufferLen);

    [DllImport(LibraryName, EntryPoint = "_VMProtectActivateLicense", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectActivateLicense(byte* activationCode, byte* buffer, int bufferLen);
    [DllImport(LibraryName, EntryPoint = "_VMProtectDeactivateLicense", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectDeactivateLicense(byte* serialNumber);
    [DllImport(LibraryName, EntryPoint = "_VMProtectGetOfflineActivationString", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectGetOfflineActivationString(byte* activationCode, byte* buffer, int bufferLen);
    [DllImport(LibraryName, EntryPoint = "_VMProtectGetOfflineDeactivationString", ExactSpelling = true, CallingConvention = Convention)] public static extern int VMProtectGetOfflineDeactivationString(byte* serialNumber, byte* buffer, int bufferLen);
}
