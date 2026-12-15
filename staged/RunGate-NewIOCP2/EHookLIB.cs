using System;
using System.Collections.Generic;
using System.Linq;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>
/// Host adapter for the original EHookLIB native patching operations. Implementations must
/// validate architecture, module lifetime, page protection, instruction relocation, and hook
/// ownership. The original unit writes into arbitrary executable memory and is Win32/x86-only;
/// this managed port deliberately does not patch process code itself.
/// </summary>
public interface IEHookRuntime
{
    nint HookProcedure(nint procedure, nint replacement, string procedureName);
    bool UnhookProcedure(nint procedure);
    nint HookDllProcedure(nint importModule, string exportModule, nint oldProcedure,
        nint replacement, string procedureName, bool canFail, bool unhook);
    nint GetExport(string moduleName, string procedureName);
    nint GetModule(string moduleName);
    nint HookVirtualMethod(Type classType, int index, nint replacement);
    bool UnhookVirtualMethod(Type classType, int index);
}

/// <summary>Managed, bounds-checked port of the safe x86 instruction inspection helpers.</summary>
public static class EHookLIB
{
    private const byte ModRmMod = 0xC0;
    private const byte ModRmRm = 0x07;
    private const byte OperandSizeOverride = 0x66;
    private const byte AddressSizeOverride = 0x67;
    private static readonly HashSet<byte> Prefixes = new()
        { 0xF0, 0xF2, 0xF3, 0x2E, 0x36, 0x3E, 0x26, 0x64, 0x65, OperandSizeOverride, AddressSizeOverride };
    private static readonly HashSet<byte> ReturnOpcodes = BuildRange(0xC2, 0xCB);
    private static readonly HashSet<byte> ShortJumpOpcodes = BuildShortJumps();
    private static readonly HashSet<byte> LongJumpOpcodes = BuildRange(0xE8, 0xE9);
    private static readonly HashSet<byte> LongTwoByteJumpOpcodes = BuildRange(0x80, 0x8F);

    // Direct transliteration of the source's 256-byte instruction-shape table.
    private static readonly byte[] AsmConst = new byte[]
    {
        0xEE,0xEE,0xEE,0xEE,0xF1,0x0B,0x00,0x00,0x0E,0x0E,0xFE,0xFE,0xF1,0xEB,0x00,0xFF,
        0xEE,0xEE,0xEE,0xEE,0xE1,0xEB,0xE0,0xE0,0xEE,0xFE,0xFE,0xFE,0xF1,0xFB,0xF0,0xF0,
        0xEE,0xEE,0xEE,0xEE,0xF1,0xFB,0xFF,0xF0,0xEE,0xEE,0xEE,0xEE,0xE1,0xEB,0xEF,0xE0,
        0x0E,0x0E,0x0E,0x0E,0x01,0x0B,0xFF,0xF0,0xFE,0xFE,0xFE,0xFE,0xF1,0xFB,0xFF,0xF0,
        0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,
        0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,
        0xE0,0xE0,0xEE,0xEE,0xEF,0xEF,0xEF,0xEF,0xEB,0xEE,0xE1,0xEE,0xF0,0xF0,0xE0,0xE0,
        0xE1,0xE1,0xE1,0xE1,0xE1,0xE1,0xE1,0x01,0xF1,0xF1,0xF1,0xF1,0xF1,0xF1,0xE1,0xE1,
        0xBE,0xBE,0xBE,0xBE,0xBE,0xBE,0xBE,0xBE,0xBE,0xBE,0xBE,0xBE,0xBE,0xBE,0xBE,0xBE,
        0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xED,0xE0,0xE0,0xE0,0xE0,0xE0,
        0x04,0x04,0x04,0xE4,0xE0,0xE0,0xE0,0xE0,0x01,0x0B,0x00,0xE0,0xE0,0xE0,0xE0,0xE0,
        0xE1,0xE1,0xE1,0xE1,0xE1,0xE1,0xE1,0xE1,0xFB,0xFB,0xEB,0xEB,0xEB,0xEB,0xEB,0xEB,
        0xEE,0xEE,0xE2,0xE0,0xEE,0xEE,0xEE,0xEE,0x03,0x00,0x02,0x00,0x00,0x01,0x00,0x00,
        0xFE,0xEE,0xEE,0xEE,0xE1,0xE1,0xF0,0xE0,0xEE,0xEE,0xEE,0xEE,0xEE,0xEE,0xEE,0xEE,
        0xE1,0xE1,0xE1,0xE1,0xE1,0xE1,0xF1,0xE1,0xEB,0xEB,0xED,0xE1,0xE0,0xE0,0xE0,0xE0,
        0xFF,0xE0,0xEF,0xEF,0xE0,0xE0,0xEE,0xEE,0xE0,0xE0,0xE0,0xE0,0xE0,0xE0,0xEE,0xFE
    };

