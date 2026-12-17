// Managed compatibility layer for GameOfGeeM2/M2Engine/EHookLIB.pas.
// The source is an x86 Delphi/EurekaLog detour unit. Import-table and raw VMT
// patching are provided for Windows x86. Inline procedure trampolines are
// deliberately not guessed: the Delphi implementation relocates x86 machine
// code and is coupled to its exact calling convention and compiler output.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine;

public class EHookError : Exception
{
    public EHookError(string message) : base(message) { }
    public EHookError(string message, Exception innerException) : base(message, innerException) { }
}

public sealed class EProcNull : EHookError { public EProcNull(string message) : base(message) { } }
public sealed class EHookingError : EHookError { public EHookingError(string message) : base(message) { } }
public sealed class ESharedArea : EHookError { public ESharedArea(string message) : base(message) { } }
public sealed class EIgnoreException : Exception { public EIgnoreException(string message) : base(message) { } }

/// <summary>
/// Reimplementation of the portable parts of EHookLIB. The source's class-VMT
/// parameter is a Delphi x86 pointer; in managed code callers must pass that
/// raw VMT address explicitly. Inline code detours require a separately audited
/// native x86 backend and throw <see cref="PlatformNotSupportedException"/>.
/// </summary>
public static class EHookLIB
{
    private const uint PageExecuteReadWrite = 0x40;
    private const uint ImageNtSignature = 0x00004550;
    private const int MaxImportDescriptors = 4096;
    private const int MaxThunkEntries = 65536;
    private const int MaxImportModuleNameLength = 260;

    private readonly record struct VmtKey(nint Vmt, int Index);
    private sealed record VmtPatch(nint Original, nint Replacement);
    private sealed record ImportPatch(nint ImportModule, string ExportModule, nint Slot,
        nint Original, nint Replacement);

    private static readonly object Gate = new();
    private static readonly Dictionary<VmtKey, VmtPatch> VmtPatches = new();
    private static readonly List<ImportPatch> ImportPatches = new();

    /// <summary>
    /// Windows ACP used by Delphi AnsiString/PAnsiChar conversions. Non-Windows
    /// and unavailable-ACP hosts fall back to byte-preserving Latin-1.
    /// </summary>
    public static Encoding LegacyAnsiEncoding { get; } = CreateLegacyAnsiEncoding();

    /// <summary>Equivalent to Delphi's CriticalError procedure variable.</summary>
    public static Action<string>? CriticalError { get; set; }

    public static bool IsNativeX86 => OperatingSystem.IsWindows() && IntPtr.Size == 4;

    /// <summary>
    /// Decodes one instruction using the exact 256-byte opcode-class table from
    /// the Delphi source. Returns false for unsupported/truncated instructions.
    /// </summary>
    public static bool GetAsmSize(ReadOnlySpan<byte> code, out byte size)
    {
        size = 1;
        if (code.IsEmpty) return false;

        int cursor = 0;
        bool operand16 = false;
        bool address16 = false;
        while (cursor < code.Length && IsPrefix(code[cursor]))
        {
            operand16 |= code[cursor] == 0x66;
            address16 |= code[cursor] == 0x67;
            cursor++;
            if (cursor >= 15) return false;
        }
        if (cursor >= code.Length) return false;

        int prefixSize = cursor;
        byte opcode = code[cursor++];
        int opcodeSize;
        int mask;
        int shift;
        if (opcode == 0x0f)
        {
            if (cursor >= code.Length) return false;
            opcodeSize = 2;
            opcode = code[cursor++];
            mask = 0xf0;
            shift = 4;
        }
        else
        {
            opcodeSize = 1;
            mask = 0x0f;
            shift = 0;
        }

        byte opType = (byte)((AsmConst[opcode] & mask) >> shift);
        if (opType == 0x0f) return false;
        int instructionSize;
        if (opType < 0x0e)
        {
            instructionSize = opType + opcodeSize;
            if (instructionSize > opcodeSize + 6)
            {
                instructionSize -= 7;
                if (operand16) instructionSize -= 2;
            }
        }
        else
        {
            if (cursor >= code.Length) return false;
            byte modRm = code[cursor++];
            byte sid = cursor < code.Length ? code[cursor] : (byte)0;
            instructionSize = ModRmByte(address16, operand16, opcodeSize, opcode, modRm, sid) + opcodeSize + 1;
        }
        instructionSize += prefixSize;
        if (instructionSize < 1 || instructionSize > 15 || instructionSize > code.Length)
            return false;
        size = checked((byte)instructionSize);
        return true;
    }

