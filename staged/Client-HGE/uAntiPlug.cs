using System;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>Windows LUID, matching the Win32 LUID field order.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct AntiPlugLuid
{
    public uint LowPart;
    public int HighPart;
}

/// <summary>The single privilege entry used by TOKEN_PRIVILEGES.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct AntiPlugLuidAndAttributes
{
    public AntiPlugLuid Luid;
    public uint Attributes;
}

/// <summary>One-entry TOKEN_PRIVILEGES layout used by EnableDebugPrivilege.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct AntiPlugTokenPrivileges
{
    public uint PrivilegeCount;
    public AntiPlugLuidAndAttributes Privileges;
}

/// <summary>
/// Boundary for the Windows token APIs used by the legacy unit. This allows callers to test
/// privilege setup without requiring an elevated Windows process.
/// </summary>
public interface IAntiPlugPrivilegeApi
{
    nint GetCurrentProcess();
    bool OpenProcessToken(nint process, uint desiredAccess, out nint token);
    bool LookupPrivilegeValue(string? systemName, string privilegeName, out AntiPlugLuid luid);
    bool AdjustTokenPrivileges(nint token, bool disableAllPrivileges, AntiPlugTokenPrivileges newState,
        uint previousStateBufferLength, out AntiPlugTokenPrivileges previousState, out uint returnLength);
    bool CloseHandle(nint handle);
}

/// <summary>
/// Managed port of Client-HGE/uAntiPlug.pas. Despite the unit name, the sole active routine
/// enables SeDebugPrivilege for the current process; the injected anti-cheat DLL protocol lives
/// in other Client-HGE units.
/// </summary>
public static class AntiPlugPrivilege
{
    public const uint TokenQuery = 0x0008;
    public const uint TokenAdjustPrivileges = 0x0020;
    public const uint SePrivilegeEnabled = 0x0002;
    public const string DebugPrivilegeName = "SeDebugPrivilege";

    /// <summary>Attempts to enable SeDebugPrivilege through the native Windows token APIs.</summary>
    public static bool EnableDebugPrivilege() => EnableDebugPrivilege(Win32AntiPlugPrivilegeApi.Instance);

    /// <summary>
    /// Attempts to enable SeDebugPrivilege. The result follows the Delphi routine's API-return
    /// rule: success is the AdjustTokenPrivileges BOOL result; ERROR_NOT_ALL_ASSIGNED is not
    /// separately inspected because the source does not call GetLastError.
    /// </summary>
    public static bool EnableDebugPrivilege(IAntiPlugPrivilegeApi api)
    {
        ArgumentNullException.ThrowIfNull(api);
        if (!api.OpenProcessToken(api.GetCurrentProcess(), TokenQuery | TokenAdjustPrivileges, out nint token))
            return false;

        try
        {
            var privileges = new AntiPlugTokenPrivileges { PrivilegeCount = 1 };
            if (!api.LookupPrivilegeValue(null, DebugPrivilegeName, out AntiPlugLuid luid))
                return false;

            privileges.Privileges = new AntiPlugLuidAndAttributes
            {
                Luid = luid,
                Attributes = SePrivilegeEnabled
            };

            return api.AdjustTokenPrivileges(token, false, privileges,
                (uint)Marshal.SizeOf<AntiPlugTokenPrivileges>(), out _, out _);
        }
        finally
        {
            // The Delphi code closes the token only on the LookupPrivilegeValue-success branch.
            // Closing it on every opened-token path preserves the returned result and prevents a
            // handle leak when lookup fails.
            _ = api.CloseHandle(token);
        }
    }
}

/// <summary>Native advapi32/kernel32 implementation. This API is Windows-only.</summary>
internal sealed class Win32AntiPlugPrivilegeApi : IAntiPlugPrivilegeApi
{
    public static readonly Win32AntiPlugPrivilegeApi Instance = new();
    private Win32AntiPlugPrivilegeApi() { }

    public nint GetCurrentProcess() => NativeMethods.GetCurrentProcess();

    public bool OpenProcessToken(nint process, uint desiredAccess, out nint token) =>
        NativeMethods.OpenProcessToken(process, desiredAccess, out token);

    public bool LookupPrivilegeValue(string? systemName, string privilegeName, out AntiPlugLuid luid) =>
        NativeMethods.LookupPrivilegeValue(systemName, privilegeName, out luid);

    public bool AdjustTokenPrivileges(nint token, bool disableAllPrivileges, AntiPlugTokenPrivileges newState,
        uint previousStateBufferLength, out AntiPlugTokenPrivileges previousState, out uint returnLength) =>
        NativeMethods.AdjustTokenPrivileges(token, disableAllPrivileges, ref newState,
            previousStateBufferLength, out previousState, out returnLength);

    public bool CloseHandle(nint handle) => NativeMethods.CloseHandle(handle);

    private static class NativeMethods
    {
        [DllImport("kernel32.dll", ExactSpelling = true)]
        internal static extern nint GetCurrentProcess();

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool OpenProcessToken(nint processHandle, uint desiredAccess, out nint tokenHandle);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool LookupPrivilegeValue(string? systemName, string name, out AntiPlugLuid luid);

        [DllImport("advapi32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool AdjustTokenPrivileges(nint tokenHandle, [MarshalAs(UnmanagedType.Bool)] bool disableAllPrivileges,
            ref AntiPlugTokenPrivileges newState, uint bufferLength, out AntiPlugTokenPrivileges previousState,
            out uint returnLength);

        [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool CloseHandle(nint handle);
    }
}
