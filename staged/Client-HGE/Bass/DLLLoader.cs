using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.ClientHge.Bass;

/// <summary>
/// Loads a 32-bit PE DLL from a stream by mapping its image, applying base
/// relocations, resolving imports, setting section protections, running PE32
/// TLS callbacks, and optionally invoking DllMain. This is the managed
/// counterpart of the original Delphi DLLLoader.
/// </summary>
/// <remarks>
/// The original unit is specifically a PE32/I386 loader and uses 32-bit pointer
/// arithmetic. Consequently this implementation must run as a 32-bit Windows
/// process. Loading arbitrary native images is inherently unsafe; only load
/// trusted DLL files. Compiler/VCL support code from the original Delphi image
/// is not emulated here.
/// </remarks>
public sealed unsafe class DllLoader : IDisposable
{
    public const uint ImportedNameOffset = 2;
    public const uint ImageOrdinalFlag32 = 0x80000000;
    public const uint ImageOrdinalMask32 = 0x0000FFFF;
    public const uint DllProcessDetach = 0;
    public const uint DllProcessAttach = 1;

    private const uint MemCommit = 0x1000;
    private const uint MemReserve = 0x2000;
    private const uint MemRelease = 0x8000;
    private const uint PageNoAccess = 0x01;
    private const uint PageReadOnly = 0x02;
    private const uint PageReadWrite = 0x04;
    private const uint PageWriteCopy = 0x08;
    private const uint PageExecute = 0x10;
    private const uint PageExecuteRead = 0x20;
    private const uint PageExecuteReadWrite = 0x40;
    private const uint PageExecuteWriteCopy = 0x80;
    private const uint PageNoCache = 0x200;
    private const uint ImageScnMemExecute = 0x20000000;
    private const uint ImageScnMemRead = 0x40000000;
    private const uint ImageScnMemWrite = 0x80000000;
    private const uint ImageScnMemNotCached = 0x04000000;
    private const int ImageDirectoryEntryExport = 0;
    private const int ImageDirectoryEntryImport = 1;
    private const int ImageDirectoryEntryTls = 9;
    private const int ImageDirectoryEntryBaseReloc = 5;
    private const uint ImageRelBasedAbsolute = 0;
    private const uint ImageRelBasedHigh = 1;
    private const uint ImageRelBasedLow = 2;
    private const uint ImageRelBasedHighLow = 3;

    private readonly List<ExternalLibrary> _externalLibraries = new();
    private readonly List<ImportedLibrary> _imports = new();
    private readonly List<ExportedFunction> _exports = new();
    private readonly Dictionary<string, IntPtr> _exportsByName = new(StringComparer.Ordinal);
    private readonly List<Section> _sections = new();
    private IntPtr _imageBase;
    private uint _imageSize;
    private delegate* unmanaged[Stdcall]<void*, uint, void*, byte> _dllEntry;
    private bool _entryAttached;
    private bool _initialized;
    private bool _disposed;

    public bool IsLoaded => _imageBase != IntPtr.Zero;

    /// <summary>Maps a PE32/I386 DLL from the current stream position.</summary>
    public bool Load(Stream stream, bool invokeEntryPoint = true)
    {
        // TDLLLoader.Load returns False when its TStream argument is nil.
        if (stream is null) return false;
        EnsureSupportedProcess();
        Unload();

        if (!stream.CanRead || !stream.CanSeek)
            throw new ArgumentException("The PE stream must be readable and seekable.", nameof(stream));

        try
        {
            stream.Position = 0;
            var image = ReadAll(stream);
            var headers = ParseHeaders(image);
            AllocateAndCopyImage(image, headers);
            ApplyRelocations(headers);
            ResolveImports(headers);
            ProtectSections();
            ExecuteTlsCallbacks(headers);
            AttachEntryPoint(headers, invokeEntryPoint);
            ReadExports(headers);
            _initialized = true;
            return true;
        }
        catch
        {
            // Delphi's failed-load path calls MemoryFreeLibrary(..., False),
            // so it releases imports and image pages without DLL_PROCESS_DETACH.
            Unload(invokeDetach: false);
            return false;
        }
    }

