using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

var checks = new (string Name, Action Run)[]
{
    ("memory exports and wrapper shapes", VerifyMemoryAndWrapperShapes),
    ("null-safe free and disposal", VerifyLifecycleAndNullBoundaries),
    ("list ownership and string conversion", VerifyListAndStringConversions),
    ("sorted find and assign parity", VerifySortedFindAndAssign),
    ("TStringList file encodings and failures", VerifyStringListFiles),
    ("TMemoryStream buffer and position parity", VerifyMemoryStreamParity),
    ("TMemoryStream file and pin boundaries", VerifyMemoryStreamFiles),
};

foreach ((string name, Action run) in checks)
{
    run();
    Console.WriteLine($"PASS: {name}");
}

Console.WriteLine($"Wave 39 / 044 Release validator passed: {checks.Length} groups.");

static void VerifyMemoryAndWrapperShapes()
{
    CheckMethod(nameof(PluginImplement.TMemoryAlloc), typeof(nint), typeof(int));
    CheckMethod(nameof(PluginImplement.TMemoryFree), typeof(void), typeof(nint));
    CheckMethod(nameof(PluginImplement.TMemoryRealloc), typeof(void), typeof(nint), typeof(int));
    CheckMethod(nameof(PluginImplement.TListAdd), typeof(void), typeof(PluginTList), typeof(nint));
    CheckMethod(nameof(PluginImplement.TStringListAdd), typeof(void), typeof(PluginStringList), typeof(string));
    CheckMethod(nameof(PluginImplement.TStringListAddObject), typeof(void),
        typeof(PluginStringList), typeof(string), typeof(nint));
    CheckMethod(nameof(PluginImplement.TMemoryStreamSeek), typeof(int),
        typeof(PluginMemoryStream), typeof(int), typeof(ushort));
    CheckMethod(nameof(PluginImplement.TMemoryStreamGetSize), typeof(long), typeof(PluginMemoryStream));
    CheckMethod(nameof(PluginImplement.TMemoryStreamGetPosition), typeof(long), typeof(PluginMemoryStream));
    CheckMethod(nameof(PluginImplement.TMemoryStreamSetPosition), typeof(void),
        typeof(PluginMemoryStream), typeof(long));
    Check(RequireMethod(nameof(PluginImplement.TStringListCreate)).GetParameters().Length == 0,
        "TStringListCreate must expose the Delphi no-argument overload.");

    Check(PluginImplement.TMemoryAlloc(0) == 0, "AllocMem(0) returns nil.");
    Check(PluginImplement.TMemoryAlloc(-16) == 0, "AllocMem with a negative size returns nil.");

    const int allocationSize = 5000;
    nint block = PluginImplement.TMemoryAlloc(allocationSize);
    Check(block != 0, "TMemoryAlloc returns a non-null allocation.");
    try
    {
        for (int i = 0; i < allocationSize; i++)
        {
            if (Marshal.ReadByte(block, i) != 0)
                throw new InvalidOperationException($"AllocMem byte {i} was not zero initialized.");
        }

        Marshal.WriteByte(block, 0, 0x5A);
        Marshal.WriteByte(block, allocationSize - 1, 0xA5);
        Check(Marshal.ReadByte(block, 0) == 0x5A && Marshal.ReadByte(block, allocationSize - 1) == 0xA5,
            "The allocated block must be readable and writable through its pointer.");
    }
    finally
    {
        PluginImplement.TMemoryFree(block);
    }

    PluginImplement.TMemoryFree(0);
    PluginImplement.TMemoryRealloc(0, 0);

    nint reallocatedToZero = PluginImplement.TMemoryAlloc(32);
    Check(reallocatedToZero != 0, "Realloc test allocation failed.");
    PluginImplement.TMemoryRealloc(reallocatedToZero, 0);
}

