using System.Reflection;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.Common;

int pointerSize = IntPtr.Size;
Assert(MemoryModuleDef.IMAGE_FILE_MACHINE_AMD64 == 0x8664, "AMD64 machine constant");
Assert(MemoryModuleDef.IMAGE_FILE_MACHINE_I386 == 0x014c, "I386 machine constant");
Assert(MemoryModuleDef.HOST_MACHINE == (pointerSize == 8 ? 0x8664 : 0x014c), "host machine conditional");
Assert(MemoryModuleDef.IMAGE_REL_BASED_MIPS_JMPADDR16 == 9 && MemoryModuleDef.IMAGE_REL_BASED_IA64_IMM64 == 9, "overlapping relocation constants");
Assert(MemoryModuleDef.IMAGE_ORDINAL_FLAG32 == 0x80000000u, "unsigned ordinal flag");
Assert(MemoryModuleDef.IMAGE_SCN_MEM_WRITE == 0x80000000u, "unsigned section flag");

Assert(Marshal.SizeOf<TMemoryModule>() == 4 * pointerSize + 4, "packed TMemoryModule size");
Assert(Offset<TMemoryModule>(nameof(TMemoryModule.PageSize)) == 3 * pointerSize, "memory module page size offset");
Assert(Offset<TMemoryModule>(nameof(TMemoryModule.IsInitialized)) == 4 * pointerSize, "memory module bool offset");
Assert(Marshal.SizeOf<TImageExportDirectory>() == 40, "export directory size");
Assert(Offset<TImageExportDirectory>(nameof(TImageExportDirectory.Name)) == 12, "export directory name offset");
Assert(Offset<TImageExportDirectory>(nameof(TImageExportDirectory.AddressOfNameOrdinals)) == 36, "export directory ordinal table offset");
Assert(Marshal.SizeOf<TImageDosHeader>() == 64, "DOS header size");
Assert(Offset<TImageDosHeader>(nameof(TImageDosHeader._lfanew)) == 60, "DOS NT-header offset");
Assert(Marshal.SizeOf<TISHMisc>() == 4, "section misc union size");
Assert(Marshal.SizeOf<TImageSectionHeader>() == 40, "section header size");
Assert(Offset<TImageSectionHeader>(nameof(TImageSectionHeader.Misc)) == 8, "section union offset");
Assert(Offset<TImageSectionHeader>(nameof(TImageSectionHeader.Characteristics)) == 36, "section flags offset");
Assert(Marshal.SizeOf<TImageBaseRelocation>() == 8, "base relocation size");
Assert(Marshal.SizeOf<TImageImportDescriptor>() == 20, "import descriptor size");
Assert(Marshal.SizeOf<TImageImportByName>() == 258, "import-by-name reserved array size");
Assert(Marshal.SizeOf<TSectionFinalizeData>() == 3 * pointerSize + 8, "packed section finalize size");
Assert(Offset<TSectionFinalizeData>(nameof(TSectionFinalizeData.Characteristics)) == 3 * pointerSize, "section finalize flags offset");
Assert(Offset<TSectionFinalizeData>(nameof(TSectionFinalizeData.IsLast)) == 3 * pointerSize + 4, "section finalize BOOL offset");
Assert(Marshal.SizeOf<TImageTlsDirectory32>() == 24, "TLS32 size");
Assert(Marshal.SizeOf<TImageTlsDirectory64>() == 40, "TLS64 size");

var callback = typeof(TImageTlsCallback).GetCustomAttribute<UnmanagedFunctionPointerAttribute>();
var entry = typeof(TDllEntryProc).GetCustomAttribute<UnmanagedFunctionPointerAttribute>();
Assert(callback?.CallingConvention == CallingConvention.StdCall, "TLS callback stdcall ABI");
Assert(entry?.CallingConvention == CallingConvention.StdCall, "DllMain stdcall ABI");
Assert(typeof(TDllEntryProc).GetMethod("Invoke")!.ReturnParameter.GetCustomAttribute<MarshalAsAttribute>()?.Value == UnmanagedType.Bool,
    "Win32 BOOL return ABI");

Console.WriteLine($"MemoryModuleDef ABI checks passed for {pointerSize * 8}-bit process.");

static int Offset<T>(string field) where T : struct => checked((int)Marshal.OffsetOf<T>(field));
static void Assert(bool condition, string label)
{
    if (!condition) throw new InvalidOperationException($"Assertion failed: {label}");
}