    /// <summary>Calls DLL_PROCESS_DETACH and releases the mapped image and imports.</summary>
    public bool Unload(bool invokeDetach = true)
    {
        if (_imageBase == IntPtr.Zero && _externalLibraries.Count == 0)
            return true;

        if (invokeDetach && (_entryAttached || _initialized) && _dllEntry != null)
        {
            try { _dllEntry(_imageBase.ToPointer(), DllProcessDetach, null); }
            catch { /* Native DllMain exceptions cannot safely cross this boundary. */ }
        }

        foreach (var section in _sections)
        {
            if (section.Base != IntPtr.Zero)
                VirtualFree(section.Base, UIntPtr.Zero, MemRelease);
        }
        _sections.Clear();

        if (_imageBase != IntPtr.Zero)
            VirtualFree(_imageBase, UIntPtr.Zero, MemRelease);
        _imageBase = IntPtr.Zero;
        _imageSize = 0;
        _dllEntry = null;
        _entryAttached = false;
        _initialized = false;

        foreach (var library in _externalLibraries)
        {
            if (library.Handle != IntPtr.Zero)
                FreeLibrary(library.Handle);
        }
        _externalLibraries.Clear();
        _imports.Clear();
        _exports.Clear();
        _exportsByName.Clear();
        return true;
    }

    /// <summary>Returns a named exported function, including forwarded exports.</summary>
    public IntPtr FindExport(string functionName)
    {
        ArgumentNullException.ThrowIfNull(functionName);
        return _exportsByName.TryGetValue(functionName, out var address) ? address : IntPtr.Zero;
    }

    /// <summary>Finds an export by its zero-based function-table index.</summary>
    public IntPtr FindExportPerIndex(int functionIndex)
    {
        foreach (var export in _exports)
            if (export.Index == functionIndex)
                return export.FunctionPointer;
        return IntPtr.Zero;
    }

    /// <summary>Returns export names in ordinal, case-sensitive sorted order.</summary>
    public List<string> GetExportList()
    {
        var result = new List<string>(_exports.Count);
        foreach (var export in _exports)
            result.Add(export.Name);
        result.Sort(StringComparer.Ordinal);
        return result;
    }

    public void Dispose(bool invokeDetach)
    {
        if (_disposed) return;
        Unload(invokeDetach);
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    public void Dispose() => Dispose(invokeDetach: true);

    private static void EnsureSupportedProcess()
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("The PE image loader requires Windows.");
        if (Environment.Is64BitProcess)
            throw new PlatformNotSupportedException("This loader maps PE32/I386 images and requires an x86 process.");
    }

    private static byte[] ReadAll(Stream stream)
    {
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        if (buffer.Length < 64 || buffer.Length > int.MaxValue)
            throw new InvalidDataException("The input is not a valid PE32 image.");
        return buffer.ToArray();
    }

