using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.ClientHge;

/// <summary>
/// Win32 Delphi SEH frame/layout declarations from Client-HGE/uExceptionStruct.pas.
/// This legacy unit is built only for Win32 in Client.dproj. Pointer-bearing SEH
/// records are therefore explicitly 32-bit; do not use them from a 64-bit process.
/// </summary>
public static class ExceptionStatus
{
    public const int ExecuteHandler = 1;
    public const int ContinueSearch = 0;
    public const int ContinueExecution = -1;

    public const uint EhNone = 0x0;
    public const uint EhNoncontinuable = 0x1;
    public const uint EhUnwinding = 0x2;
    public const uint EhExitUnwind = 0x4;
    public const uint EhStackInvalid = 0x8;
    public const uint EhNestedCall = 0x10;
}

/// <summary>Delphi EXCEPTION_DISPOSITION uses the default one-byte enum storage.</summary>
public enum ExceptionDisposition : byte
{
    ContinueExecution = 0,
    ContinueSearch = 1,
    NestedException = 2,
    CollidedUnwind = 3
}

/// <summary>Packed jump instruction: opcode byte followed by a signed 32-bit distance (5 bytes total).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 1, Size = 5)]
public struct JumpInstruction
{
    public byte OpCode;
    public int Distance;
}

/// <summary>Delphi TExcDescEntry uses two native pointers; Win32 target gives an 8-byte entry.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4, Size = 8)]
public struct ExceptionDescriptorEntry
{
    public uint VTable;
    public uint Handler;
}

/// <summary>
/// Packed Delphi variant record. Instructions and Count share offset 5; the exception
/// table begins at offset 9 and uses 8-byte Win32 descriptor entries.
/// </summary>
[StructLayout(LayoutKind.Explicit, Pack = 1, Size = 17)]
public struct ExceptionDescriptor
{
    [FieldOffset(0)] public JumpInstruction Jump;
    [FieldOffset(5)] public byte Instruction0;
    [FieldOffset(5)] public int Count;
    [FieldOffset(9)] public ExceptionDescriptorEntry FirstEntry;
}

/// <summary>
/// TExcFrame has natural Win32 record alignment (4): next, desc, hEBP, then the
/// variant pointer at offset 12. Size is 16 bytes.
/// </summary>
[StructLayout(LayoutKind.Explicit, Pack = 4, Size = 16)]
public struct ExceptionFrame
{
    [FieldOffset(0)] public uint Next;
    [FieldOffset(4)] public uint Descriptor;
    [FieldOffset(8)] public uint HEBP;
    [FieldOffset(12)] public uint ConstructedObject;
    [FieldOffset(12)] public uint SelfOfMethod;
}

/// <summary>
/// _EXCEPTION_HANDLER is an OS/runtime-facing record using four Win32 pointers.
/// </summary>
[StructLayout(LayoutKind.Sequential, Pack = 4, Size = 16)]
public struct ExceptionHandlerRecord
{
    public uint ExceptionRecord;
    public uint Registration;
    public uint Context;
    public uint DispatcherContext;
}

[StructLayout(LayoutKind.Sequential, Pack = 4, Size = 8)]
public struct ExceptionRegistrationRecord
{
    public uint Previous;
    public uint Handler;
}

/// <summary>Windows EXCEPTION_POINTERS projection used by the source unit's pointer alias.</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4, Size = 8)]
public struct WindowsExceptionPointers
{
    public uint ExceptionRecord;
    public uint ContextRecord;
}

