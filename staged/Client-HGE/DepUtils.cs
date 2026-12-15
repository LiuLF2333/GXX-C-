// C# port of Client-HGE/DepUtils.pas.
//
// This is a Windows-only compatibility helper. The Delphi unit initializer calls
// SetCurrentProcessDEP(DEP_DISABLED), so the module initializer below deliberately
// preserves that process-wide side effect. SetProcessDEPPolicy is attempted first;
// NtSetInformationProcess(ProcessExecuteFlags) is the legacy fallback. Windows may
// reject changing DEP after process startup, and the return value is intentionally
// ignored by the initializer just as it was in Delphi.

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>DEP modes supported by the legacy Client-HGE executable.</summary>
public enum DepEnforcement
{
    /// <summary>Disable DEP for the current process.</summary>
    DEP_DISABLED = 0,
    /// <summary>Enable DEP permanently and disable ATL thunk emulation.</summary>
    DEP_ENABLED = 1,
    /// <summary>Enable DEP permanently while retaining ATL7 thunk compatibility.</summary>
    DEP_ENABLED_ATL7_COMPAT = 2
}

/// <summary>
/// Sets process DEP policy using the same two Windows API paths as the original Delphi
/// helper. The call can fail when the operating system or process mitigation policy
/// disallows changing the current process configuration.
/// </summary>
public static class DepUtils
{
    private const uint ProcessDepEnable = 0x00000001;
    private const uint ProcessDepDisableAtlThunkEmulation = 0x00000002;

    private const uint MemExecuteOptionEnable = 0x00000001;
    private const uint MemExecuteOptionDisable = 0x00000002;
    private const uint MemExecuteOptionAtl7ThunkEmulation = 0x00000004;
    private const uint MemExecuteOptionPermanent = 0x00000008;

    // PROCESS_INFORMATION_CLASS.ProcessExecuteFlags in the original declaration.
    private const int ProcessExecuteFlags = 0x22;

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool SetProcessDepPolicyDelegate(uint flags);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int NtSetInformationProcessDelegate(
        IntPtr processHandle,
        int processInformationClass,
        ref uint processInformation,
        uint processInformationLength);

    /// <summary>
    /// Attempts to set DEP with Kernel32.SetProcessDEPPolicy, then falls back to
    /// Ntdll.NtSetInformationProcess(ProcessExecuteFlags). Returns false if neither
    /// path succeeds or if the supplied enum value is not supported.
    /// </summary>
    public static bool SetCurrentProcessDEP(DepEnforcement enforcement)
    {
        if (!OperatingSystem.IsWindows()) return false;
        if (!TryGetProcessPolicyFlags(enforcement, out var processPolicyFlags) ||
            !TryGetExecuteOptionFlags(enforcement, out var executeOptionFlags))
            return false;

        var kernel32 = GetModuleHandleW("kernel32.dll");
        if (kernel32 != IntPtr.Zero)
        {
            var policyAddress = GetProcAddress(kernel32, "SetProcessDEPPolicy");
            if (policyAddress != IntPtr.Zero)
            {
                var setPolicy = Marshal.GetDelegateForFunctionPointer<SetProcessDepPolicyDelegate>(policyAddress);
                if (setPolicy(processPolicyFlags)) return true;
            }
        }

        var ntdll = GetModuleHandleW("ntdll.dll");
        if (ntdll == IntPtr.Zero) return false;

        var ntSetInformationAddress = GetProcAddress(ntdll, "NtSetInformationProcess");
        if (ntSetInformationAddress == IntPtr.Zero) return false;

        var ntSetInformation = Marshal.GetDelegateForFunctionPointer<NtSetInformationProcessDelegate>(ntSetInformationAddress);
        var statusFlags = executeOptionFlags;
        var status = ntSetInformation(
            GetCurrentProcess(),
            ProcessExecuteFlags,
            ref statusFlags,
            sizeof(uint));

        // The source declares the return as HRESULT and tests S_OK (zero).
        return status == 0;
    }

    /// <summary>
    /// Pure mapping helper for the SetProcessDEPPolicy path. Exposed so callers can
    /// validate supported enum values without invoking process-wide Windows APIs.
    /// </summary>
    public static bool TryGetProcessPolicyFlags(DepEnforcement enforcement, out uint flags)
    {
        switch (enforcement)
        {
            case DepEnforcement.DEP_DISABLED:
                flags = 0;
                return true;
            case DepEnforcement.DEP_ENABLED:
                flags = ProcessDepEnable | ProcessDepDisableAtlThunkEmulation;
                return true;
            case DepEnforcement.DEP_ENABLED_ATL7_COMPAT:
                flags = ProcessDepEnable;
                return true;
            default:
                flags = 0;
                return false;
        }
    }

    /// <summary>
    /// Pure mapping helper for the NtSetInformationProcess fallback. Exposed for
    /// deterministic boundary checks without changing the caller's DEP policy.
    /// </summary>
    public static bool TryGetExecuteOptionFlags(DepEnforcement enforcement, out uint flags)
    {
        switch (enforcement)
        {
            case DepEnforcement.DEP_DISABLED:
                flags = MemExecuteOptionDisable;
                return true;
            case DepEnforcement.DEP_ENABLED:
                flags = MemExecuteOptionPermanent | MemExecuteOptionEnable;
                return true;
            case DepEnforcement.DEP_ENABLED_ATL7_COMPAT:
                flags = MemExecuteOptionPermanent | MemExecuteOptionEnable | MemExecuteOptionAtl7ThunkEmulation;
                return true;
            default:
                flags = 0;
                return false;
        }
    }

    // Delphi unit initialization performed this automatically. Keep that behavior
    // without allowing a missing API or an unsupported host to prevent assembly load.
#pragma warning disable CA2255 // Deliberate equivalent of the Delphi unit initialization section.
    [ModuleInitializer]
    internal static void InitializeProcessDEP()
    {
        if (!OperatingSystem.IsWindows()) return;
        try
        {
            _ = SetCurrentProcessDEP(DepEnforcement.DEP_DISABLED);
        }
        catch
        {
            // Native API failures are represented by the ignored Boolean result in
            // the legacy initializer; do not fail managed type/module initialization.
        }
    }
#pragma warning restore CA2255

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr GetModuleHandleW(string moduleName);

    [DllImport("kernel32.dll", EntryPoint = "GetProcAddress", CharSet = CharSet.Ansi, ExactSpelling = true)]
    private static extern IntPtr GetProcAddress(IntPtr moduleHandle, string procedureName);

    [DllImport("kernel32.dll", EntryPoint = "GetCurrentProcess", ExactSpelling = true)]
    private static extern IntPtr GetCurrentProcess();
}
