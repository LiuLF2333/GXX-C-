// Managed compatibility facade for Common/MemoryModule.pas.
//
// The original exposes an opaque PMemoryModule plus MemoryLoadLibary,
// MemoryFreeLibrary and name/ordinal export lookup. PE image mapping is
// delegated to the existing, bounds-checked PE32 loader port in
// Client-HGE/Bass/DLLLoader.cs. That loader deliberately supports Windows x86
// only; it does not reproduce the Delphi unit's x64 DIR64 branch. Process
// attach/detach choices and PE32 TLS callbacks are handled by the backend.
// Native DLL loading executes arbitrary code and should only be used with
// trusted images.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using GameOfGeeM2.CSharp.ClientHge.Bass;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>An opaque loaded image corresponding to Delphi PMemoryModule.</summary>
public sealed class MemoryModule : IDisposable
{
    private readonly DllLoader _loader;
    private readonly Dictionary<int, string> _namedOrdinals;
    private bool _disposed;

    internal MemoryModule(DllLoader loader, Dictionary<int, string> namedOrdinals)
    {
        _loader = loader;
        _namedOrdinals = namedOrdinals;
    }

    public bool IsLoaded => !_disposed && _loader.IsLoaded;

    public IntPtr GetProcAddress(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return IsLoaded ? _loader.FindExport(name) : IntPtr.Zero;
    }

    /// <summary>
    /// Resolves a legacy PE ordinal. The existing DLLLoader API exposes named
    /// exports and function-table indexes; this maps named ordinals to their
    /// corresponding names. Unnamed ordinals require a future raw EAT API.
    /// </summary>
    public IntPtr GetProcAddress(int ordinal)
    {
        if (!IsLoaded || !_namedOrdinals.TryGetValue(ordinal, out string? name))
            return IntPtr.Zero;
        return _loader.FindExport(name);
    }

    public void Dispose(bool invokeDetach)
    {
        if (_disposed) return;
        _loader.Dispose(invokeDetach);
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    public void Dispose() => Dispose(invokeDetach: true);
}

/// <summary>Equivalent operations for the Delphi MemoryModule API.</summary>
public static class MemoryModuleLoader
{
    private const ushort DosSignature = 0x5A4D;
    private const uint PeSignature = 0x00004550;
    private const ushort ImageFileMachineI386 = 0x014C;
    private const ushort ImageFileMachineAmd64 = 0x8664;
    private const int ImageDirectoryEntryExport = 0;

