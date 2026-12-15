using System.Reflection;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Wave8_035_LoginGateProtocolLayout.Validate();

var dynamicCode = typeof(LPDYNCODE);
Check(dynamicCode.GetMethod("Invoke")!.ReturnType == typeof(bool), "LPDYNCODE returns a managed Boolean");
Check(dynamicCode.GetMethod("Invoke")!.GetParameters().Select(p => p.ParameterType).SequenceEqual([typeof(nint), typeof(uint)]),
    "LPDYNCODE retains PByte and DWORD argument widths");
Check(dynamicCode.GetCustomAttribute<UnmanagedFunctionPointerAttribute>()?.CallingConvention == CallingConvention.StdCall,
    "LPDYNCODE uses stdcall");
Check(dynamicCode.GetMethod("Invoke")!.ReturnParameter.GetCustomAttribute<MarshalAsAttribute>()?.Value == UnmanagedType.Bool,
    "LPDYNCODE marshals its return value as Win32 BOOL");

var getDynamicCode = typeof(LPGETDYNCODE);
Check(getDynamicCode.GetMethod("Invoke")!.ReturnType == typeof(LPDYNCODE), "LPGETDYNCODE returns the callback delegate");
Check(getDynamicCode.GetMethod("Invoke")!.ReturnParameter.GetCustomAttribute<MarshalAsAttribute>()?.Value == UnmanagedType.FunctionPtr,
    "LPGETDYNCODE marshals the callback result as a function pointer");
Check(getDynamicCode.GetMethod("Invoke")!.GetParameters().Single().ParameterType == typeof(int),
    "LPGETDYNCODE retains its Integer parameter");
Check(getDynamicCode.GetCustomAttribute<UnmanagedFunctionPointerAttribute>()?.CallingConvention == CallingConvention.StdCall,
    "LPGETDYNCODE uses stdcall");

Console.WriteLine("LoginGate Protocol ABI checks passed.");