static void VerifyLifecycleAndNullBoundaries()
{
    PluginImplement.TListFree(null);
    PluginImplement.TStringListFree(null);
    PluginImplement.TMemoryStreamFree(null);

    nint ownedByCaller = PluginImplement.TMemoryAlloc(4);
    Check(ownedByCaller != 0, "Pointer ownership test allocation failed.");
    try
    {
        Marshal.WriteByte(ownedByCaller, 0, 0x77);
        PluginTList list = PluginImplement.TListCreate();
        PluginImplement.TListAdd(list, ownedByCaller);
        PluginImplement.TListClear(list);
        Check(Marshal.ReadByte(ownedByCaller, 0) == 0x77,
            "TList.Clear must not free pointer items.");
        PluginImplement.TListAdd(list, ownedByCaller);
        PluginImplement.TListFree(list);
        PluginImplement.TListFree(list);
        Check(Marshal.ReadByte(ownedByCaller, 0) == 0x77,
            "TList.Free must not free pointer items.");
        Expect<ObjectDisposedException>(() => _ = PluginImplement.TListCount(list),
            "A freed TList must reject later calls.");
    }
    finally
    {
        PluginImplement.TMemoryFree(ownedByCaller);
    }

    PluginStringList strings = PluginImplement.TStringListCreate(Encoding.Latin1);
    PluginImplement.TStringListFree(strings);
    PluginImplement.TStringListFree(strings);
    Expect<ObjectDisposedException>(() => _ = strings.Duplicates,
        "Duplicates getter must reject a freed TStringList.");
    Expect<ObjectDisposedException>(() => strings.Duplicates = PluginDuplicates.Accept,
        "Duplicates setter must reject a freed TStringList.");
    Expect<ObjectDisposedException>(() => _ = PluginImplement.TStringListCount(strings),
        "A freed TStringList must reject later calls.");

    PluginStringList disposedSource = PluginImplement.TStringListCreate(Encoding.Latin1);
    PluginImplement.TStringListAdd(disposedSource, "old");
    PluginImplement.TStringListFree(disposedSource);
    using PluginStringList destination = PluginImplement.TStringListCreate(Encoding.Latin1);
    PluginImplement.TStringListAdd(destination, "keep");
    Expect<ObjectDisposedException>(() => PluginImplement.TStringListCopyTo(disposedSource, destination),
        "Assign from a freed source must throw.");
    Check(destination.Count == 1 && destination.GetString(0) == "keep",
        "A failed Assign must not clear the destination.");

    PluginMemoryStream stream = PluginImplement.TMemoryStreamCreate();
    PluginImplement.TMemoryStreamFree(stream);
    PluginImplement.TMemoryStreamFree(stream);
    Expect<ObjectDisposedException>(() => _ = PluginImplement.TMemoryStreamGetSize(stream),
        "A freed TMemoryStream must reject Length.");
    Expect<ObjectDisposedException>(() => PluginImplement.TMemoryStreamRead(stream, new byte[1]),
        "A freed TMemoryStream must reject Read.");
    Expect<ObjectDisposedException>(() => PluginImplement.TMemoryStreamWrite(stream, new byte[] { 1 }),
        "A freed TMemoryStream must reject Write.");
    Expect<ObjectDisposedException>(() => _ = PluginImplement.TMemoryStreamSeek(stream, 0, 0),
        "A freed TMemoryStream must reject Seek.");
    Expect<ObjectDisposedException>(() => _ = PluginImplement.TMemoryStreamMemory(stream),
        "A freed TMemoryStream must reject Memory.");
}