    /// <summary>Reads and measures native code only when the pointer is readable.</summary>
    public static bool GetAsmSize(nint start, out byte size)
    {
        size = 1;
        if (!IsNativeX86 || start == 0) return false;
        Span<byte> bytes = stackalloc byte[15];
        if (!TryReadMemory(start, bytes, out int read) || read == 0) return false;
        return GetAsmSize(bytes[..read], out size);
    }

    /// <summary>Measures x86 code up to the first return instruction.</summary>
    public static uint GetFunctionSize(nint address, uint maxSize)
    {
        if (maxSize == 0 || !IsNativeX86 || address == 0) return 0;
        uint measured = 0;
        Span<byte> code = stackalloc byte[15];
        while (measured < maxSize)
        {
            if (!TryReadMemory(address + checked((int)measured), code, out int read) || read == 0)
                return 0;
            if (!GetAsmSize(code[..read], out byte instructionSize))
                instructionSize = 1;
            int opcodeIndex = 0;
            while (opcodeIndex < instructionSize && IsPrefix(code[opcodeIndex])) opcodeIndex++;
            if (opcodeIndex < instructionSize && IsReturn(code[opcodeIndex]))
                return checked(measured + instructionSize);
            measured = checked(measured + instructionSize);
        }
        return 1;
    }

    /// <summary>Write an x86 E9 relative jump into writable executable memory.</summary>
    public static void JumpToMem(nint address, nint jump)
    {
        EnsureNativeX86();
        if (address == 0) throw new ArgumentNullException(nameof(address));
        if (jump == 0) throw new ArgumentNullException(nameof(jump));
        int distance = unchecked((int)jump - (int)address - 5);
        Span<byte> patch = stackalloc byte[5];
        patch[0] = 0xe9;
        MemoryMarshal.Write(patch[1..], in distance);
        WriteNativeMemory(address, patch);
    }

    /// <summary>
    /// Inline trampolines from the original Delphi implementation are not safely
    /// reproducible without a native x86 instruction-relocation backend.
    /// </summary>
    public static nint HookProcedureEx(nint procAddress, nint newProc, string procName)
    {
        if (procAddress == 0) throw new EProcNull(string.Format("Cannot hook a null procedure (\"{0}\").", procName));
        EnsureNativeX86();
        throw new PlatformNotSupportedException(
            "Inline procedure hooking requires a separately audited native x86 trampoline/relocation backend.");
    }

    public static bool UnhookProcedure(nint procAddress)
    {
        // The Delphi operation frees a trampoline created by HookProcedureEx.
        // This port creates no such trampoline, so it cannot claim to unhook one.
        return false;
    }

    /// <summary>
    /// Hooks a raw Delphi x86 VMT slot. Pass the VMT base address, not a .NET Type.
    /// </summary>
    public static nint HookVirtualMethod(nint classVmt, int index, nint method)
    {
        EnsureNativeX86();
        if (classVmt == 0) throw new ArgumentNullException(nameof(classVmt));
        if (method == 0) throw new ArgumentNullException(nameof(method));
        if (index < 0 || index > 4096) throw new ArgumentOutOfRangeException(nameof(index));
        nint slot = classVmt + checked(index * 4);
        lock (Gate)
        {
            nint current = unchecked((nint)(uint)Marshal.ReadInt32(slot));
            var key = new VmtKey(classVmt, index);
            if (current == method)
                return VmtPatches.TryGetValue(key, out VmtPatch? previous) ? previous.Original : 0;
            WritePointer(slot, method);
            VmtPatches[key] = new VmtPatch(current, method);
            return current;
        }
    }

    public static bool UnhookVirtualMethod(nint classVmt, int index)
    {
        if (!IsNativeX86 || classVmt == 0 || index < 0) return false;
        var key = new VmtKey(classVmt, index);
        lock (Gate)
        {
            if (!VmtPatches.TryGetValue(key, out VmtPatch? patch)) return false;
            WritePointer(classVmt + checked(index * 4), patch.Original);
            VmtPatches.Remove(key);
            return true;
        }
    }

