using System.Reflection;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void CheckLayout<T>(params (string Field, int Offset)[] fields) where T : struct
{
    Type type = typeof(T);
    Check(type.StructLayoutAttribute?.Value == LayoutKind.Sequential, $"{type.Name} uses sequential layout");
    foreach ((string field, int offset) in fields)
        Check(Marshal.OffsetOf<T>(field).ToInt32() == offset, $"{type.Name}.{field} offset is {offset}");
}

static void CheckFieldType<T>(string field, Type expected) where T : struct
{
    Check(typeof(T).GetField(field)?.FieldType == expected, $"{typeof(T).Name}.{field} type is {expected.Name}");
}

static void CheckStdCall<T>(Type returnType, params Type[] parameterTypes) where T : Delegate
{
    MethodInfo invoke = typeof(T).GetMethod("Invoke")!;
    Check(invoke.ReturnType == returnType, $"{typeof(T).Name} return type is {returnType.Name}");
    Check(invoke.GetParameters().Select(parameter => parameter.ParameterType).SequenceEqual(parameterTypes),
        $"{typeof(T).Name} parameter types match the source declaration");
    Check(typeof(T).GetCustomAttribute<UnmanagedFunctionPointerAttribute>()?.CallingConvention == CallingConvention.StdCall,
        $"{typeof(T).Name} uses stdcall");
}

Check(SdkConstants.MAXPULGCOUNT == 20, "fixed plugin array bound is 20");
Check(SdkConstants.TESTMODE == 1 && SdkConstants.PRIVATE_CLIENT == 0, "SDK constants retain source values");
Check(Enum.GetUnderlyingType(typeof(TDuplicates)) == typeof(int), "TDuplicates uses a 32-bit ordinal");
Check((int)TDuplicates.Ignore == 0 && (int)TDuplicates.Accept == 1 && (int)TDuplicates.Error == 2,
    "TDuplicates ordinals match Delphi Classes");

CheckLayout<TPlugFile>(
    (nameof(TPlugFile.Module), 0),
    (nameof(TPlugFile.Size), 4),
    (nameof(TPlugFile.Crc), 8));
CheckFieldType<TPlugFile>(nameof(TPlugFile.Module), typeof(int));
CheckFieldType<TPlugFile>(nameof(TPlugFile.Size), typeof(int));
CheckFieldType<TPlugFile>(nameof(TPlugFile.Crc), typeof(int));
Check(Marshal.SizeOf<TPlugFile>() == 12, "TPlugFile is three 32-bit integers");

int pointerSize = IntPtr.Size;
CheckLayout<TProcArrayInfo>(
    (nameof(TProcArrayInfo.sProcName), 0),
    (nameof(TProcArrayInfo.nProcAddr), pointerSize));
CheckFieldType<TProcArrayInfo>(nameof(TProcArrayInfo.sProcName), typeof(IntPtr));
CheckFieldType<TProcArrayInfo>(nameof(TProcArrayInfo.nProcAddr), typeof(IntPtr));
Check(Marshal.SizeOf<TProcArrayInfo>() == pointerSize * 2,
    "TProcArrayInfo represents its string and pointer slots at native pointer width");
CheckLayout<TObjectArrayInfo>(
    (nameof(TObjectArrayInfo.Obj), 0),
    (nameof(TObjectArrayInfo.sObjcName), pointerSize));
CheckFieldType<TObjectArrayInfo>(nameof(TObjectArrayInfo.Obj), typeof(IntPtr));
CheckFieldType<TObjectArrayInfo>(nameof(TObjectArrayInfo.sObjcName), typeof(IntPtr));
Check(Marshal.SizeOf<TObjectArrayInfo>() == pointerSize * 2,
    "TObjectArrayInfo represents its object and string slots at native pointer width");

Check(Marshal.SizeOf<TProcArray>() == SdkConstants.MAXPULGCOUNT * Marshal.SizeOf<TProcArrayInfo>(),
    "TProcArray contains exactly MAXPULGCOUNT contiguous entries");