static void VerifyListAndStringConversions()
{
    using (PluginTList source = PluginImplement.TListCreate())
    using (PluginTList copy = PluginImplement.TListCreate())
    {
        PluginImplement.TListAdd(source, 0x11);
        PluginImplement.TListAdd(source, 0x22);
        PluginImplement.TListInsert(source, 1, 0x33);
        PluginImplement.TListExchange(source, 0, 2);
        Check(PluginImplement.TListGetItem(source, 0) == 0x22 &&
              PluginImplement.TListGetItem(source, 1) == 0x33 &&
              PluginImplement.TListGetItem(source, 2) == 0x11,
            "TList add/insert/exchange order changed.");
        PluginImplement.TListCopyTo(source, copy);
        PluginImplement.TListRemove(copy, 0x33);
        Check(PluginImplement.TListCount(source) == 3 && PluginImplement.TListCount(copy) == 2 &&
              PluginImplement.TListIndexOf(source, 0x33) == 1,
            "TList CopyTo must be an independent shallow copy.");
    }

    Encoding cp1252 = Encoding.GetEncoding(1252, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    using PluginStringList list = PluginImplement.TStringListCreate(cp1252);
    PluginImplement.TStringListAddObject(list, "caf\u00E9", 0xCAFE);
    Check(PluginImplement.TStringListCount(list) == 1 &&
          PluginImplement.TStringListGetObject(list, 0) == 0xCAFE,
        "StringList AddObject must preserve the attached object handle.");

    byte[] itemBuffer = new byte[5];
    uint itemLength = (uint)itemBuffer.Length;
    Check(PluginImplement.TStringListGetItem(list, 0, itemBuffer, ref itemLength) &&
          itemLength == 4 &&
          itemBuffer.AsSpan(0, 4).SequenceEqual(new byte[] { 0x63, 0x61, 0x66, 0xE9 }) &&
          itemBuffer[4] == 0,
        "StringList item conversion must use the ANSI code page and append NUL.");

    byte[] noNulSpace = { 0xCC, 0xCC, 0xCC, 0xCC };
    itemLength = (uint)noNulSpace.Length;
    Check(!PluginImplement.TStringListGetItem(list, 0, noNulSpace, ref itemLength) &&
          itemLength == 4 &&
          noNulSpace.All(value => value == 0xCC),
        "An undersized destination must report the byte length without writing.");

    itemLength = 3;
    Check(!PluginImplement.TStringListGetItem(list, 0, itemBuffer, ref itemLength) &&
          itemLength == 4,
        "The native DestLen capacity must be honored even with a larger managed span.");

    byte[] input = Encoding.ASCII.GetBytes("one\r\ntwo\nthree\rfour\r\n");
    PluginImplement.TStringListSetText(list, input);
    Check(PluginImplement.TStringListCount(list) == 4 &&
          list.GetString(0) == "one" &&
          list.GetString(1) == "two" &&
          list.GetString(2) == "three" &&
          list.GetString(3) == "four",
        "SetText must split CRLF, LF, and CR and drop the final empty segment.");

    PluginImplement.TStringListSetText(list, Encoding.ASCII.GetBytes("\r\n"));
    Check(PluginImplement.TStringListCount(list) == 1 && list.GetString(0) == string.Empty,
        "A lone CRLF represents one empty line.");

    PluginImplement.TStringListSetText(list, ReadOnlySpan<byte>.Empty);
    Check(PluginImplement.TStringListCount(list) == 0, "Empty SetText must clear the list.");

    using PluginStringList defaultEncodingList = PluginImplement.TStringListCreate();
    PluginImplement.TStringListAdd(defaultEncodingList, "A");
    Check(defaultEncodingList.GetTextBytes().SequenceEqual(Encoding.GetEncoding(0).GetBytes("A\r\n")),
        "The no-argument constructor must resolve the system ANSI code page.");
}

static void VerifySortedFindAndAssign()
{
    Encoding cp1252 = Encoding.GetEncoding(1252);
    using (PluginStringList sorted = PluginImplement.TStringListCreate(cp1252))
    {
        PluginImplement.TStringListAdd(sorted, "alpha");
        PluginImplement.TStringListAdd(sorted, "Beta");
        PluginImplement.TStringListSetSorted(sorted, true);
        Check(sorted.GetString(0) == "alpha" && sorted.GetString(1) == "Beta",
            "Default sorting is case-insensitive.");
        PluginImplement.TStringListSetCaseSensitive(sorted, true);
        Check(sorted.GetString(0) == "Beta" && sorted.GetString(1) == "alpha",
            "Changing CaseSensitive must re-sort a sorted list.");

        Expect<InvalidOperationException>(() => PluginImplement.TStringListSetItem(sorted, 0, "changed"),
            "TStringList.Put must reject a sorted list.");
        Check(sorted.GetString(0) == "Beta" && sorted.GetString(1) == "alpha",
            "A rejected Put must not mutate the list.");
    }

    using (PluginStringList duplicates = PluginImplement.TStringListCreate(cp1252))
    {
        PluginImplement.TStringListSetSorted(duplicates, true);
        PluginImplement.TStringListSetDuplicates(duplicates, true);
        PluginImplement.TStringListAdd(duplicates, "alpha");
        PluginImplement.TStringListAdd(duplicates, "alpha");
        PluginImplement.TStringListAdd(duplicates, "alpha");
        PluginImplement.TStringListAdd(duplicates, "beta");

        Check(PluginImplement.TStringListFind(duplicates, "alpha", out int acceptIndex) && acceptIndex == 0,
            "dupAccept Find must converge on the lower bound.");

        PluginImplement.TStringListSetDuplicates(duplicates, false);
        Check(PluginImplement.TStringListFind(duplicates, "alpha", out int ignoreIndex) && ignoreIndex == 1,
            "dupIgnore/dupError Find must stop at the binary-search match position.");
        Check(PluginImplement.TStringListIndexOf(duplicates, "alpha") == 1,
            "Sorted IndexOf must delegate to Find.");

        int before = PluginImplement.TStringListCount(duplicates);
        PluginImplement.TStringListAdd(duplicates, "alpha");
        Check(PluginImplement.TStringListCount(duplicates) == before,
            "Sorted duplicate-ignore add must not insert.");
    }

    WithTempDirectory(directory =>
    {
        string bomFile = Path.Combine(directory, "bom.txt");
        byte[] bomText = [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes("one\r\ntwo\r\n")];
        File.WriteAllBytes(bomFile, bomText);

        using PluginStringList source = PluginImplement.TStringListCreate(cp1252);
        PluginImplement.TStringListAdd(source, "\u00E9");
        PluginImplement.TStringListLoadFromFile(source, bomFile);
        PluginImplement.TStringListSetSorted(source, true);
        PluginImplement.TStringListSetCaseSensitive(source, true);
        PluginImplement.TStringListSetDuplicates(source, true);

        using PluginStringList destination = PluginImplement.TStringListCreate(Encoding.GetEncoding(936));
        PluginImplement.TStringListAdd(destination, "stale");
        PluginImplement.TStringListCopyTo(source, destination);

        Check(destination.Count == 2 &&
              destination.GetString(0) == "one" &&
              destination.GetString(1) == "two" &&
              destination.Sorted &&
              destination.CaseSensitive &&
              destination.Duplicates == PluginDuplicates.Accept,
            "Assign must copy entries and list options.");
        Check(destination.GetTextBytes().SequenceEqual(cp1252.GetBytes("one\r\ntwo\r\n")),
            "Assign must copy the default ANSI encoding used by bridge buffers.");

        string assignedOutput = Path.Combine(directory, "assigned.txt");
        PluginImplement.TStringListSaveToFile(destination, assignedOutput);
        byte[] assignedBytes = File.ReadAllBytes(assignedOutput);
        Check(assignedBytes.SequenceEqual(bomText),
            "Assign must copy the file encoding selected by BOM detection.");
    });
}

static void VerifyStringListFiles()
{
    Encoding cp1252 = Encoding.GetEncoding(1252, EncoderFallback.ExceptionFallback, DecoderFallback.ExceptionFallback);
    WithTempDirectory(directory =>
    {
        const string text = "caf\u00E9\r\nsecond";
        byte[] utf8File = [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text)];
        string utf8Path = Path.Combine(directory, "utf8.txt");
        string utf8Output = Path.Combine(directory, "utf8-out.txt");
        File.WriteAllBytes(utf8Path, utf8File);

        using (PluginStringList list = PluginImplement.TStringListCreate(cp1252))
        {
            PluginImplement.TStringListLoadFromFile(list, utf8Path);
            Check(PluginImplement.TStringListCount(list) == 2 &&
                  list.GetString(0) == "caf\u00E9" &&
                  list.GetString(1) == "second",
                "UTF-8 BOM files must decode with UTF-8 and skip the preamble.");

            byte[] item = new byte[6];
            uint length = (uint)item.Length;
            Check(PluginImplement.TStringListGetItem(list, 0, item, ref length) &&
                  item.AsSpan(0, 4).SequenceEqual(new byte[] { 0x63, 0x61, 0x66, 0xE9 }) &&
                  item[4] == 0,
                "File BOM detection must not replace the ANSI encoding used by item buffers.");

            PluginImplement.TStringListSaveToFile(list, utf8Output);
            byte[] expected = [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(text + "\r\n")];
            Check(File.ReadAllBytes(utf8Output).SequenceEqual(expected),
                "Saving after a UTF-8 BOM load must preserve UTF-8 and write the preamble.");
        }

        Encoding[] wideEncodings = [Encoding.Unicode, Encoding.BigEndianUnicode];
        foreach (Encoding wide in wideEncodings)
        {
            string inputPath = Path.Combine(directory, $"wide-{wide.CodePage}.txt");
            string outputPath = Path.Combine(directory, $"wide-{wide.CodePage}-out.txt");
            byte[] payload = [.. wide.GetPreamble(), .. wide.GetBytes("\u4E00\r\n\u4E8C")];
            File.WriteAllBytes(inputPath, payload);
            using PluginStringList list = PluginImplement.TStringListCreate(cp1252);
            PluginImplement.TStringListLoadFromFile(list, inputPath);
            Check(list.Count == 2 && list.GetString(0) == "\u4E00" && list.GetString(1) == "\u4E8C",
                $"UTF-16 code page {wide.CodePage} BOM detection failed.");
            PluginImplement.TStringListSaveToFile(list, outputPath);
            byte[] expected = [.. wide.GetPreamble(), .. wide.GetBytes("\u4E00\r\n\u4E8C\r\n")];
            Check(File.ReadAllBytes(outputPath).SequenceEqual(expected),
                $"UTF-16 code page {wide.CodePage} save did not preserve encoding and preamble.");
        }

        string ansiPath = Path.Combine(directory, "ansi.txt");
        string ansiOutput = Path.Combine(directory, "ansi-out.txt");
        File.WriteAllBytes(ansiPath, cp1252.GetBytes("caf\u00E9\r\n"));
        using (PluginStringList list = PluginImplement.TStringListCreate(cp1252))
        {
            PluginImplement.TStringListLoadFromFile(list, ansiPath);
            Check(list.Count == 1 && list.GetString(0) == "caf\u00E9",
                "Files without a BOM must decode with the injected default ANSI encoding.");
            PluginImplement.TStringListSaveToFile(list, ansiOutput);
            Check(File.ReadAllBytes(ansiOutput).SequenceEqual(cp1252.GetBytes("caf\u00E9\r\n")),
                "ANSI save must stay BOM-less.");
        }

        string noBomUtf8Path = Path.Combine(directory, "no-bom-utf8.txt");
        File.WriteAllBytes(noBomUtf8Path, new byte[] { 0xC3, 0xA9 });
        using (PluginStringList list = PluginImplement.TStringListCreate(cp1252))
        {
            PluginImplement.TStringListLoadFromFile(list, noBomUtf8Path);
            Check(list.Count == 1 && list.GetString(0) == "\u00C3\u00A9",
                "Delphi TStrings BOM detection must not heuristically detect UTF-8 without a BOM.");
        }

        using (PluginStringList list = PluginImplement.TStringListCreate(cp1252))
        {
            PluginImplement.TStringListAdd(list, "keep");
            string missing = Path.Combine(directory, "missing.txt");
            Expect<FileNotFoundException>(() => PluginImplement.TStringListLoadFromFile(list, missing),
                "Missing file must throw FileNotFoundException.");
            Check(list.Count == 1 && list.GetString(0) == "keep",
                "A failed StringList load must leave existing contents untouched.");

            string lockedPath = Path.Combine(directory, "locked.txt");
            using (FileStream held = new(lockedPath, FileMode.Create, FileAccess.ReadWrite, FileShare.Read))
            {
                Expect<IOException>(() => PluginImplement.TStringListSaveToFile(list, lockedPath),
                    "StringList save must request exclusive creation.");
            }
            Check(list.Count == 1 && list.GetString(0) == "keep",
                "A failed StringList save must leave the list untouched.");
        }
    });
}