    private static IEHookRuntime? _runtime;
    private static readonly object Gate = new();
    private static readonly Dictionary<(Type Type, int Index), nint> OriginalVirtualMethods = new();
    private static readonly Dictionary<nint, nint> OriginalProcedures = new();
    private static readonly List<string> DllHooks = new();

    /// <summary>Optional critical-error callback corresponding to the Delphi procedure variable.</summary>
    public static Action<string>? CriticalError { get; set; }

    public static IEHookRuntime? Runtime
    {
        get => _runtime;
        set => _runtime = value;
    }

    /// <summary>
    /// Decodes one legacy 32-bit x86 instruction. Return false for an unknown or truncated
    /// encoding. This mirrors the source's table-based decoder, rather than claiming full x86
    /// coverage; VEX/EVEX and newer encodings are outside its original scope too.
    /// </summary>
    public static bool GetAsmSize(ReadOnlySpan<byte> code, out byte size)
    {
        size = 1;
        if (code.IsEmpty) return false;
        int index = 0;
        var instructionPrefixes = new HashSet<byte>();
        while (index < code.Length && Prefixes.Contains(code[index]))
        {
            if (code[index] is OperandSizeOverride or AddressSizeOverride)
                instructionPrefixes.Add(code[index]);
            index++;
        }
        if (index >= code.Length) return false;
        byte opcode = code[index++];
        int prefixSize = index - 1;
        int opcodeSize;
        byte mask, shift;
        if (opcode == 0x0F)
        {
            if (index >= code.Length) return false;
            opcodeSize = 2;
            opcode = code[index++];
            mask = 0xF0;
            shift = 4;
        }
        else
        {
            opcodeSize = 1;
            mask = 0x0F;
            shift = 0;
        }

        byte opcodeType = (byte)((AsmConst[opcode] & mask) >> shift);
        if (opcodeType == 0x0F) return false;
        int decoded;
        if (opcodeType < 0x0E)
        {
            decoded = opcodeType + opcodeSize;
            if (decoded > opcodeSize + 6)
            {
                decoded -= 7;
                if (instructionPrefixes.Contains(OperandSizeOverride)) decoded -= 2;
            }
        }
        else
        {
            if (index + 1 >= code.Length) return false;
            byte modRm = code[index++];
            byte sib = code[index];
            decoded = ModRmByte(instructionPrefixes, opcodeSize, opcode, modRm, sib) + opcodeSize + 1;
        }
        decoded += prefixSize;
        if (decoded <= 0 || decoded > byte.MaxValue || decoded > code.Length) return false;
        size = (byte)decoded;
        return true;
    }