Check(Marshal.SizeOf<TObjectArray>() == SdkConstants.MAXPULGCOUNT * Marshal.SizeOf<TObjectArrayInfo>(),
    "TObjectArray contains exactly MAXPULGCOUNT contiguous entries");

CheckLayout<TPlugBuffer>(
    (nameof(TPlugBuffer.AppHandle), 0),
    (nameof(TPlugBuffer.ServerGetHandle), pointerSize),
    (nameof(TPlugBuffer.ServerGetCrc), pointerSize + 4),
    (nameof(TPlugBuffer.PlugGetHandle), pointerSize + 8),
    (nameof(TPlugBuffer.PlugGetCrc), pointerSize + 12));
CheckFieldType<TPlugBuffer>(nameof(TPlugBuffer.AppHandle), typeof(IntPtr));
CheckFieldType<TPlugBuffer>(nameof(TPlugBuffer.ServerGetHandle), typeof(uint));
CheckFieldType<TPlugBuffer>(nameof(TPlugBuffer.ServerGetCrc), typeof(uint));
CheckFieldType<TPlugBuffer>(nameof(TPlugBuffer.PlugGetHandle), typeof(uint));
CheckFieldType<TPlugBuffer>(nameof(TPlugBuffer.PlugGetCrc), typeof(uint));
Check(Marshal.SizeOf<TPlugBuffer>() == pointerSize + 16,
    "TPlugBuffer is one native handle followed by four 32-bit cardinals");

CheckStdCall<TMsgProc>(typeof(void), typeof(IntPtr), typeof(int), typeof(int));
CheckStdCall<TFindProc>(typeof(IntPtr), typeof(IntPtr), typeof(int));
CheckStdCall<TSetProc>(typeof(bool), typeof(IntPtr), typeof(IntPtr), typeof(int));
CheckStdCall<TFindObj>(typeof(IntPtr), typeof(IntPtr), typeof(int));
CheckStdCall<TStartPlug>(typeof(bool));
CheckStdCall<TSetStartPlug>(typeof(bool), typeof(TStartPlug));
CheckStdCall<TPlugInit>(typeof(IntPtr), typeof(IntPtr), typeof(TMsgProc), typeof(TFindProc), typeof(TSetProc), typeof(TFindObj));
CheckStdCall<TStartProc>(typeof(void));
CheckStdCall<TStartRegister>(typeof(bool), typeof(IntPtr));
CheckStdCall<TGetStrProc>(typeof(void), typeof(IntPtr));
CheckStdCall<TGameDataLog>(typeof(bool), typeof(IntPtr), typeof(int));
CheckStdCall<TIPLocal>(typeof(void), typeof(IntPtr), typeof(IntPtr), typeof(int));
CheckStdCall<TDeCryptString>(typeof(void), typeof(IntPtr), typeof(IntPtr), typeof(int).MakeByRefType(), typeof(IntPtr), typeof(int));
CheckStdCall<TGetProcInt>(typeof(int));
CheckStdCall<TSetPlugBuffer>(typeof(void), typeof(IntPtr).MakeByRefType());

foreach (Type booleanDelegate in new[] { typeof(TSetProc), typeof(TStartPlug), typeof(TSetStartPlug), typeof(TStartRegister), typeof(TGameDataLog) })
{
    MethodInfo invoke = booleanDelegate.GetMethod("Invoke")!;
    Check(invoke.ReturnParameter.GetCustomAttribute<MarshalAsAttribute>()?.Value == UnmanagedType.I1,
        $"{booleanDelegate.Name} marshals Delphi Boolean as one byte");
}

ParameterInfo destLength = typeof(TDeCryptString).GetMethod("Invoke")!.GetParameters()[2];
Check(destLength.ParameterType == typeof(int).MakeByRefType() && destLength.IsOut == false,
    "TDeCryptString preserves Delphi var nDest as ref int");

Console.WriteLine("wave14 common_sdk ABI checks passed");