    /// <summary>
    /// Source-compatible spelling (the original Delphi API misspells Library).
    /// RunCode retains validation stages 0-6; mapping/import/entry-point failures
    /// from the shared PE32 loader are reported at stage 7 because that API
    /// intentionally does not expose its internal sub-stages.
    /// </summary>
    public static MemoryModule? MemoryLoadLibary(
        ReadOnlyMemory<byte> memData,
        ref int runCode,
        bool isProcessAttach = true)
    {
        runCode = 0;
        ReadOnlySpan<byte> image = memData.Span;
        if (image.Length < 64) return null;

        runCode = 1;
        if (ReadUInt16(image, 0) != DosSignature) return null;

        int peOffset;
        try { peOffset = checked((int)ReadUInt32(image, 0x3c)); }
        catch (Exception ex) when (ex is OverflowException or ArgumentOutOfRangeException) { return null; }

        runCode = 2;
        if (!HasRange(image.Length, peOffset, 24)) return null;

        runCode = 3;
        if (ReadUInt32(image, peOffset) != PeSignature) return null;

        runCode = 4;
        ushort machine = ReadUInt16(image, peOffset + 4);
        ushort expectedMachine = Environment.Is64BitProcess ? ImageFileMachineAmd64 : ImageFileMachineI386;
        if (machine != expectedMachine) return null;

        runCode = 5;
        ushort optionalHeaderSize = ReadUInt16(image, peOffset + 20);
        ushort expectedMagic = machine == ImageFileMachineAmd64 ? (ushort)0x20b : (ushort)0x10b;
        ushort minimumOptionalSize = machine == ImageFileMachineAmd64 ? (ushort)112 : (ushort)96;
        if (optionalHeaderSize < minimumOptionalSize || !HasRange(image.Length, checked(peOffset + 24), optionalHeaderSize)) return null;
        int optionalOffset = peOffset + 24;
        ushort magic = ReadUInt16(image, optionalOffset);
        uint sectionAlignment = ReadUInt32(image, optionalOffset + 32);
        if (magic != expectedMagic || sectionAlignment == 0 || (sectionAlignment & 1) != 0) return null;

        runCode = 6;
        if (Environment.Is64BitProcess)
        {
            // MemoryModuleDef supports AMD64, but the current backing DLLLoader
            // is explicitly PE32/x86. Reject after matching the source's earlier
            // validation stages rather than misreporting a machine mismatch.
            Debug.WriteLine("MemoryModule: x64 PE mapping is not available through the current backend.");
            return null;
        }
        byte[] imageBytes = memData.ToArray();
        Dictionary<int, string> ordinals;
        try
        {
            if (!TryGetNamedOrdinals(imageBytes, peOffset, optionalOffset, optionalHeaderSize, out ordinals))
                return null;
        }
        catch (Exception ex) when (ex is OverflowException or InvalidDataException or ArgumentOutOfRangeException)
        {
            return null;
        }

        var loader = new DllLoader();
        try
        {
            using var stream = new MemoryStream(memData.ToArray(), writable: false);
            runCode = 7;
            if (!loader.Load(stream, invokeEntryPoint: isProcessAttach))
            {
                loader.Dispose();
                return null;
            }

            runCode = 19;
            return new MemoryModule(loader, ordinals);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"MemoryModule: load failed: {ex.Message}");
            loader.Dispose();
            return null;
        }
    }

    public static MemoryModule? MemoryLoadLibrary(
        ReadOnlyMemory<byte> memData,
        ref int runCode,
        bool isProcessAttach = true) => MemoryLoadLibary(memData, ref runCode, isProcessAttach);

    public static MemoryModule? MemoryLoadLibary(
        byte[] memData,
        int memSize,
        ref int runCode,
        bool isProcessAttach = true)
    {
        ArgumentNullException.ThrowIfNull(memData);
        if (memSize < 0 || memSize > memData.Length)
        {
            runCode = 0;
            return null;
        }
        return MemoryLoadLibary(memData.AsMemory(0, memSize), ref runCode, isProcessAttach);
    }

    /// <summary>Calls backend unload, optionally suppressing DLL_PROCESS_DETACH.</summary>
    public static void MemoryFreeLibrary(MemoryModule? module, bool isProcessDetach = true)
    {
        if (module is null) return;
        module.Dispose(invokeDetach: isProcessDetach);
    }

    public static IntPtr MemoryGetProcAddress(MemoryModule? module, string? name) =>
        module is null || name is null ? IntPtr.Zero : module.GetProcAddress(name);

    public static IntPtr MemoryGetProcAddress(MemoryModule? module, ReadOnlySpan<byte> ansiName)
    {
        if (module is null) return IntPtr.Zero;
        int length = ansiName.IndexOf((byte)0);
        if (length >= 0) ansiName = ansiName[..length];
        return module.GetProcAddress(Encoding.ASCII.GetString(ansiName));
    }

    public static IntPtr MemoryGetProcAddress(MemoryModule? module, int ordinal) =>
        module is null ? IntPtr.Zero : module.GetProcAddress(ordinal);