    private static PeHeaders ParseHeaders(byte[] image)
    {
        var span = image.AsSpan();
        if (ReadUInt16(span, 0) != 0x5A4D)
            throw new InvalidDataException("Missing DOS MZ signature.");
        var peOffset = ReadUInt32(span, 0x3C);
        EnsureRange(span.Length, peOffset, 24);
        if (ReadUInt32(span, checked((int)peOffset)) != 0x00004550)
            throw new InvalidDataException("Missing PE signature.");

        int fileHeader = checked((int)peOffset + 4);
        ushort machine = ReadUInt16(span, fileHeader);
        ushort numberOfSections = ReadUInt16(span, fileHeader + 2);
        ushort optionalHeaderSize = ReadUInt16(span, fileHeader + 16);
        if (machine != 0x14C)
            throw new InvalidDataException("Only I386 PE images are supported.");
        if (numberOfSections == 0)
            throw new InvalidDataException("The PE image has no sections.");

        int optional = checked(fileHeader + 20);
        EnsureRange(span.Length, (uint)optional, optionalHeaderSize);
        if (optionalHeaderSize < 96 || ReadUInt16(span, optional) != 0x10B)
            throw new InvalidDataException("Only PE32 optional headers are supported.");

        var headers = new PeHeaders
        {
            PeOffset = peOffset,
            FileHeaderOffset = (uint)fileHeader,
            OptionalHeaderOffset = (uint)optional,
            NumberOfSections = numberOfSections,
            SizeOfOptionalHeader = optionalHeaderSize,
            EntryPointRva = ReadUInt32(span, optional + 16),
            ImageBase = ReadUInt32(span, optional + 28),
            SizeOfImage = ReadUInt32(span, optional + 56),
            SizeOfHeaders = ReadUInt32(span, optional + 60)
        };
        if (headers.SizeOfImage == 0 || headers.SizeOfHeaders == 0 || headers.SizeOfHeaders > image.Length)
            throw new InvalidDataException("Invalid image or header size.");

        uint directoryCount = ReadUInt32(span, optional + 92);
        int directoryOffset = optional + 96;
        int availableDirectories = Math.Min((int)directoryCount, Math.Max(0, (optionalHeaderSize - 96) / 8));
        headers.Directories = new DataDirectory[Math.Min(16, availableDirectories)];
        for (int i = 0; i < headers.Directories.Length; i++)
            headers.Directories[i] = new DataDirectory(ReadUInt32(span, directoryOffset + i * 8), ReadUInt32(span, directoryOffset + i * 8 + 4));

        int sectionsOffset = checked(optional + optionalHeaderSize);
        EnsureRange(span.Length, (uint)sectionsOffset, checked((uint)numberOfSections * 40));
        for (int i = 0; i < numberOfSections; i++)
        {
            int offset = sectionsOffset + i * 40;
            headers.Sections.Add(new ImageSection(
                ReadUInt32(span, offset + 8), ReadUInt32(span, offset + 12),
                ReadUInt32(span, offset + 16), ReadUInt32(span, offset + 20),
                ReadUInt32(span, offset + 36)));
        }
        return headers;
    }

    private void AllocateAndCopyImage(byte[] image, PeHeaders headers)
    {
        _imageSize = headers.SizeOfImage;
        _imageBase = VirtualAlloc(IntPtr.Zero, new UIntPtr(_imageSize), MemReserve, PageNoAccess);
        if (_imageBase == IntPtr.Zero)
            throw new InvalidOperationException("VirtualAlloc could not reserve the PE image.");

        IntPtr headerBase = VirtualAlloc(_imageBase, new UIntPtr(headers.SizeOfHeaders), MemCommit, PageReadWrite);
        if (headerBase == IntPtr.Zero)
            throw new InvalidOperationException("VirtualAlloc could not commit PE headers.");
        Marshal.Copy(image, 0, headerBase, checked((int)headers.SizeOfHeaders));
        if (!VirtualProtect(headerBase, new UIntPtr(headers.SizeOfHeaders), PageReadOnly, out _))
            throw new InvalidOperationException("VirtualProtect could not protect PE headers.");

        uint imageBase32 = unchecked((uint)_imageBase.ToInt32());
        foreach (var sourceSection in headers.Sections)
        {
            uint size = Math.Max(sourceSection.RawSize, sourceSection.VirtualSize);
            if (size == 0) continue;
            EnsureImageRange(headers.SizeOfImage, sourceSection.VirtualAddress, size);
            IntPtr sectionBase = Add(_imageBase, sourceSection.VirtualAddress);
            IntPtr committed = VirtualAlloc(sectionBase, new UIntPtr(size), MemCommit, PageReadWrite);
            if (committed == IntPtr.Zero)
                throw new InvalidOperationException("VirtualAlloc could not commit a PE section.");
            ZeroMemory(committed, size);
            if (sourceSection.RawSize > 0)
            {
                EnsureRange(image.Length, sourceSection.RawOffset, sourceSection.RawSize);
                Marshal.Copy(image, checked((int)sourceSection.RawOffset), committed, checked((int)sourceSection.RawSize));
            }
            _sections.Add(new Section(committed, sourceSection.VirtualAddress, size, sourceSection.Characteristics));
        }

        _ = imageBase32; // Documents the original loader's 32-bit ImageBase arithmetic.
    }

