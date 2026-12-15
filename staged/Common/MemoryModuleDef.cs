using System.Runtime.InteropServices;

namespace GameOfGeeM2.CSharp.Common;

/// <summary>
/// Constants and ABI records translated from Common/MemoryModuleDef.pas.
/// Pointer-bearing records follow the host process bitness; packed records
/// retain Delphi's byte packing. BOOL fields remain 32-bit Windows BOOLs.
/// </summary>
public static class MemoryModuleDef
{
    public const ushort IMAGE_FILE_MACHINE_I386 = 0x014c;
    public const ushort IMAGE_FILE_MACHINE_AMD64 = 0x8664;
    public static readonly ushort HOST_MACHINE = IntPtr.Size == 8 ? IMAGE_FILE_MACHINE_AMD64 : IMAGE_FILE_MACHINE_I386;

    public const int IMAGE_REL_BASED_ABSOLUTE = 0;
    public const int IMAGE_REL_BASED_HIGH = 1;
    public const int IMAGE_REL_BASED_LOW = 2;
    public const int IMAGE_REL_BASED_HIGHLOW = 3;
    public const int IMAGE_REL_BASED_HIGHADJ = 4;
    public const int IMAGE_REL_BASED_MIPS_JMPADDR = 5;
    public const int IMAGE_REL_BASED_SECTION = 6;
    public const int IMAGE_REL_BASED_REL32 = 7;
    public const int IMAGE_REL_BASED_MIPS_JMPADDR16 = 9;
    public const int IMAGE_REL_BASED_IA64_IMM64 = 9;
    public const int IMAGE_REL_BASED_DIR64 = 10;
    public const int IMAGE_REL_BASED_HIGH3ADJ = 11;

    public const uint IMAGE_ORDINAL_FLAG32 = 0x80000000;
    public const int IMAGE_DIRECTORY_ENTRY_IMPORT = 1;
    public const int IMAGE_DIRECTORY_ENTRY_BASERELOC = 5;
    public const uint IMAGE_SCN_LNK_NRELOC_CVFL = 0x01000000;
    public const uint IMAGE_SCN_MEM_DISCARDABLE = 0x02000000;
    public const uint IMAGE_SCN_MEM_NOT_CACHED = 0x04000000;
    public const uint IMAGE_SCN_MEM_NOT_PAGED = 0x08000000;
    public const uint IMAGE_SCN_MEM_NOT_SHARED = 0x10000000;
    public const uint IMAGE_SCN_MEM_EXECUTE = 0x20000000;
    public const uint IMAGE_SCN_MEM_READ = 0x40000000;
    public const uint IMAGE_SCN_MEM_WRITE = 0x80000000;
    public const uint IMAGE_SCN_CNT_INITIALIZED_DATA = 0x00000040;
    public const uint IMAGE_SCN_CNT_UNINITIALIZED_DATA = 0x00000080;
    public const int IMAGE_DIRECTORY_ENTRY_EXPORT = 0;

    public const int IMAGE_SIZEOF_SHORT_NAME = 8;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TMemoryModule
{
    public IntPtr Headers;
    public IntPtr CodeBase;
    public IntPtr ModuleList;
    public IntPtr PageSize;
    public int IsInitialized;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TImageExportDirectory
{
    public uint Characteristics;
    public uint TimeDateStamp;
    public ushort MajorVersion;
    public ushort MinorVersion;
    public uint Name;
    public uint Base;
    public uint NumberOfFunctions;
    public uint NumberOfNames;
    public uint AddressOfFunctions;
    public uint AddressOfNames;
    public uint AddressOfNameOrdinals;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TImageDosHeader
{
    public ushort e_magic;
    public ushort e_cblp;
    public ushort e_cp;
    public ushort e_crlc;
    public ushort e_cparhdr;
    public ushort e_minalloc;
    public ushort e_maxalloc;
    public ushort e_ss;
    public ushort e_sp;
    public ushort e_csum;
    public ushort e_ip;
    public ushort e_cs;
    public ushort e_lfarlc;
    public ushort e_ovno;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 4)] public ushort[] e_res;
    public ushort e_oemid;
    public ushort e_oeninfo;
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 10)] public ushort[] e_res2;
    public int _lfanew;
}

[StructLayout(LayoutKind.Explicit, Size = 4)]
public struct TISHMisc
{
    [FieldOffset(0)] public uint PhysicalAddress;
    [FieldOffset(0)] public uint VirtualSize;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TImageSectionHeader
{
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = MemoryModuleDef.IMAGE_SIZEOF_SHORT_NAME)]
    public byte[] Name;
    public TISHMisc Misc;
    public uint VirtualAddress;
    public uint SizeOfRawData;
    public uint PointerToRawData;
    public uint PointerToRelocations;
    public uint PointerToLinenumbers;
    public ushort NumberOfRelocations;
    // Keep the original Delphi spelling for source compatibility.
    public ushort NuberOfLinenumbers;
    public uint Characteristics;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TImageBaseRelocation
{
    public uint VirtualAddress;
    public uint SizeOfBlock;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TImageImportDescriptor
{
    public uint OriginalFirstThunk;
    public uint TimeDateStamp;
    public uint ForwarderChain;
    public uint Name;
    public uint FirstThunk;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TImageImportByName
{
    public ushort Hint;
    // The original unit deliberately reserves 256 bytes rather than a tail array.
    [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] public byte[] Name;
}

[StructLayout(LayoutKind.Sequential, Pack = 1)]
public struct TSectionFinalizeData
{
    public IntPtr Address;
    public IntPtr AlignedAddress;
    public IntPtr Size;
    public uint Characteristics;
    public int IsLast;
}

[StructLayout(LayoutKind.Sequential)]
public struct TImageTlsDirectory32
{
    public uint StartAddressOfRawData;
    public uint EndAddressOfRawData;
    public uint AddressOfIndex;
    public uint AddressOfCallBacks;
    public uint SizeOfZeroFill;
    public uint Characteristics;
}

[StructLayout(LayoutKind.Sequential)]
public struct TImageTlsDirectory64
{
    public ulong StartAddressOfRawData;
    public ulong EndAddressOfRawData;
    public ulong AddressOfIndex;
    public ulong AddressOfCallBacks;
    public uint SizeOfZeroFill;
    public uint Characteristics;
}

[UnmanagedFunctionPointer(CallingConvention.StdCall)]
public delegate void TImageTlsCallback(IntPtr dllHandle, uint reason, IntPtr reserved);

[UnmanagedFunctionPointer(CallingConvention.StdCall)]
[return: MarshalAs(UnmanagedType.Bool)]
public delegate bool TDllEntryProc(IntPtr hInstDLL, uint dwReason, IntPtr lpReserved);