    /// <summary>Returns the byte count through the first RET instruction, or zero on malformed input.</summary>
    public static uint GetFunctionSize(ReadOnlySpan<byte> code, uint maxSize)
    {
        if (maxSize == 0) return 0;
        int limit = (int)Math.Min((uint)code.Length, maxSize);
        int offset = 0;
        try
        {
            while (offset < limit)
            {
                if (!GetAsmSize(code[offset..limit], out byte opSize)) opSize = 1;
                int opcodeOffset = offset;
                while (opcodeOffset < limit && Prefixes.Contains(code[opcodeOffset])) opcodeOffset++;
                if (opcodeOffset >= limit) return 0;
                if (ReturnOpcodes.Contains(code[opcodeOffset])) return (uint)(offset + opSize);
                offset += opSize;
            }
        }
        catch (ArgumentOutOfRangeException) { return 0; }
        // Delphi initializes Result to 1 and leaves that value when the bounded scan
        // reaches MaxSize without encountering a RET opcode.
        return 1;
    }

    /// <summary>Builds the five-byte E9 rel32 instruction written by the legacy JumpToMem.</summary>
    public static byte[] CreateRelativeJump(long instructionAddress, long targetAddress)
    {
        long delta = checked(targetAddress - checked(instructionAddress + 5));
        if (delta < int.MinValue || delta > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(targetAddress), "x86 relative jump target is out of range.");
        int displacement = (int)delta;
        return [0xE9, (byte)displacement, (byte)(displacement >> 8), (byte)(displacement >> 16), (byte)(displacement >> 24)];
    }

    // The following methods preserve the source API shape but delegate executable-memory changes
    // to an application-owned runtime. Returning null/false from the adapter follows the legacy
    // Try* conventions; no implicit write-protection bypass or arbitrary memory patching occurs.
    public static nint HookProcedureEx(nint procAddr, nint newProc, string procName)
    {
        if (procAddr == 0) throw new InvalidOperationException($"Cannot hook a null procedure (\"{procName}\").");
        IEHookRuntime runtime = RequireRuntime();
        nint trampoline = runtime.HookProcedure(procAddr, newProc, procName);
        lock (Gate) OriginalProcedures[procAddr] = trampoline;
        return trampoline;
    }

    public static bool UnhookProcedure(nint procAddr)
    {
        if (_runtime is not { } runtime) return false;
        bool result = runtime.UnhookProcedure(procAddr);
        if (result) lock (Gate) OriginalProcedures.Remove(procAddr);
        return result;
    }

    public static nint HookDllProcedureEx(string importModule, string exportModule, string procName, nint newProc)
    {
        IEHookRuntime runtime = RequireRuntime();
        nint import = runtime.GetModule(importModule);
        nint original = runtime.GetExport(exportModule, procName);
        nint trampoline = runtime.HookDllProcedure(import, exportModule, original, newProc,
            exportModule + "." + procName, canFail: false, unhook: false);
        lock (Gate) DllHooks.Add($"{importModule}|{exportModule}|{procName}");
        return trampoline;
    }

    public static bool TryHookDllProcedureEx(IReadOnlyList<string> importModules, string exportModule,
        string procName, nint newProc, out nint callProc, bool canFail)
    {
        IEHookRuntime runtime = RequireRuntime();
        nint oldProc = runtime.GetExport(exportModule, procName);
        bool hooked = false;
        foreach (string importModule in importModules)
        {
            nint module = runtime.GetModule(importModule);
            if (module == 0) continue;
            nint result = runtime.HookDllProcedure(module, exportModule, oldProc, newProc,
                exportModule + "." + procName, canFail, unhook: false);
            hooked |= result != 0;
        }
        callProc = oldProc; // source intentionally returns the exported procedure, not the IAT result
        return hooked;
    }

    public static bool TryHookProcedureEx(string exportModule, string procName, nint newProc, out nint callProc)
    {
        IEHookRuntime runtime = RequireRuntime();
        nint oldProc = runtime.GetExport(exportModule, procName);
        nint trampoline = oldProc == 0 ? 0 : runtime.HookProcedure(oldProc, newProc, procName);
        callProc = trampoline;
        if (trampoline != 0) lock (Gate) OriginalProcedures[oldProc] = trampoline;
        return trampoline != 0;
    }