    private void ApplyRelocations(PeHeaders headers)
    {
        if (!TryGetDirectory(headers, ImageDirectoryEntryBaseReloc, out var directory) || directory.Rva == 0)
            return;
        EnsureImageRange(_imageSize, directory.Rva, directory.Size);
        uint delta = unchecked((uint)_imageBase.ToInt32() - headers.ImageBase);
        uint position = 0;
        while (position + 8 <= directory.Size)
        {
            var block = (byte*)Add(_imageBase, checked(directory.Rva + position));
            uint pageRva = ReadUInt32(block, 0);
            uint blockSize = ReadUInt32(block, 4);
            if (blockSize < 8 || blockSize > directory.Size - position || ((blockSize - 8) & 1) != 0)
                throw new InvalidDataException("Invalid base-relocation block.");
            uint count = (blockSize - 8) / 2;
            for (uint i = 0; i < count; i++)
            {
                ushort item = ReadUInt16(block, checked((int)(8 + i * 2)));
                uint type = (uint)(item >> 12);
                uint targetRva = checked(pageRva + (uint)(item & 0x0FFF));
                switch (type)
                {
                    case ImageRelBasedAbsolute: break;
                    case ImageRelBasedHigh:
                        EnsureImageRange(_imageSize, targetRva, 2);
                        *(ushort*)Add(_imageBase, targetRva) = unchecked((ushort)(*(ushort*)Add(_imageBase, targetRva) + (delta >> 16)));
                        break;
                    case ImageRelBasedLow:
                        EnsureImageRange(_imageSize, targetRva, 2);
                        *(ushort*)Add(_imageBase, targetRva) = unchecked((ushort)(*(ushort*)Add(_imageBase, targetRva) + delta));
                        break;
                    case ImageRelBasedHighLow:
                        EnsureImageRange(_imageSize, targetRva, 4);
                        uint* target = (uint*)Add(_imageBase, targetRva);
                        *target = unchecked(*target + delta);
                        break;
                    default:
                        // The Delphi loader's relocation case has no default arm:
                        // HIGHADJ, MIPS, and unknown I386 entries are ignored.
                        break;
                }
            }
            position += blockSize;
        }
    }

    private void ResolveImports(PeHeaders headers)
    {
        if (!TryGetDirectory(headers, ImageDirectoryEntryImport, out var directory) || directory.Rva == 0)
            return;
        EnsureImageRange(_imageSize, directory.Rva, Math.Min(directory.Size, 20));
        uint descriptorRva = directory.Rva;
        uint directoryEnd = checked(directory.Rva + directory.Size);
        while (descriptorRva + 20 <= directoryEnd)
        {
            byte* descriptor = (byte*)Add(_imageBase, descriptorRva);
            uint originalThunk = ReadUInt32(descriptor, 0);
            uint nameRva = ReadUInt32(descriptor, 12);
            uint firstThunk = ReadUInt32(descriptor, 16);
            if (nameRva == 0) return;

            string libraryName = ReadImageString(nameRva);
            IntPtr libraryHandle = LoadExternalLibrary(libraryName);
            var imported = new ImportedLibrary(libraryName, libraryHandle);
            _imports.Add(imported);
            uint lookupRva = originalThunk != 0 ? originalThunk : firstThunk;
            for (uint index = 0; ; index++)
            {
                uint lookupOffset = checked(lookupRva + index * 4);
                uint iatOffset = checked(firstThunk + index * 4);
                EnsureImageRange(_imageSize, lookupOffset, 4);
                EnsureImageRange(_imageSize, iatOffset, 4);
                uint thunk = *(uint*)Add(_imageBase, lookupOffset);
                if (thunk == 0) break;

                IntPtr function;
                if ((thunk & ImageOrdinalFlag32) != 0)
                {
                    ushort ordinal = (ushort)(thunk & ImageOrdinalMask32);
                    function = GetProcAddress(libraryHandle, new IntPtr(ordinal));
                    imported.Entries.Add(new ImportedFunction(null, ordinal, true));
                }
                else
                {
                    string functionName = ReadImageString(checked(thunk + ImportedNameOffset));
                    function = GetProcAddress(libraryHandle, functionName);
                    imported.Entries.Add(new ImportedFunction(functionName, 0, false));
                }
                if (function == IntPtr.Zero)
                    throw new InvalidOperationException($"Could not resolve import from {libraryName}.");
                *(uint*)Add(_imageBase, iatOffset) = unchecked((uint)function.ToInt32());
            }
            descriptorRva += 20;
        }
    }

