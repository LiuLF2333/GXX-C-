using GameOfGeeM2.CSharp.GameCenter;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

// These five profile entries mirror the selected Delphi PxLangTable rows:
// ACCNRDAN, db866ru0, cyrr, BGPD1251, and ancyrr.
int[] expectedCodePages = [1251, 866, 866, 1251, 1251];
for (int index = 0; index < expectedCodePages.Length; index++)
{
    int detectedLanguageId = index + 1;
    Check(ParadoxDataSet.GetDetectedLanguageCodePage(detectedLanguageId) == expectedCodePages[index],
        $"detected language profile {detectedLanguageId} resolves to its Delphi source code page");
}

Check(ParadoxDataSet.GetDetectedLanguageCodePage(0) == 0,
    "an unmatched language falls back to the table encoding");
Check(ParadoxDataSet.GetDetectedLanguageCodePage(6) == 0,
    "an unknown compact profile index falls back to the table encoding");

string path = Path.Combine(Path.GetTempPath(), "wave9-pdx-cp1251-" + Guid.NewGuid().ToString("N") + ".db");
try
{
    byte[] file = new byte[8192 + 6 + 2];
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(0), 2);
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(2), 8192);
    file[4] = 2;
    file[5] = 1;
    System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(6), 1);
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(10), 1);
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(12), 1);
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(14), 1);
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(16), 1);
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(33), 1);
    file[41] = 58;
    file[57] = 5;
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(0x58 + 18), 1251);
    file[0x78] = ParadoxDataSet.Alpha;
    file[0x79] = 2;
    int namesAt = 0x78 + 2 + 4 + 4 + 79;
    "Name\0ACCNRDAN\0"u8.CopyTo(file.AsSpan(namesAt));
    int blockAt = 8192;
    System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(file.AsSpan(blockAt + 2), 1);
    file[blockAt + 6] = 0xC0; // CP1251 capital Cyrillic A.
    File.WriteAllBytes(path, file);

    using var table = ParadoxDataSet.Open(path);
    Check(table.ReadRecord(1)["Name"] is string name && name == "А",
        "the reader registers legacy code pages before decoding a CP1251 table field");
}
finally
{
    if (File.Exists(path)) File.Delete(path);
}

Console.WriteLine("Wave9/007 Paradox memo source-codepage checks passed.");