/// <summary>cdecl callback ABI declaration. Raw addresses remain 32-bit values on this legacy target.</summary>
[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
public delegate ExceptionDisposition SehExceptionHandler(
    uint exceptionRecord,
    uint establisherFrame,
    uint contextRecord,
    uint dispatcherContext);

/// <summary>Checks the Win32 Delphi sizes, field offsets, enum values and callback ABI.</summary>
public static class ExceptionLayoutValidation
{
    public static void ValidateWin32Layout()
    {
        AssertSize<JumpInstruction>(5);
        AssertSize<ExceptionDescriptorEntry>(8);
        AssertSize<ExceptionDescriptor>(17);
        AssertSize<ExceptionFrame>(16);
        AssertSize<ExceptionHandlerRecord>(16);
        AssertSize<ExceptionRegistrationRecord>(8);
        AssertSize<WindowsExceptionPointers>(8);

        AssertOffset<JumpInstruction>(nameof(JumpInstruction.OpCode), 0);
        AssertOffset<JumpInstruction>(nameof(JumpInstruction.Distance), 1);

        AssertOffset<ExceptionDescriptorEntry>(nameof(ExceptionDescriptorEntry.VTable), 0);
        AssertOffset<ExceptionDescriptorEntry>(nameof(ExceptionDescriptorEntry.Handler), 4);

        AssertOffset<ExceptionDescriptor>(nameof(ExceptionDescriptor.Jump), 0);
        AssertOffset<ExceptionDescriptor>(nameof(ExceptionDescriptor.Instruction0), 5);
        AssertOffset<ExceptionDescriptor>(nameof(ExceptionDescriptor.Count), 5);
        AssertOffset<ExceptionDescriptor>(nameof(ExceptionDescriptor.FirstEntry), 9);

        AssertOffset<ExceptionFrame>(nameof(ExceptionFrame.Next), 0);
        AssertOffset<ExceptionFrame>(nameof(ExceptionFrame.Descriptor), 4);
        AssertOffset<ExceptionFrame>(nameof(ExceptionFrame.HEBP), 8);
        AssertOffset<ExceptionFrame>(nameof(ExceptionFrame.ConstructedObject), 12);
        AssertOffset<ExceptionFrame>(nameof(ExceptionFrame.SelfOfMethod), 12);

        AssertOffset<ExceptionHandlerRecord>(nameof(ExceptionHandlerRecord.ExceptionRecord), 0);
        AssertOffset<ExceptionHandlerRecord>(nameof(ExceptionHandlerRecord.Registration), 4);
        AssertOffset<ExceptionHandlerRecord>(nameof(ExceptionHandlerRecord.Context), 8);
        AssertOffset<ExceptionHandlerRecord>(nameof(ExceptionHandlerRecord.DispatcherContext), 12);

        AssertOffset<ExceptionRegistrationRecord>(nameof(ExceptionRegistrationRecord.Previous), 0);
        AssertOffset<ExceptionRegistrationRecord>(nameof(ExceptionRegistrationRecord.Handler), 4);

        AssertOffset<WindowsExceptionPointers>(nameof(WindowsExceptionPointers.ExceptionRecord), 0);
        AssertOffset<WindowsExceptionPointers>(nameof(WindowsExceptionPointers.ContextRecord), 4);

        AssertFieldType<ExceptionDescriptorEntry>(nameof(ExceptionDescriptorEntry.VTable), typeof(uint));
        AssertFieldType<ExceptionDescriptorEntry>(nameof(ExceptionDescriptorEntry.Handler), typeof(uint));
        AssertFieldType<ExceptionFrame>(nameof(ExceptionFrame.Next), typeof(uint));
        AssertFieldType<ExceptionFrame>(nameof(ExceptionFrame.Descriptor), typeof(uint));
        AssertFieldType<ExceptionFrame>(nameof(ExceptionFrame.HEBP), typeof(uint));
        AssertFieldType<ExceptionFrame>(nameof(ExceptionFrame.ConstructedObject), typeof(uint));
        AssertFieldType<ExceptionFrame>(nameof(ExceptionFrame.SelfOfMethod), typeof(uint));
        AssertFieldType<ExceptionHandlerRecord>(nameof(ExceptionHandlerRecord.ExceptionRecord), typeof(uint));
        AssertFieldType<ExceptionHandlerRecord>(nameof(ExceptionHandlerRecord.Registration), typeof(uint));
        AssertFieldType<ExceptionHandlerRecord>(nameof(ExceptionHandlerRecord.Context), typeof(uint));
        AssertFieldType<ExceptionHandlerRecord>(nameof(ExceptionHandlerRecord.DispatcherContext), typeof(uint));
        AssertFieldType<ExceptionRegistrationRecord>(nameof(ExceptionRegistrationRecord.Previous), typeof(uint));
        AssertFieldType<ExceptionRegistrationRecord>(nameof(ExceptionRegistrationRecord.Handler), typeof(uint));
        AssertFieldType<WindowsExceptionPointers>(nameof(WindowsExceptionPointers.ExceptionRecord), typeof(uint));
        AssertFieldType<WindowsExceptionPointers>(nameof(WindowsExceptionPointers.ContextRecord), typeof(uint));

        Type dispositionType = Enum.GetUnderlyingType(typeof(ExceptionDisposition));
        if (dispositionType != typeof(byte))
            throw new TypeLoadException($"EXCEPTION_DISPOSITION uses {dispositionType.Name}; Delphi Win32 requires Byte.");

        AssertEnumValue(ExceptionDisposition.ContinueExecution, 0);
        AssertEnumValue(ExceptionDisposition.ContinueSearch, 1);
        AssertEnumValue(ExceptionDisposition.NestedException, 2);
        AssertEnumValue(ExceptionDisposition.CollidedUnwind, 3);

        AssertConstant(ExceptionStatus.ExecuteHandler, 1, nameof(ExceptionStatus.ExecuteHandler));
        AssertConstant(ExceptionStatus.ContinueSearch, 0, nameof(ExceptionStatus.ContinueSearch));
        AssertConstant(ExceptionStatus.ContinueExecution, -1, nameof(ExceptionStatus.ContinueExecution));
        AssertConstant(ExceptionStatus.EhNone, 0, nameof(ExceptionStatus.EhNone));
        AssertConstant(ExceptionStatus.EhNoncontinuable, 1, nameof(ExceptionStatus.EhNoncontinuable));
        AssertConstant(ExceptionStatus.EhUnwinding, 2, nameof(ExceptionStatus.EhUnwinding));
        AssertConstant(ExceptionStatus.EhExitUnwind, 4, nameof(ExceptionStatus.EhExitUnwind));
        AssertConstant(ExceptionStatus.EhStackInvalid, 8, nameof(ExceptionStatus.EhStackInvalid));
        AssertConstant(ExceptionStatus.EhNestedCall, 0x10, nameof(ExceptionStatus.EhNestedCall));

        UnmanagedFunctionPointerAttribute? callbackAbi =
            Attribute.GetCustomAttribute(typeof(SehExceptionHandler), typeof(UnmanagedFunctionPointerAttribute))
            as UnmanagedFunctionPointerAttribute;
        if (callbackAbi?.CallingConvention != CallingConvention.Cdecl)
            throw new TypeLoadException("TSEHExceptionHandler must use the Delphi cdecl calling convention.");

        Type[] callbackParameters = typeof(SehExceptionHandler).GetMethod("Invoke")!
            .GetParameters().Select(parameter => parameter.ParameterType).ToArray();
        Type callbackReturnType = typeof(SehExceptionHandler).GetMethod("Invoke")!.ReturnType;
        if (callbackParameters.Length != 4 || callbackParameters.Any(type => type != typeof(uint)) ||
            callbackReturnType != typeof(ExceptionDisposition))
            throw new TypeLoadException("TSEHExceptionHandler must expose four 32-bit pointer arguments.");
    }

    private static void AssertSize<T>(int expected) where T : struct
    {
        var actual = Marshal.SizeOf<T>();
        if (actual != expected)
            throw new TypeLoadException($"{typeof(T).Name} is {actual} bytes; Delphi Win32 requires {expected}.");
    }

    private static void AssertOffset<T>(string fieldName, int expected) where T : struct
    {
        int actual = Marshal.OffsetOf<T>(fieldName).ToInt32();
        if (actual != expected)
            throw new TypeLoadException($"{typeof(T).Name}.{fieldName} is at offset {actual}; Delphi Win32 requires {expected}.");
    }

    private static void AssertFieldType<T>(string fieldName, Type expected) where T : struct
    {
        Type? actual = typeof(T).GetField(fieldName)?.FieldType;
        if (actual != expected)
            throw new TypeLoadException($"{typeof(T).Name}.{fieldName} has type {actual?.Name ?? "<missing>"}; Win32 requires {expected.Name}.");
    }

    private static void AssertEnumValue(ExceptionDisposition value, byte expected)
    {
        if ((byte)value != expected)
            throw new TypeLoadException($"EXCEPTION_DISPOSITION.{value} has value {(byte)value}; Delphi Win32 requires {expected}.");
    }

    private static void AssertConstant(long actual, long expected, string name)
    {
        if (actual != expected)
            throw new TypeLoadException($"{name} is 0x{actual:X}; Delphi Win32 requires 0x{expected:X}.");
    }
}