    public static nint HookVirtualMethod(Type classType, int index, nint method)
    {
        ArgumentNullException.ThrowIfNull(classType);
        IEHookRuntime runtime = RequireRuntime();
        nint original = runtime.HookVirtualMethod(classType, index, method);
        lock (Gate) OriginalVirtualMethods[(classType, index)] = original;
        return original;
    }

    public static bool UnhookVirtualMethod(Type classType, int index)
    {
        if (_runtime is not { } runtime) return false;
        bool result = runtime.UnhookVirtualMethod(classType, index);
        if (result) lock (Gate) OriginalVirtualMethods.Remove((classType, index));
        return result;
    }

    public static void JumpToMem(Span<byte> address, long instructionAddress, long targetAddress)
    {
        if (address.Length < 5) throw new ArgumentException("A rel32 jump requires five writable bytes.", nameof(address));
        CreateRelativeJump(instructionAddress, targetAddress).CopyTo(address);
    }

    /// <summary>Runs a callback with Delphi SafeExec-style critical error wrapping.</summary>
    public static void SafeExec(Action action, string section)
    {
        ArgumentNullException.ThrowIfNull(action);
        try { action(); }
        catch (Exception error)
        {
            if (error is EIgnoreException) throw;
            if (CriticalError is { } critical)
            {
                critical($"{section} (Address: managed)");
                throw new OperationCanceledException("Critical error callback requested abort.", error);
            }
            throw new InvalidOperationException($"Critical error at: \"{section}\"\r\nError: \"{error.Message}\".", error);
        }
    }

    public sealed class EIgnoreException : Exception
    {
        public EIgnoreException(string? message = null) : base(message) { }
    }

    private static IEHookRuntime RequireRuntime() => _runtime ??
        throw new PlatformNotSupportedException("Executable-memory hooks require an explicit Windows x86 IEHookRuntime adapter.");

    private static int ModRmByte(HashSet<byte> prefixes, int opcodeSize, byte opcode, byte modRm, byte sib)
    {
        int mod = (modRm & ModRmMod) >> 6;
        int rm = modRm & ModRmRm;
        int result;
        if (!prefixes.Contains(AddressSizeOverride))
        {
            result = mod switch
            {
                0 when rm == 4 => 1 + (((sib & 7) == 5) ? 4 : 0),
                0 when rm == 5 => 4,
                1 when rm == 4 => 2,
                1 => 1,
                2 when rm == 4 => 5,
                2 => 4,
                _ => 0
            };
        }
        else
        {
            result = mod switch
            {
                0 when rm == 6 => 2,
                1 => 1,
                2 => 2,
                _ => 0
            };
        }

        if (opcodeSize == 1)
        {
            if (opcode is 0x6B or 0x80 or 0x82 or 0x83 or 0xC0 or 0xC1 or 0xC6) result++;
            else if (opcode is 0x69 or 0x81 or 0xC7) result += prefixes.Contains(OperandSizeOverride) ? 2 : 4;
            else if (opcode == 0xF6 && (modRm & 0x38) == 0) result++;
            else if (opcode == 0xF7 && (modRm & 0x38) == 0) result += prefixes.Contains(OperandSizeOverride) ? 2 : 4;
        }
        else if (opcode is 0x70 or 0x71 or 0x72 or 0x73 or 0xA4 or 0xAC or 0xBA or 0xC2 or 0xC4 or 0xC5 or 0xC6)
            result++;
        return result;
    }

    private static HashSet<byte> BuildRange(byte start, byte end) =>
        Enumerable.Range(start, end - start + 1).Select(i => (byte)i).ToHashSet();

    private static HashSet<byte> BuildShortJumps()
    {
        var result = Enumerable.Range(0x70, 0x10).Select(i => (byte)i).ToHashSet();
        result.UnionWith(new byte[] { 0xE0, 0xE1, 0xE2, 0xE3, 0xEB });
        return result;
    }
}