    private void ProtectSections()
    {
        foreach (var section in _sections)
        {
            uint flags = section.Characteristics;
            bool execute = (flags & ImageScnMemExecute) != 0;
            bool read = (flags & ImageScnMemRead) != 0;
            bool write = (flags & ImageScnMemWrite) != 0;
            uint protection = execute
                ? read ? write ? PageExecuteReadWrite : PageExecuteRead : write ? PageExecuteWriteCopy : PageExecute
                : read ? write ? PageReadWrite : PageReadOnly : write ? PageWriteCopy : PageNoAccess;
            if ((flags & ImageScnMemNotCached) != 0) protection |= PageNoCache;
            if (!VirtualProtect(section.Base, new UIntPtr(section.Size), protection, out _))
                throw new InvalidOperationException("VirtualProtect could not apply a PE section's final protection.");
        }
    }

    private void AttachEntryPoint(PeHeaders headers, bool invokeEntryPoint)
    {
        if (headers.EntryPointRva == 0) return;
        EnsureImageRange(_imageSize, headers.EntryPointRva, 1);
        _dllEntry = (delegate* unmanaged[Stdcall]<void*, uint, void*, byte>)Add(_imageBase, headers.EntryPointRva).ToPointer();
        if (!invokeEntryPoint) return;
        if (_dllEntry(_imageBase.ToPointer(), DllProcessAttach, null) == 0)
            throw new InvalidOperationException("The PE DLL entry point rejected DLL_PROCESS_ATTACH.");
        _entryAttached = true;
    }

    private void ExecuteTlsCallbacks(PeHeaders headers)
    {
        if (!TryGetDirectory(headers, ImageDirectoryEntryTls, out var directory) || directory.Rva == 0)
            return;
        EnsureImageRange(_imageSize, directory.Rva, 24);

        // IMAGE_TLS_DIRECTORY32 stores VAs. Base relocations have already
        // adjusted the callback array and its entries when the image moved.
        uint callbackArrayVa = *(uint*)Add(_imageBase, checked(directory.Rva + 12));
        if (callbackArrayVa == 0) return;
        uint imageBase = unchecked((uint)_imageBase.ToInt32());
        if (callbackArrayVa < imageBase)
            throw new InvalidDataException("The PE TLS callback array is outside the mapped image.");
        uint callbackArrayRva = callbackArrayVa - imageBase;

        for (uint index = 0; ; index++)
        {
            uint entryRva = checked(callbackArrayRva + index * 4);
            EnsureImageRange(_imageSize, entryRva, 4);
            uint callbackVa = *(uint*)Add(_imageBase, entryRva);
            if (callbackVa == 0) return;
            if (callbackVa < imageBase || callbackVa - imageBase >= _imageSize)
                throw new InvalidDataException("A PE TLS callback is outside the mapped image.");

            var callback = (delegate* unmanaged[Stdcall]<void*, uint, void*, void>)
                Add(_imageBase, callbackVa - imageBase).ToPointer();
            callback(_imageBase.ToPointer(), DllProcessAttach, null);
        }
    }

