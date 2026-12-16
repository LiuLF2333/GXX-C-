using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "VMProtectSDK.pas"));
string interfaceText = source.Split("implementation", 2, StringSplitOptions.None)[0];
HashSet<string> delphiFunctions = Regex.Matches(interfaceText, @"(?m)^\s*(?:procedure|function)\s+(VMProtect\w+)")
    .Select(match => match.Groups[1].Value)
    .ToHashSet(StringComparer.Ordinal);
Check(delphiFunctions.Count == 22, "the Delphi interface exposes exactly 22 SDK calls");

Check(Marshal.SizeOf<TVMProtectDate>() == 4, "packed Delphi date has the expected four-byte layout");
Check(Marshal.SizeOf<TVMProtectSerialNumberData>() == 1296, "packed Delphi licensing record has the expected size");
Check(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.nState)).ToInt32() == 0, "state offset");
Check(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.wUserName)).ToInt32() == 4, "username offset");
Check(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.wEMail)).ToInt32() == 516, "email offset");
Check(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.dtExpire)).ToInt32() == 1028, "expiry offset");
Check(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.dtMaxBuild)).ToInt32() == 1032, "max-build offset");
Check(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.bRunningTime)).ToInt32() == 1036, "running-time offset");
Check(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.nUserDataLength)).ToInt32() == 1040, "user-data length offset");
Check(Marshal.OffsetOf<TVMProtectSerialNumberData>(nameof(TVMProtectSerialNumberData.bUserData)).ToInt32() == 1041, "user-data offset");

CheckImports(typeof(VMProtectSDK32), "VMProtectSDK32.dll", CallingConvention.StdCall, "");
CheckImports(typeof(VMProtectSDK64), "VMProtectSDK64.dll", CallingConvention.StdCall, "");
CheckImports(typeof(VMProtectSDKMacOS), "libVMProtectSDK.dylib", CallingConvention.Cdecl, "_");

static void CheckImports(Type sdkType, string libraryName, CallingConvention convention, string entryPrefix)
{
    MethodInfo[] methods = sdkType.GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly);
    Check(methods.Length == 22, $"{sdkType.Name} exposes all 22 imports");
    foreach (MethodInfo method in methods)
    {
        DllImportAttribute import = method.GetCustomAttribute<DllImportAttribute>()
            ?? throw new InvalidOperationException($"{sdkType.Name}.{method.Name} is not a DllImport");
        Check(import.Value == libraryName, $"{method.Name} library name");
        Check(import.CallingConvention == convention, $"{method.Name} calling convention");
        Check(import.EntryPoint == entryPrefix + method.Name, $"{method.Name} entry point");
        Check(method.Name.StartsWith("VMProtect", StringComparison.Ordinal), "SDK import method name");
    }
}

foreach (string name in delphiFunctions)
{
    Check(typeof(VMProtectSDK32).GetMethod(name) is not null &&
          typeof(VMProtectSDK64).GetMethod(name) is not null &&
          typeof(VMProtectSDKMacOS).GetMethod(name) is not null,
        $"all target declarations contain {name}");
}

MethodInfo[] boolReturns = typeof(VMProtectSDK32).GetMethods(BindingFlags.Public | BindingFlags.Static | BindingFlags.DeclaredOnly)
    .Where(method => method.ReturnType == typeof(bool)).ToArray();
Check(boolReturns.Length == 6, "six Delphi Boolean-returning calls retain the declaration type");
foreach (MethodInfo method in boolReturns)
{
    Check(method.ReturnParameter.GetCustomAttribute<MarshalAsAttribute>()?.Value == UnmanagedType.I1,
        $"{method.Name} Boolean return marshals as one byte");
}
ParameterInfo kernelMode = typeof(VMProtectSDK32).GetMethod(nameof(VMProtectSDK32.VMProtectIsDebuggerPresent))!
    .GetParameters().Single();
Check(kernelMode.ParameterType == typeof(bool) &&
      kernelMode.GetCustomAttribute<MarshalAsAttribute>()?.Value == UnmanagedType.I1,
    "Delphi Boolean argument marshals as one byte");

Console.WriteLine("VMProtect ABI declaration and packed-layout checks passed without loading the SDK.");