static void VerifyMemoryStreamParity()
{
    using PluginMemoryStream stream = PluginImplement.TMemoryStreamCreate();
    Check(PluginImplement.TMemoryStreamGetSize(stream) == 0 &&
          PluginImplement.TMemoryStreamGetPosition(stream) == 0 &&
          PluginImplement.TMemoryStreamMemory(stream) == 0,
        "A new TMemoryStream must be empty with a nil Memory pointer.");

    byte[] initial = [0, 1, 2, 0xFE, 0xFF];
    Check(PluginImplement.TMemoryStreamWrite(stream, initial) == initial.Length &&
          PluginImplement.TMemoryStreamGetSize(stream) == initial.Length &&
          PluginImplement.TMemoryStreamGetPosition(stream) == initial.Length,
        "Write must append from position zero and return the count.");

    Check(PluginImplement.TMemoryStreamSeek(stream, 1, 0) == 1, "Seek from beginning failed.");
    byte[] middle = new byte[2];
    Check(PluginImplement.TMemoryStreamRead(stream, middle) == 2 &&
          middle.SequenceEqual(new byte[] { 1, 2 }),
        "Read must consume bytes at the current position.");
    Check(PluginImplement.TMemoryStreamSeek(stream, -1, 2) == 4, "Seek from end failed.");
    byte[] tail = new byte[2];
    Check(PluginImplement.TMemoryStreamRead(stream, tail) == 1 && tail[0] == 0xFF,
        "Read must be short at the end of the buffer.");

    Check(PluginImplement.TMemoryStreamSeek(stream, 123, 99) == 5 &&
          PluginImplement.TMemoryStreamGetPosition(stream) == 5,
        "An unknown TSeekOrigin ordinal must leave Position unchanged without throwing.");

    PluginImplement.TMemoryStreamSetPosition(stream, -5);
    Check(PluginImplement.TMemoryStreamGetPosition(stream) == -5, "Negative positions are representable.");
    Check(PluginImplement.TMemoryStreamRead(stream, new byte[4]) == 0 &&
          PluginImplement.TMemoryStreamGetPosition(stream) == -5,
        "Read at a negative position returns zero without moving.");
    Check(PluginImplement.TMemoryStreamWrite(stream, new byte[] { 9 }) == 0 &&
          PluginImplement.TMemoryStreamGetPosition(stream) == -5 &&
          PluginImplement.TMemoryStreamGetSize(stream) == initial.Length,
        "Write at a negative position returns zero without changing the stream.");

    long widePosition = (1L << 32) + 5;
    PluginImplement.TMemoryStreamSetPosition(stream, widePosition);
    Check(PluginImplement.TMemoryStreamSeek(stream, 0, 1) == 5 &&
          PluginImplement.TMemoryStreamGetPosition(stream) == widePosition,
        "Seek returns the low 32 bits while Position retains Int64.");

    byte[] copied = PluginImplement.TMemoryStreamToArray(stream);
    copied[0] = 0xAA;
    Check(PluginImplement.TMemoryStreamToArray(stream).SequenceEqual(initial),
        "ToArray must return an independent copy.");

    PluginImplement.TMemoryStreamClear(stream);
    PluginImplement.TMemoryStreamWrite(stream, new byte[] { 1, 2 });
    PluginImplement.TMemoryStreamSeek(stream, 5, 0);
    Check(PluginImplement.TMemoryStreamWrite(stream, ReadOnlySpan<byte>.Empty) == 0 &&
          PluginImplement.TMemoryStreamGetSize(stream) == 5 &&
          PluginImplement.TMemoryStreamGetPosition(stream) == 5,
        "Writing zero bytes at a positive position extends FSize like Delphi TMemoryStream.Write.");

    PluginImplement.TMemoryStreamClear(stream);
    PluginImplement.TMemoryStreamWrite(stream, new byte[] { 1, 2, 3, 4, 5 });
    PluginImplement.TMemoryStreamSetPosition(stream, 4);
    PluginImplement.TMemoryStreamSetSize(stream, 2);
    Check(PluginImplement.TMemoryStreamGetSize(stream) == 2 &&
          PluginImplement.TMemoryStreamGetPosition(stream) == 2,
        "SetSize must clamp Position when shrinking below it.");
    PluginImplement.TMemoryStreamSetSize(stream, 4);
    Check(PluginImplement.TMemoryStreamGetSize(stream) == 4 &&
          PluginImplement.TMemoryStreamGetPosition(stream) == 2,
        "Growing SetSize must preserve an in-range Position.");
    Expect<ArgumentOutOfRangeException>(() => PluginImplement.TMemoryStreamSetSize(stream, -1),
        "A negative SetSize must be rejected.");

    PluginImplement.TMemoryStreamClear(stream);
    Check(PluginImplement.TMemoryStreamGetSize(stream) == 0 &&
          PluginImplement.TMemoryStreamGetPosition(stream) == 0 &&
          PluginImplement.TMemoryStreamMemory(stream) == 0,
        "Clear must free the buffer and reset size and position.");

    PluginImplement.TMemoryStreamWrite(stream, new byte[] { 1, 2, 3, 4 });
    nint memory = PluginImplement.TMemoryStreamMemory(stream);
    Check(memory != 0 && Marshal.ReadByte(memory, 1) == 2,
        "Memory must expose the stream's actual bytes.");
    Marshal.WriteByte(memory, 1, 0x7F);
    Check(PluginImplement.TMemoryStreamToArray(stream).SequenceEqual(new byte[] { 1, 0x7F, 3, 4 }),
        "Writes through the Memory pointer must be visible to the stream.");
    Check(PluginImplement.TMemoryStreamMemory(stream) == memory,
        "Memory must return the same pinned backing buffer until reallocation.");

    byte[] growth = new byte[9000];
    for (int i = 0; i < growth.Length; i++) growth[i] = 0x30;
    PluginImplement.TMemoryStreamSetPosition(stream, 4);
    Check(PluginImplement.TMemoryStreamWrite(stream, growth) == growth.Length,
        "Growing the stream beyond capacity failed.");
    nint reallocated = PluginImplement.TMemoryStreamMemory(stream);
    Check(reallocated != 0 &&
          Marshal.ReadByte(reallocated, 0) == 1 &&
          Marshal.ReadByte(reallocated, 1) == 0x7F &&
          Marshal.ReadByte(reallocated, 4) == 0x30,
        "Reallocation must preserve prior bytes and re-pin the new buffer.");

    PluginImplement.TMemoryStreamSetSize(stream, 0);
    Check(PluginImplement.TMemoryStreamGetSize(stream) == 0 &&
          PluginImplement.TMemoryStreamGetPosition(stream) == 0 &&
          PluginImplement.TMemoryStreamMemory(stream) == 0,
        "SetSize(0) must release the backing buffer.");
}