    private void ReadExports(PeHeaders headers)
    {
        if (!TryGetDirectory(headers, ImageDirectoryEntryExport, out var directory) || directory.Rva == 0)
            return;
        EnsureImageRange(_imageSize, directory.Rva, 40);
        byte* exportDirectory = (byte*)Add(_imageBase, directory.Rva);
        uint ordinalBase = ReadUInt32(exportDirectory, 16);
        uint numberOfFunctions = ReadUInt32(exportDirectory, 20);
        uint numberOfNames = ReadUInt32(exportDirectory, 24);
        uint functionsRva = ReadUInt32(exportDirectory, 28);
        uint namesRva = ReadUInt32(exportDirectory, 32);
        uint ordinalsRva = ReadUInt32(exportDirectory, 36);
        EnsureImageRange(_imageSize, functionsRva, checked(numberOfFunctions * 4));
        EnsureImageRange(_imageSize, namesRva, checked(numberOfNames * 4));
        EnsureImageRange(_imageSize, ordinalsRva, checked(numberOfNames * 2));

        for (uint i = 0; i < numberOfNames; i++)
        {
            uint nameRva = *(uint*)Add(_imageBase, checked(namesRva + i * 4));
            ushort functionIndex = *(ushort*)Add(_imageBase, checked(ordinalsRva + i * 2));
            if (functionIndex >= numberOfFunctions)
                throw new InvalidDataException("Invalid PE export ordinal index.");
            string name = ReadImageString(nameRva);
            uint functionRva = *(uint*)Add(_imageBase, checked(functionsRva + (uint)functionIndex * 4));
            IntPtr function = functionRva == 0 ? IntPtr.Zero : Add(_imageBase, functionRva);

            // An RVA inside the export directory is a forwarder string of the form DLL.Name or DLL.#ordinal.
            if (functionRva >= directory.Rva && functionRva < checked(directory.Rva + directory.Size))
                function = ResolveForwarder(ReadImageString(functionRva));

            var exported = new ExportedFunction(name, functionIndex, function, checked(ordinalBase + functionIndex));
            _exports.Add(exported);
            // The Delphi trie did not overwrite an existing name, so TryAdd preserves that behavior.
            _exportsByName.TryAdd(name, function);
        }
    }

    private IntPtr ResolveForwarder(string forwarder)
    {
        int separator = forwarder.LastIndexOf('.');
        if (separator <= 0 || separator == forwarder.Length - 1)
            throw new InvalidDataException("Invalid PE export forwarder.");
        string libraryName = forwarder[..separator];
        if (!Path.HasExtension(libraryName)) libraryName += ".dll";
        IntPtr library = LoadExternalLibrary(libraryName);
        string target = forwarder[(separator + 1)..];
        if (target.Length > 1 && target[0] == '#' && ushort.TryParse(target.AsSpan(1), out ushort ordinal))
            return GetProcAddress(library, new IntPtr(ordinal));
        return GetProcAddress(library, target);
    }

    private IntPtr LoadExternalLibrary(string libraryName)
    {
        foreach (var library in _externalLibraries)
            if (string.Equals(library.Name, libraryName, StringComparison.Ordinal))
                return library.Handle;
        IntPtr handle = LoadLibraryA(libraryName);
        if (handle == IntPtr.Zero)
            throw new InvalidOperationException($"LoadLibraryA failed for '{libraryName}' (Win32 error {Marshal.GetLastWin32Error()}).");
        _externalLibraries.Add(new ExternalLibrary(libraryName, handle));
        return handle;
    }

    private string ReadImageString(uint rva)
    {
        EnsureImageRange(_imageSize, rva, 1);
        byte* start = (byte*)Add(_imageBase, rva);
        uint available = _imageSize - rva;
        uint length = 0;
        while (length < available && start[length] != 0) length++;
        if (length == available)
            throw new InvalidDataException("Unterminated string in PE image.");
        return Marshal.PtrToStringAnsi((IntPtr)start, checked((int)length)) ?? string.Empty;
    }

    private static bool TryGetDirectory(PeHeaders headers, int index, out DataDirectory directory)
    {
        if ((uint)index < headers.Directories.Length)
        {
            directory = headers.Directories[index];
            return true;
        }
        directory = default;
        return false;
    }

