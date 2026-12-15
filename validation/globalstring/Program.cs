using GameOfGeeM2.CSharp.ClientHge;

string[] actual =
[
    GlobalString.SBTMemoryMoudleErr01,
    GlobalString.SBTMemoryMoudleErr02,
    GlobalString.SBTMemoryMoudleErr03,
    GlobalString.SBTMemoryMoudleErr04,
    GlobalString.SBTMemoryMoudleErr05,
    GlobalString.SBTMemoryMoudleErr06,
    GlobalString.SBTMemoryMoudleErr07,
    GlobalString.SBTMemoryMoudleErr08,
    GlobalString.SBTMemoryMoudleErr09,
    GlobalString.SBTMemoryMoudleErr10,
    GlobalString.SBTMemoryMoudleErr11,
    GlobalString.SBTMemoryMoudleErr12,
    GlobalString.SBTMemoryMoudleErr13,
    GlobalString.SBTMemoryMoudleErr14,
    GlobalString.SBTMemoryMoudleErr15,
    GlobalString.SBTMemoryMoudleErr16,
    GlobalString.SBTMemoryMoudleErr17,
    GlobalString.SBTMemoryMoudleErr18,
    GlobalString.SBTMemoryMoudleErr19
];

#if TESTMODE
string[] expected =
[
    "BuildImportTable: can't load library: ",
    "BuildImportTable: ReallocMemory failed",
    "BuildImportTable: GetProcAddress failed",
    "FinalizeSections: VirtualProtect failed",
    "BTMemoryLoadLibary: dll dos header is not valid",
    "BTMemoryLoadLibary: IMAGE_NT_SIGNATURE is not valid",
    "BTMemoryLoadLibary: VirtualAlloc failed",
    "BTMemoryLoadLibary: BuildImportTable failed",
    "BTMemoryLoadLibary: Get DLLEntyPoint failed",
    "BTMemoryLoadLibary: Can't attach library",
    "BTMemoryLoadLibary: except code:",
    "BTMemoryGetProcAddress: no export table found",
    "BTMemoryGetProcAddress: DLL doesn't export anything",
    "BTMemoryGetProcAddress: exported symbol not found",
    "BTMemoryGetProcAddress: name <-> ordinal number don't match",
    "BTMemoryGetProcAddress: no export table found",
    "BTMemoryGetProcAddress: DLL doesn't export anything",
    "BTMemoryGetProcAddress: exported index not found",
    "BTMemoryGetProcAddress: index out of range"
];
#else
string[] expected = Enumerable.Repeat(" ", 19).ToArray();
#endif

if (!actual.SequenceEqual(expected))
{
    throw new InvalidOperationException("GlobalString values differ from the active Pascal branch.");
}

Console.WriteLine("GlobalString mode values match the active Pascal branch.");
