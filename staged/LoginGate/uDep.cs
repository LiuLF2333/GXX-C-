// C# port of LoginGate/uDep.pas.
// The Delphi unit initializer attempts to disable DEP. The module initializer below
// preserves that process-local side effect and intentionally ignores its result.

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.LoginGate;

public enum DepEnforcement
{
    DEP_DISABLED = 0,
    DEP_ENABLED = 1,
    DEP_ENABLED_ATL7_COMPAT = 2
}

/// <summary>Native operations used by the legacy DEP policy sequence.</summary>
public interface IProcessDepApi
{
    /// <summary>
    /// Calls Kernel32!SetProcessDEPPolicy if it is available; null means that the
    /// module/export was unavailable, false means the native call failed.
    /// </summary>
    bool? SetProcessDepPolicy(uint flags);

    /// <summary>
    /// Calls NtSetInformationProcess(ProcessExecuteFlags) for the current process;
    /// null means that the module/export was unavailable, otherwise returns HRESULT.
    /// </summary>
    int? SetCurrentProcessExecuteFlags(uint flags);
}

/// <summary>Compatibility implementation of the LoginGate DEP helper.</summary>
public static class DepPolicy
{
    private const uint ProcessDepEnable = 0x00000001;
    private const uint ProcessDepDisableAtlThunkEmulation = 0x00000002;

    private const uint MemExecuteOptionEnable = 0x00000001;
    private const uint MemExecuteOptionDisable = 0x00000002;
    private const uint MemExecuteOptionAtl7ThunkEmulation = 0x00000004;
    private const uint MemExecuteOptionPermanent = 0x00000008;

    /// <summary>Attempts the Kernel32 API first, then the ntdll fallback.</summary>
    public static bool SetCurrentProcessDEP(DepEnforcement enforcement)
        => SetCurrentProcessDEP(enforcement, NativeProcessDepApi.Instance);

    /// <summary>Injectable form used by hosts and deterministic compatibility checks.</summary>
    public static bool SetCurrentProcessDEP(DepEnforcement enforcement, IProcessDepApi api)
    {
        try
        {
            ArgumentNullException.ThrowIfNull(api);
            if (!TryGetProcessPolicyFlags(enforcement, out uint policyFlags) ||
                !TryGetExecuteOptionFlags(enforcement, out uint executeFlags))
                return false;

            bool? policyResult = api.SetProcessDepPolicy(policyFlags);
            if (policyResult == true)
                return true;

            int? ntStatus = api.SetCurrentProcessExecuteFlags(executeFlags);
            // The original declaration uses HRESULT and checks exactly S_OK.
            return ntStatus == 0;
        }
        catch
        {
            // The Delphi implementation catches every exception and returns False.
            return false;
        }
    }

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
                flags = MemExecuteOptionPermanent | MemExecuteOptionEnable |
                        MemExecuteOptionAtl7ThunkEmulation;
                return true;
            default:
                flags = 0;
                return false;
        }
    }

#pragma warning disable CA2255 // Deliberate equivalent of the Delphi unit initializer.
    [ModuleInitializer]
    internal static void InitializeProcessDEP()
    {
        if (!OperatingSystem.IsWindows())
            return;

        try
        {
            _ = SetCurrentProcessDEP(DepEnforcement.DEP_DISABLED);
        }
        catch
        {
            // Initialization failure is ignored by the source unit as well.
        }
    }
#pragma warning restore CA2255
}

internal sealed class NativeProcessDepApi : IProcessDepApi
{
    internal static NativeProcessDepApi Instance { get; } = new();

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

    public bool? SetProcessDepPolicy(uint flags)
    {
        IntPtr kernel32 = GetModuleHandleW("Kernel32.dll");
        if (kernel32 == IntPtr.Zero)
            return null;

        IntPtr address = GetProcAddress(kernel32, "SetProcessDEPPolicy");
        if (address == IntPtr.Zero)
            return null;

        var function = Marshal.GetDelegateForFunctionPointer<SetProcessDepPolicyDelegate>(address);
        return function(flags);
    }

    public int? SetCurrentProcessExecuteFlags(uint flags)
    {
        IntPtr ntdll = GetModuleHandleW("ntdll.dll");
        if (ntdll == IntPtr.Zero)
            return null;

        IntPtr address = GetProcAddress(ntdll, "NtSetInformationProcess");
        if (address == IntPtr.Zero)
            return null;

        var function = Marshal.GetDelegateForFunctionPointer<NtSetInformationProcessDelegate>(address);
        uint information = flags;
        return function(GetCurrentProcess(), ProcessExecuteFlags, ref information, sizeof(uint));
    }

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr GetModuleHandleW(string moduleName);

    [DllImport("kernel32.dll", EntryPoint = "GetProcAddress", CharSet = CharSet.Ansi, ExactSpelling = true)]
    private static extern IntPtr GetProcAddress(IntPtr moduleHandle, string procedureName);

    [DllImport("kernel32.dll", EntryPoint = "GetCurrentProcess", ExactSpelling = true)]
    private static extern IntPtr GetCurrentProcess();
}