    /// <summary>
    /// Replaces matching function pointers in a loaded PE32 import address table.
    /// The import module must already be loaded and must be a 32-bit Windows image.
    /// </summary>
    public static nint HookDllProcedureEx(string importModule, string exportModule,
        string procName, nint newProc)
    {
        EnsureNativeX86();
        nint import = GetModuleHandle(importModule);
        nint exported = GetModuleHandle(exportModule);
        nint original = exported == 0 ? 0 : GetProcAddress(exported, procName);
        if (import == 0) throw new EHookingError($"Import module '{importModule}' is not loaded.");
        if (original == 0) throw new EHookingError($"Cannot resolve export '{exportModule}.{procName}'.");
        bool hooked = PatchImports(import, exportModule, original, newProc, false);
        if (!hooked) throw new EHookingError($"Cannot hook the procedure '{exportModule}.{procName}'.");
        return original;
    }

    public static bool TryHookDllProcedureEx(IReadOnlyList<string> importModules,
        string exportModule, string procName, nint newProc, out nint callProc, bool canFail)
    {
        EnsureNativeX86();
        nint exportHandle = GetModuleHandle(exportModule);
        nint original = exportHandle == 0 ? 0 : GetProcAddress(exportHandle, procName);
        if (original == 0)
        {
            callProc = 0;
            if (!canFail) throw new EHookingError($"Cannot resolve export '{exportModule}.{procName}'.");
            return false;
        }

        bool any = false;
        foreach (string name in importModules)
        {
            nint module = GetModuleHandle(name);
            if (module != 0) any |= PatchImports(module, exportModule, original, newProc, canFail);
        }
        callProc = original;
        return any;
    }

    public static bool TryHookProcedureEx(string exportModule, string procName,
        nint newProc, out nint callProc)
    {
        EnsureNativeX86();
        nint module = GetModuleHandle(exportModule);
        nint original = module == 0 ? 0 : GetProcAddress(module, procName);
        if (original == 0) { callProc = 0; return false; }
        callProc = HookProcedureEx(original, newProc, procName);
        return callProc != 0;
    }

    /// <summary>Restores all imports and VMT slots patched through this class.</summary>
    public static void Done()
    {
        lock (Gate)
        {
            for (int i = ImportPatches.Count - 1; i >= 0; i--)
            {
                ImportPatch p = ImportPatches[i];
                if (TryReadInt32(p.Slot, out int value) && unchecked((uint)value) == unchecked((uint)p.Replacement))
                    WritePointer(p.Slot, p.Original);
                ImportPatches.RemoveAt(i);
            }
            foreach (var pair in VmtPatches)
                WritePointer(pair.Key.Vmt + checked(pair.Key.Index * 4), pair.Value.Original);
            VmtPatches.Clear();
        }
    }

    public static void SafeExec(Action action, string section)
    {
        try { action(); }
        catch (EIgnoreException) { throw; }
        catch (Exception ex)
        {
            string details = $"Critical error at: \"{section}\"{Environment.NewLine}Error: \"{ex.Message}\".";
            if (CriticalError is not null)
            {
                CriticalError($"{section} (Address unavailable in managed code)");
                throw new OperationCanceledException(details, ex);
            }
            throw new EHookError(details, ex);
        }
    }

    private static bool PatchImports(nint image, string exportModule, nint oldProc, nint newProc, bool canFail)
    {
        if (!TryReadInt32(image + 0x3c, out int lfanew) || lfanew <= 0 || lfanew > 0x100000)
            return Fail("Invalid PE image.", canFail);
        nint nt = image + lfanew;
        if (!TryReadUInt32(nt, out uint sig) || sig != ImageNtSignature ||
            !TryReadUInt16(nt + 24, out ushort optionalMagic) || optionalMagic != 0x10b)
            return Fail("Only loaded PE32 images are supported.", canFail);
        if (!TryReadUInt32(nt + 24 + 104, out uint importRva) || importRva == 0)
            return Fail("The image has no import table.", canFail);

        bool found = false;
        for (int i = 0; i < MaxImportDescriptors; i++)
        {
            nint descriptor = image + checked((int)importRva) + i * 20;
            if (!TryReadUInt32(descriptor + 12, out uint nameRva) || nameRva == 0) break;
            if (!TryReadUInt32(descriptor + 16, out uint thunkRva) || thunkRva == 0) break;
            string moduleName = ReadAnsiZ(image + checked((int)nameRva), MaxImportModuleNameLength);
            if (!string.Equals(moduleName, exportModule, StringComparison.OrdinalIgnoreCase)) continue;

            for (int j = 0; j < MaxThunkEntries; j++)
            {
                nint slot = image + checked((int)thunkRva) + j * 4;
                if (!TryReadInt32(slot, out int raw) || raw == 0) break;
                nint current = unchecked((nint)(uint)raw);
                if (current != oldProc) continue;
                WritePointer(slot, newProc);
                found = true;
                lock (Gate) ImportPatches.Add(new ImportPatch(image, moduleName, slot, oldProc, newProc));
            }
        }
        if (!found && !canFail) throw new EHookingError($"Cannot hook the procedure '{exportModule}'.");
        return found;
    }