static void VerifyMemoryStreamFiles()
{
    WithTempDirectory(directory =>
    {
        string sourcePath = Path.Combine(directory, "source.bin");
        byte[] fileBytes = [10, 20, 30, 40];
        File.WriteAllBytes(sourcePath, fileBytes);

        using PluginMemoryStream stream = PluginImplement.TMemoryStreamCreate();
        PluginImplement.TMemoryStreamWrite(stream, new byte[] { 1, 2, 3, 4, 5, 6 });
        PluginImplement.TMemoryStreamSetPosition(stream, 2);
        PluginImplement.TMemoryStreamLoadFromFile(stream, sourcePath);
        Check(PluginImplement.TMemoryStreamGetSize(stream) == 4 &&
              PluginImplement.TMemoryStreamGetPosition(stream) == 2 &&
              PluginImplement.TMemoryStreamToArray(stream).SequenceEqual(fileBytes),
            "LoadFromFile must replace bytes but retain an in-range Position.");

        byte[] tail = new byte[2];
        Check(PluginImplement.TMemoryStreamRead(stream, tail) == 2 &&
              tail.SequenceEqual(new byte[] { 30, 40 }),
            "Read after LoadFromFile must start at the retained Position.");

        PluginImplement.TMemoryStreamSetPosition(stream, 10);
        PluginImplement.TMemoryStreamLoadFromFile(stream, sourcePath);
        Check(PluginImplement.TMemoryStreamGetPosition(stream) == 4,
            "LoadFromFile must clamp Position when it exceeds the new size.");

        PluginImplement.TMemoryStreamSetPosition(stream, 2);
        nint pinnedBeforeFailure = PluginImplement.TMemoryStreamMemory(stream);
        string missing = Path.Combine(directory, "missing.bin");
        Expect<FileNotFoundException>(() => PluginImplement.TMemoryStreamLoadFromFile(stream, missing),
            "Missing stream file must throw FileNotFoundException.");
        Check(PluginImplement.TMemoryStreamGetSize(stream) == 4 &&
              PluginImplement.TMemoryStreamGetPosition(stream) == 2 &&
              PluginImplement.TMemoryStreamToArray(stream).SequenceEqual(fileBytes) &&
              PluginImplement.TMemoryStreamMemory(stream) == pinnedBeforeFailure &&
              Marshal.ReadByte(pinnedBeforeFailure, 0) == 10,
            "A failed LoadFromFile must leave bytes, Position, and the existing pin intact.");

        string savedPath = Path.Combine(directory, "saved.bin");
        PluginImplement.TMemoryStreamSaveToFile(stream, savedPath);
        Check(File.ReadAllBytes(savedPath).SequenceEqual(fileBytes) &&
              PluginImplement.TMemoryStreamGetPosition(stream) == 2 &&
              PluginImplement.TMemoryStreamMemory(stream) == pinnedBeforeFailure,
            "SaveToFile must write the whole buffer and preserve Position and pin.");

        PluginImplement.TMemoryStreamSetPosition(stream, -1);
        PluginImplement.TMemoryStreamSaveToFile(stream, savedPath);
        Check(File.ReadAllBytes(savedPath).SequenceEqual(fileBytes) &&
              PluginImplement.TMemoryStreamGetPosition(stream) == -1,
            "SaveToFile must not depend on or change a negative Position.");

        PluginImplement.TMemoryStreamSetPosition(stream, 2);
        ExpectAny<IOException, UnauthorizedAccessException>(
            () => PluginImplement.TMemoryStreamSaveToFile(stream, directory),
            "Saving to a directory must fail.");
        Check(PluginImplement.TMemoryStreamGetPosition(stream) == 2 &&
              PluginImplement.TMemoryStreamToArray(stream).SequenceEqual(fileBytes) &&
              PluginImplement.TMemoryStreamMemory(stream) == pinnedBeforeFailure,
            "A failed SaveToFile must preserve stream state and its pin.");

        string emptyPath = Path.Combine(directory, "empty.bin");
        File.WriteAllBytes(emptyPath, Array.Empty<byte>());
        PluginImplement.TMemoryStreamSetPosition(stream, 3);
        PluginImplement.TMemoryStreamLoadFromFile(stream, emptyPath);
        Check(PluginImplement.TMemoryStreamGetSize(stream) == 0 &&
              PluginImplement.TMemoryStreamGetPosition(stream) == 0 &&
              PluginImplement.TMemoryStreamMemory(stream) == 0,
            "Loading an empty file must clamp positive Position and release Memory.");
    });
}