    private static IntPtr Add(IntPtr pointer, uint offset) => new(unchecked(pointer.ToInt32() + (int)offset));

    private static void ZeroMemory(IntPtr address, uint size)
    {
        new Span<byte>(address.ToPointer(), checked((int)size)).Clear();
    }

    private static ushort ReadUInt16(ReadOnlySpan<byte> data, int offset)
    {
        EnsureRange(data.Length, checked((uint)offset), 2);
        return (ushort)(data[offset] | (data[offset + 1] << 8));
    }

    private static uint ReadUInt32(ReadOnlySpan<byte> data, int offset)
    {
        EnsureRange(data.Length, checked((uint)offset), 4);
        return (uint)(data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24));
    }

    private static ushort ReadUInt16(byte* data, int offset) => (ushort)(data[offset] | (data[offset + 1] << 8));
    private static uint ReadUInt32(byte* data, int offset) => (uint)(data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24));

    private static void EnsureRange(int totalLength, uint offset, uint size)
    {
        if (offset > totalLength || size > (uint)totalLength - offset)
            throw new InvalidDataException("PE file offset is outside the input image.");
    }

    private static void EnsureImageRange(uint totalLength, uint offset, uint size)
    {
        if (offset > totalLength || size > totalLength - offset)
            throw new InvalidDataException("PE RVA is outside the mapped image.");
    }

    private readonly record struct DataDirectory(uint Rva, uint Size);
    private readonly record struct ImageSection(uint VirtualSize, uint VirtualAddress, uint RawSize, uint RawOffset, uint Characteristics);
    private readonly record struct Section(IntPtr Base, uint Rva, uint Size, uint Characteristics);
    private sealed class PeHeaders
    {
        public uint PeOffset;
        public uint FileHeaderOffset;
        public uint OptionalHeaderOffset;
        public ushort NumberOfSections;
        public ushort SizeOfOptionalHeader;
        public uint EntryPointRva;
        public uint ImageBase;
        public uint SizeOfImage;
        public uint SizeOfHeaders;
        public DataDirectory[] Directories = Array.Empty<DataDirectory>();
        public List<ImageSection> Sections { get; } = new();
    }
    private sealed record ExternalLibrary(string Name, IntPtr Handle);
    private sealed record ImportedFunction(string? Name, ushort Ordinal, bool ByOrdinal);
    private sealed record ImportedLibrary(string Name, IntPtr Handle)
    {
        public List<ImportedFunction> Entries { get; } = new();
    }
    private sealed record ExportedFunction(string Name, int Index, IntPtr FunctionPointer, uint Ordinal);

    [DllImport("kernel32.dll", EntryPoint = "VirtualAlloc", SetLastError = true)]
    private static extern IntPtr VirtualAlloc(IntPtr address, UIntPtr size, uint allocationType, uint protect);
    [DllImport("kernel32.dll", EntryPoint = "VirtualFree", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool VirtualFree(IntPtr address, UIntPtr size, uint freeType);
    [DllImport("kernel32.dll", EntryPoint = "VirtualProtect", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool VirtualProtect(IntPtr address, UIntPtr size, uint newProtect, out uint oldProtect);
    [DllImport("kernel32.dll", EntryPoint = "LoadLibraryA", CharSet = CharSet.Ansi, SetLastError = true)]
    private static extern IntPtr LoadLibraryA(string fileName);
    [DllImport("kernel32.dll", EntryPoint = "FreeLibrary", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool FreeLibrary(IntPtr module);
    [DllImport("kernel32.dll", EntryPoint = "GetProcAddress", CharSet = CharSet.Ansi, SetLastError = true)]
    private static extern IntPtr GetProcAddress(IntPtr module, string procedureName);
    [DllImport("kernel32.dll", EntryPoint = "GetProcAddress", SetLastError = true)]
    private static extern IntPtr GetProcAddress(IntPtr module, IntPtr ordinal);
}