    private static bool Fail(string message, bool canFail)
    {
        if (canFail) return false;
        throw new EHookingError(message);
    }

    private static void WritePointer(nint address, nint value)
    {
        EnsureNativeX86();
        uint old;
        if (!VirtualProtect(address, (nuint)4, PageExecuteReadWrite, out old))
            throw new EHookingError("VirtualProtect failed while patching native memory.");
        try
        {
            Marshal.WriteInt32(address, unchecked((int)(uint)value));
            FlushInstructionCache(GetCurrentProcess(), address, (nuint)4);
        }
        finally { VirtualProtect(address, (nuint)4, old, out _); }
    }

    private static void WriteNativeMemory(nint address, ReadOnlySpan<byte> bytes)
    {
        uint old;
        if (!VirtualProtect(address, (nuint)bytes.Length, PageExecuteReadWrite, out old))
            throw new EHookingError("VirtualProtect failed while writing native memory.");
        try
        {
            byte[] copy = bytes.ToArray();
            Marshal.Copy(copy, 0, address, copy.Length);
            FlushInstructionCache(GetCurrentProcess(), address, (nuint)copy.Length);
        }
        finally { VirtualProtect(address, (nuint)bytes.Length, old, out _); }
    }

    private static bool TryReadMemory(nint address, Span<byte> destination, out int bytesRead)
    {
        byte[] buffer = new byte[destination.Length];
        bool ok = ReadProcessMemory(GetCurrentProcess(), address, buffer, (nuint)buffer.Length, out nuint count);
        bytesRead = checked((int)Math.Min((ulong)count, (ulong)destination.Length));
        buffer.AsSpan(0, bytesRead).CopyTo(destination);
        return ok || bytesRead > 0;
    }

    private static bool TryReadInt32(nint address, out int value)
    {
        Span<byte> bytes = stackalloc byte[4];
        if (TryReadMemory(address, bytes, out int read) && read == 4)
        { value = MemoryMarshal.Read<int>(bytes); return true; }
        value = 0; return false;
    }

    private static bool TryReadUInt32(nint address, out uint value)
    {
        bool ok = TryReadInt32(address, out int raw); value = unchecked((uint)raw); return ok;
    }

    private static bool TryReadUInt16(nint address, out ushort value)
    {
        Span<byte> bytes = stackalloc byte[2];
        if (TryReadMemory(address, bytes, out int read) && read == 2)
        { value = MemoryMarshal.Read<ushort>(bytes); return true; }
        value = 0; return false;
    }

    private static string ReadAnsiZ(nint address, int maxLength)
    {
        if (maxLength <= 0) return string.Empty;
        int limit = Math.Min(maxLength, MaxImportModuleNameLength);
        byte[] bytes = new byte[limit];
        int length = 0;
        Span<byte> one = stackalloc byte[1];
        for (int i = 0; i < limit; i++)
        {
            if (!TryReadMemory(address + i, one, out int read) || read != 1 || one[0] == 0) break;
            bytes[length++] = one[0];
        }
        return DecodeAnsiZ(bytes.AsSpan(0, length));
    }