    private static bool TryGetNamedOrdinals(
        byte[] file,
        int peOffset,
        int optionalOffset,
        ushort optionalHeaderSize,
        out Dictionary<int, string> result)
    {
        result = new Dictionary<int, string>();
        if (optionalHeaderSize < 96) return false;
        uint directoryCount = ReadUInt32(file, optionalOffset + 92);
        if (directoryCount <= ImageDirectoryEntryExport) return true;

        int exportDirectoryEntry = optionalOffset + 96 + ImageDirectoryEntryExport * 8;
        if (!HasRange(file.Length, exportDirectoryEntry, 8)) return false;
        uint exportRva = ReadUInt32(file, exportDirectoryEntry);
        uint exportSize = ReadUInt32(file, exportDirectoryEntry + 4);
        if (exportRva == 0 || exportSize == 0) return true;

        int sectionsOffset = checked(optionalOffset + optionalHeaderSize);
        ushort sectionCount = ReadUInt16(file, peOffset + 6);
        ushort magic = ReadUInt16(file, optionalOffset);
        if (magic != 0x10b) return false;
        uint sizeOfHeaders = ReadUInt32(file, optionalOffset + 60);

        bool TryRvaToFileOffset(uint rva, uint length, out int fileOffset)
        {
            fileOffset = 0;
            if (rva < sizeOfHeaders && HasRange(file.Length, checked((int)rva), length))
            {
                fileOffset = checked((int)rva);
                return true;
            }

            for (int i = 0; i < sectionCount; i++)
            {
                int section = checked(sectionsOffset + i * 40);
                if (!HasRange(file.Length, section, 40)) return false;
                uint virtualSize = ReadUInt32(file, section + 8);
                uint virtualAddress = ReadUInt32(file, section + 12);
                uint rawSize = ReadUInt32(file, section + 16);
                uint rawPointer = ReadUInt32(file, section + 20);
                uint span = Math.Max(virtualSize, rawSize);
                if (rva < virtualAddress || rva - virtualAddress > span) continue;
                uint delta = rva - virtualAddress;
                if (delta > rawSize || length > rawSize - delta) return false;
                uint raw = checked(rawPointer + delta);
                if (!HasRange(file.Length, checked((int)raw), length)) return false;
                fileOffset = checked((int)raw);
                return true;
            }
            return false;
        }

        if (!TryRvaToFileOffset(exportRva, 40, out int exportOffset)) return false;
        uint ordinalBase = ReadUInt32(file, exportOffset + 16);
        uint functionCount = ReadUInt32(file, exportOffset + 20);
        uint nameCount = ReadUInt32(file, exportOffset + 24);
        uint namesRva = ReadUInt32(file, exportOffset + 32);
        uint ordinalsRva = ReadUInt32(file, exportOffset + 36);
        if (nameCount > 1_000_000 || functionCount > 1_000_000) return false;
        if (!TryRvaToFileOffset(namesRva, checked(nameCount * 4), out int namesOffset) ||
            !TryRvaToFileOffset(ordinalsRva, checked(nameCount * 2), out int ordinalsOffset)) return false;

        for (uint i = 0; i < nameCount; i++)
        {
            uint nameRva = ReadUInt32(file, checked(namesOffset + (int)i * 4));
            ushort functionIndex = ReadUInt16(file, checked(ordinalsOffset + (int)i * 2));
            if (functionIndex >= functionCount) continue;
            if (!TryRvaToFileOffset(nameRva, 1, out int nameOffset)) continue;
            int end = nameOffset;
            while (end < file.Length && file[end] != 0) end++;
            if (end == file.Length) continue;
            string name = Encoding.ASCII.GetString(file.AsSpan(nameOffset, end - nameOffset));
            uint ordinal = checked(ordinalBase + functionIndex);
            if (ordinal <= int.MaxValue) result.TryAdd((int)ordinal, name);
        }
        return true;
    }

    private static bool HasRange(int total, int offset, uint size) =>
        offset >= 0 && offset <= total && size <= (uint)(total - offset);

    private static ushort ReadUInt16(ReadOnlySpan<byte> data, int offset)
    {
        if (!HasRange(data.Length, offset, 2)) throw new InvalidDataException("Truncated PE structure.");
        return (ushort)(data[offset] | (data[offset + 1] << 8));
    }

    private static uint ReadUInt32(ReadOnlySpan<byte> data, int offset)
    {
        if (!HasRange(data.Length, offset, 4)) throw new InvalidDataException("Truncated PE structure.");
        return (uint)(data[offset] | (data[offset + 1] << 8) |
            (data[offset + 2] << 16) | (data[offset + 3] << 24));
    }
}
