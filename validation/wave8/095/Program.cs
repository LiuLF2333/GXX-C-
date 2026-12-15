using GameOfGeeM2.CSharp.ClientHge;

var memory = new byte[] { 10, 20, 30, 40 };
var destination = new byte[] { 1, 2, 3, 4, 5 };

var fullRead = Wave8_095_DelphiReadMemoryPolicy.Read(memory, 1, destination, 3);
Check(fullRead == 3, "a full read returns the requested count");
Check(destination.SequenceEqual(new byte[] { 20, 30, 40, 4, 5 }), "a full read copies only the requested bytes");

destination = [1, 2, 3, 4, 5];
var partialRead = Wave8_095_DelphiReadMemoryPolicy.Read(memory, 2, destination, 5);
Check(partialRead == 2, "a short read returns only the remaining byte count");
Check(destination.SequenceEqual(new byte[] { 30, 40, 3, 4, 5 }), "a short read preserves the untouched destination tail");

destination = [7, 8];
Check(Wave8_095_DelphiReadMemoryPolicy.Read(memory, 4, destination, 2) == 0, "reading at end of memory returns zero");
Check(Wave8_095_DelphiReadMemoryPolicy.Read(memory, 5, destination, 1) == 0, "reading past end returns zero");
Check(Wave8_095_DelphiReadMemoryPolicy.Read(memory, -1, destination, 1) == 0, "a negative memory position returns zero");
Check(Wave8_095_DelphiReadMemoryPolicy.Read(memory, 0, destination, -1) == 0, "a negative count returns zero");
Check(Wave8_095_DelphiReadMemoryPolicy.Read(memory, 0, destination, 0) == 0, "a zero count returns zero");

Console.WriteLine("Wave8/095 Delphi ReadMemory checks passed.");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}