    /// <summary>
    /// Decodes a bounded Delphi PAnsiChar-style buffer: at most
    /// <paramref name="maximumBytes"/> bytes are examined and the first NUL
    /// terminates the string. Callers may supply an explicit ACP encoding.
    /// </summary>
    internal static string DecodeAnsiZ(ReadOnlySpan<byte> bytes, Encoding? encoding = null,
        int maximumBytes = int.MaxValue)
    {
        if (maximumBytes < 0) throw new ArgumentOutOfRangeException(nameof(maximumBytes));
        int count = Math.Min(bytes.Length, maximumBytes);
        if (count == 0) return string.Empty;
        ReadOnlySpan<byte> bounded = bytes[..count];
        int terminator = bounded.IndexOf((byte)0);
        if (terminator >= 0) bounded = bounded[..terminator];
        return bounded.IsEmpty ? string.Empty : (encoding ?? LegacyAnsiEncoding).GetString(bounded);
    }

    internal static Encoding CreateLegacyAnsiEncoding(bool isWindows, Func<int> getAnsiCodePage)
    {
        ArgumentNullException.ThrowIfNull(getAnsiCodePage);
        if (isWindows)
        {
            Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
            try
            {
                int codePage = getAnsiCodePage();
                return Encoding.GetEncoding(codePage,
                    EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
            }
            catch (Exception error) when (error is ArgumentException or NotSupportedException or
                DllNotFoundException or EntryPointNotFoundException)
            {
            }
        }
        return Encoding.Latin1;
    }

    private static Encoding CreateLegacyAnsiEncoding() =>
        CreateLegacyAnsiEncoding(OperatingSystem.IsWindows(), ReadAnsiCodePage);

    private static int ReadAnsiCodePage() => checked((int)GetACP());

    private static void EnsureNativeX86()
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("EHookLIB requires Windows.");
        if (IntPtr.Size != 4) throw new PlatformNotSupportedException("EHookLIB native patching supports only the original x86 process ABI.");
    }

    private static bool IsPrefix(byte b) => b is 0xf0 or 0xf2 or 0xf3 or 0x2e or 0x36 or 0x3e or 0x26 or 0x64 or 0x65 or 0x66 or 0x67;
    internal static bool IsReturn(byte b) => b is >= 0xc2 and <= 0xcb;

    private static byte ModRmByte(bool address16, bool operand16, int opCodeSize, byte opCode, byte modRm, byte sid)
    {
        int mod = modRm >> 6;
        int rm = modRm & 7;
        int result;
        if (!address16)
        {
            result = mod switch
            {
                0 => rm == 4 ? 1 + (((sid & 7) == 5) ? 4 : 0) : rm == 5 ? 4 : 0,
                1 => rm == 4 ? 2 : 1,
                2 => rm == 4 ? 5 : 4,
                _ => 0
            };
        }
        else result = mod switch { 0 => rm == 6 ? 2 : 0, 1 => 1, 2 => 2, _ => 0 };

        if (opCodeSize == 1)
        {
            if (opCode is 0x6b or 0x80 or 0x82 or 0x83 or 0xc0 or 0xc1 or 0xc6) result++;
            else if (opCode is 0x69 or 0x81 or 0xc7) result += operand16 ? 2 : 4;
            else if ((opCode == 0xf6 || opCode == 0xf7) && (modRm & 0x38) == 0)
                result += opCode == 0xf6 ? 1 : operand16 ? 2 : 4;
        }
        else if (opCode is 0x70 or 0x71 or 0x72 or 0x73 or 0xa4 or 0xac or 0xba or 0xc2 or 0xc4 or 0xc5 or 0xc6) result++;
        return checked((byte)result);
    }

    // Native calls are gated by EnsureNativeX86, so CharSet.Ansi uses Windows ACP
    // here and never reaches .NET's UTF-8 ANSI fallback on non-Windows hosts.
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, EntryPoint = "GetModuleHandleA", SetLastError = true)]
    private static extern nint GetModuleHandle(string moduleName);
    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, EntryPoint = "GetProcAddress", SetLastError = true)]
    private static extern nint GetProcAddress(nint module, string procName);
    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
    [DllImport("kernel32.dll")] private static extern nint GetCurrentProcess();
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool VirtualProtect(nint address, nuint size, uint protect, out uint oldProtect);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool FlushInstructionCache(nint process, nint address, nuint size);
    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ReadProcessMemory(nint process, nint address, [Out] byte[] buffer, nuint size, out nuint bytesRead);

    // Copied byte-for-byte from the source's x86 instruction-length table.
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
}