static void CheckMethod(string name, Type returnType, params Type[] parameterTypes)
{
    MethodInfo method = RequireMethod(name, parameterTypes);
    Check(method.ReturnType == returnType,
        $"{name} return type is {method.ReturnType.Name}, expected {returnType.Name}.");
}

static MethodInfo RequireMethod(string name, params Type[] parameterTypes)
{
    return typeof(PluginImplement).GetMethod(
               name,
               BindingFlags.Public | BindingFlags.Static,
               binder: null,
               types: parameterTypes,
               modifiers: null)
           ?? throw new InvalidOperationException($"Missing PluginImplement.{name} overload.");
}

static void Expect<TException>(Action action, string message) where TException : Exception
{
    try
    {
        action();
    }
    catch (TException)
    {
        return;
    }
    catch (Exception exception)
    {
        throw new InvalidOperationException($"{message} Got {exception.GetType().Name}.");
    }
    throw new InvalidOperationException(message);
}

static void ExpectAny<TFirst, TSecond>(Action action, string message)
    where TFirst : Exception
    where TSecond : Exception
{
    try
    {
        action();
    }
    catch (Exception exception) when (exception is TFirst or TSecond)
    {
        return;
    }
    catch (Exception exception)
    {
        throw new InvalidOperationException($"{message} Got {exception.GetType().Name}.");
    }
    throw new InvalidOperationException(message);
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void WithTempDirectory(Action<string> test)
{
    string directory = Path.Combine(Path.GetTempPath(), $"wave39-044-{Guid.NewGuid():N}");
    Directory.CreateDirectory(directory);
    try
    {
        test(directory);
    }
    finally
    {
        Directory.Delete(directory, recursive: true);
    }
}
