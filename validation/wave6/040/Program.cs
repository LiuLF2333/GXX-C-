using System.Text;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static void Check(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }

Check(!Wave6MemoryModulePolicy.IsOrdinalPointer(0x0000_7FFFu, false), "32-bit ordinary pointer");
Check(Wave6MemoryModulePolicy.IsOrdinalPointer(0x8000_1234u, false), "32-bit ordinal flag");
Check(!Wave6MemoryModulePolicy.IsOrdinalPointer(unchecked((nuint)0x0000_0000_8000_1234UL), true), "64-bit high flag is required");
Check(Wave6MemoryModulePolicy.IsOrdinalPointer(unchecked((nuint)0x8000_0000_0000_1234UL), true), "64-bit ordinal flag");
Check(Wave6MemoryModulePolicy.ImageOrdinal(0xFFFF_1234u) == 0x1234, "low Word is retained");
Check(Wave6MemoryModulePolicy.ImageOrdinal(unchecked((nuint)0x1_0000_0000UL)) == 0, "higher bits are discarded");
var utf = Encoding.Latin1;
Check(Wave6MemoryModulePolicy.DecodeAnsiName(new byte[] { (byte)'A', (byte)'\'', 0, (byte)'B' }, utf) == "A'", "NUL terminates ANSI name");
Check(Wave6MemoryModulePolicy.DecodeAnsiName(Array.Empty<byte>(), utf) == string.Empty, "empty name");
Check(Wave6MemoryModulePolicy.DecodeAnsiName(new byte[] { 0xC4, 0xE3 }, utf) == "Äã", "caller encoding is used");
Console.WriteLine("Wave6 MemoryModule ordinal and ANSI checks passed.");

