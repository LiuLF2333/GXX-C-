using System.Reflection;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.M2Engine;

static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

var expected = new Dictionary<string, string>(StringComparer.Ordinal)
{
    ["VMProtectBegin"] = "Void",
    ["VMProtectBeginVirtualization"] = "Void",
    ["VMProtectBeginMutation"] = "Void",
    ["VMProtectBeginUltra"] = "Void",
    ["VMProtectBeginVirtualizationLockByKey"] = "Void",
    ["VMProtectBeginUltraLockByKey"] = "Void",
    ["VMProtectEnd"] = "Void",
    ["VMProtectIsProtected"] = "Boolean",
    ["VMProtectIsDebuggerPresent"] = "Boolean",
    ["VMProtectIsVirtualMachinePresent"] = "Boolean",
    ["VMProtectIsValidImageCRC"] = "Boolean",
    ["VMProtectDecryptStringA"] = "Byte*",
    ["VMProtectDecryptStringW"] = "Char*",
    ["VMProtectFreeString"] = "Boolean",
    ["VMProtectSetSerialNumber"] = "UInt32",
    ["VMProtectGetSerialNumberState"] = "UInt32",
    ["VMProtectGetSerialNumberData"] = "Boolean",
    ["VMProtectGetCurrentHWID"] = "Int32",
    ["VMProtectActivateLicense"] = "Int32",
    ["VMProtectDeactivateLicense"] = "Int32",
    ["VMProtectGetOfflineActivationString"] = "Int32",
    ["VMProtectGetOfflineDeactivationString"] = "Int32"
};

foreach (var (type, library, convention, prefix) in new[]
{
    (typeof(VMProtectSDK32), VMProtectSDK32.LibraryName, CallingConvention.StdCall, ""),
    (typeof(VMProtectSDK64), VMProtectSDK64.LibraryName, CallingConvention.StdCall, ""),
    (typeof(VMProtectSDKMacOS), VMProtectSDKMacOS.LibraryName, CallingConvention.Cdecl, "_")
})
{
    var methods = type.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
        .Where(m => m.GetCustomAttribute<DllImportAttribute>() is not null)
        .ToDictionary(m => m.Name, StringComparer.Ordinal);
    Assert(methods.Count == expected.Count, $"{type.Name} export count");
    foreach (var (name, returnType) in expected)
    {
        Assert(methods.TryGetValue(name, out var method), $"{type.Name}.{name} declaration");
        var actualReturn = method!.ReturnType.IsPointer ? method.ReturnType.ToString().Replace("System.", string.Empty) : method.ReturnType.Name;
        Assert(actualReturn == returnType, $"{type.Name}.{name} return type: {actualReturn}");
        var import = method.GetCustomAttribute<DllImportAttribute>()!;
        Assert(import.Value == library, $"{type.Name}.{name} library");
        Assert(import.EntryPoint == prefix + name, $"{type.Name}.{name} entry point");
        Assert(import.CallingConvention == convention && import.ExactSpelling, $"{type.Name}.{name} ABI metadata");
    }
}

Assert(Marshal.SizeOf<TVMProtectDate>() == 4, "TVMProtectDate packed size");
Assert(Marshal.OffsetOf<TVMProtectDate>(nameof(TVMProtectDate.bMonth)).ToInt32() == 2, "date month offset");
Assert(Marshal.SizeOf<TVMProtectSerialNumberData>() == 1296, "serial data packed size");
Assert(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.wUserName)).ToInt32() == 4, "user name offset");
Assert(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.wEMail)).ToInt32() == 516, "email offset");
Assert(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.dtExpire)).ToInt32() == 1028, "expiry offset");
Assert(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.dtMaxBuild)).ToInt32() == 1032, "max build offset");
Assert(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.bRunningTime)).ToInt32() == 1036, "runtime offset");
Assert(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.nUserDataLength)).ToInt32() == 1040, "data length offset");
Assert(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.bUserData)).ToInt32() == 1041, "userdata offset");

Assert(VMProtectSerialState.SERIAL_STATE_FLAG_MAX_BUILD_EXPIRED == 0x40, "serial flags");
Assert(VMProtectActivationResult.ACTIVATION_NOT_AVAILABLE == 10, "activation status codes");
var boolReturn = typeof(VMProtectSDK32).GetMethod(nameof(VMProtectSDK32.VMProtectIsProtected))!.ReturnParameter;
Assert(boolReturn.GetCustomAttribute<MarshalAsAttribute>()?.Value == UnmanagedType.I1, "Delphi Boolean return width");
var boolParameter = typeof(VMProtectSDK32).GetMethod(nameof(VMProtectSDK32.VMProtectIsDebuggerPresent))!.GetParameters()[0];
Assert(boolParameter.GetCustomAttribute<MarshalAsAttribute>()?.Value == UnmanagedType.I1, "Delphi Boolean parameter width");

Console.WriteLine("VMProtect exports, ABI declarations, constants, and packed layouts passed.");
