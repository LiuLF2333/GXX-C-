using System.Buffers.Binary;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

internal static class Program
{
    private static int _checks;
    private static string _tempRoot = string.Empty;

    private static int Main()
    {
        string originalDirectory = Environment.CurrentDirectory;
        _tempRoot = Path.Combine(
            Path.GetTempPath(),
            $"wave39-020-{Environment.ProcessId}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);

        try
        {
            CheckSourceAnchors();
            CheckDelphiTextAndSchema();
            CheckTextFiles();
            CheckMarketRecords();
            CheckScriptMetadataAndCache();
            CheckLocksAndAtomicFiles();
        }
        finally
        {
            Directory.SetCurrentDirectory(originalDirectory);
            if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true);
        }

        Check(!Directory.Exists(_tempRoot), "validator removes its isolated temporary directory");
        Console.WriteLine($"Wave 39 / 020 LocalDB parity checks passed ({_checks} checks).");
        return 0;
    }

    private static void CheckSourceAnchors()
    {
        string basePath = AppContext.BaseDirectory;
        string localDb = Normalize(File.ReadAllText(Path.Combine(basePath, "LocalDB.pas")));
        string objNpc = Normalize(File.ReadAllText(Path.Combine(basePath, "ObjNpc.pas")));
        string helper = Normalize(File.ReadAllText(Path.Combine(basePath, "StringListHelper.pas")));
        string encoding = Normalize(File.ReadAllText(Path.Combine(basePath, "EncodingHelper.pas")));
        string checkCrc = Normalize(File.ReadAllText(Path.Combine(basePath, "CheckCrc.pas")));
        string checkUnit = Normalize(File.ReadAllText(Path.Combine(basePath, "CheckUnit.pas")));
        string hUtil = Normalize(File.ReadAllText(Path.Combine(basePath, "HUtil32.pas")));

        SourceContains(localDb,
            "FieldLen := StrToInt(Copy(FieldInfo, p1 + 1, p2 - p1 - 1));",
            "GetFieldInfo parses widths with SysUtils.StrToInt");
        SourceContains(localDb,
            @"sFileName := '.\Envir\Market_Saved\' + sFile + '.sav';",
            "good records use verbatim relative path concatenation");
        SourceContains(localDb,
            @"sFileName := '.\Envir\Market_Prices\' + sFile + '.prc';",
            "price records use verbatim relative path concatenation");
        SourceContains(localDb,
            @"sFileName := '.\Envir\Market_Upg\' + sNPCName + '.upg';",
            "upgrade records use verbatim relative path concatenation");
        SourceContains(localDb,
            "FileOpen(sFileName, fmOpenWrite or fmShareDenyNone)",
            "existing market files reopen for write with share-deny-none");
        SourceContains(localDb,
            "FileHandle := FileCreate(sFileName);",
            "new market files use FileCreate's read/write, no-sharing handle");
        SourceContains(localDb,
            "FileOpen(sFileName, fmOpenRead or fmShareDenyNone)",
            "market files read with share-deny-none");
        SourceContains(localDb,
            "ForceDirectories(ExtractFilePath(sFileName))",
            "missing market directories are created recursively");

        SourceContains(localDb,
            "FileRead(FileHandle, Header420, SizeOf(TGoodFileHeader)) = SizeOf(TGoodFileHeader)",
            "good and price loads gate parsing on the complete 1012-byte header");
        SourceContains(localDb,
            "if pTUserItem(List.Items[0]).wIndex = UserItem.wIndex then",
            "good records group by the first index in each current group");
        SourceContains(localDb,
            "DisPose(ItemPrice); Break;",
            "price loading stops at the first partial record");
        SourceContains(localDb,
            "UpgradeInfo.dwGetBackTick := 0;",
            "upgrade loading resets the return tick for every complete record");
        SourceContains(localDb,
            "FileRead(FileHandle, nRecordCount, SizeOf(Integer));",
            "upgrade files contain a leading four-byte record count");

        SourceContains(localDb,
            "GetFileTime(FileStream.Handle, @FileTimeEx.CreationTime, @LastAccessTime, @FileTimeEx.LastWriteTime)",
            "script CRC reads creation and last-write FILETIME values");
        SourceContains(localDb,
            "BufferCrc(PAnsiChar(AnsiString(@FileTimeEx)), SizeOf(TFileTimeEx))",
            "script CRC hashes the 16-byte timestamp pair, not file contents");
        SourceContains(localDb,
            "if LongWord(NPC.m_CallFileListCRC.Objects[I]) <> TempCRC then",
            "call-file changes compare stored and current timestamp CRCs");
        SourceContains(localDb,
            "if g_boStopRun then Exit;",
            "stopped-server script checks report no change");
        SourceContains(localDb,
            "LoadList.LoadFromFile(sFileName, TEncoding.ANSI);",
            "AdminList explicitly decodes with ANSI");
        SourceContains(localDb,
            "UserEngine.m_AdminList.LockW(1);",
            "AdminList mutation takes a write lock");
        SourceContains(localDb,
            "UserEngine.m_AdminList.UnLockW;",
            "AdminList unlock stays in finally");
        SourceContains(localDb,
            "LoadList.Add(';",
            "LoadMakeItem seeds a new list before SaveToFile");
        SourceContains(localDb,
            "LoadList.SaveToFile(sFileName);",
            "default local text files are written through TStrings.SaveToFile");

        SourceContains(helper,
            "TFileStream.Create(FileName, fmOpenRead or fmShareDenyWrite)",
            "StringListHelper denies writers while loading");
        SourceContains(helper,
            "TEncoding.GetBufferEncoding(Buffer, Encoding, DefaultEncoding)",
            "StringListHelper detects BOM or legacy UTF-8 before falling back");
        SourceContains(encoding,
            "IsBufferUTF8(Buffer)",
            "EncodingHelper performs the legacy UTF-8 byte-pattern probe");
        SourceContains(encoding,
            "$FC..$FD",
            "EncodingHelper retains obsolete six-byte UTF-8 lead detection");
        SourceContains(checkCrc,
            "nCrc := $DBC66688;",
            "CheckCrc uses the project-specific initial seed");
        SourceContains(checkUnit,
            "Result := CheckCrc.Crc32(PByte(Buffer), nSize);",
            "BufferCrc delegates to CheckCrc.Crc32");
        SourceContains(hUtil,
            "Result := StrToInt64(Str);",
            "HUtil32.Str_ToInt parses through StrToInt64 before narrowing to LongInt");

        SourceContains(objNpc,
            "TItemPrice = record wIndex: Word; nPrice: Integer; end;",
            "TItemPrice contains Word, alignment padding, then Integer");
        SourceContains(localDb,
            "TGoodFileHeader = record nItemCount: Integer; Resv: array [0 .. 251] of Integer; end;",
            "TGoodFileHeader reserves 252 integers after its count");
    }

    private static void CheckDelphiTextAndSchema()
    {
        Check(LocalDbDelphiText.Trim(null) == string.Empty, "Trim maps nil to an empty string");
        Check(LocalDbDelphiText.Trim(" \t\r\n\u0001x\u001f \t") == "x",
            "Trim removes UTF-16 units through U+0020");
        Check(LocalDbDelphiText.Trim("\u0000\u001fx\u001f\u0000") == "x",
            "Trim removes NUL and control characters at both edges");
        Check(LocalDbDelphiText.Trim("\u00a0x\u00a0") == "\u00a0x\u00a0",
            "Trim preserves non-breaking spaces");
        Check(LocalDbDelphiText.Trim("\u2003x\u2003") == "\u2003x\u2003",
            "Trim preserves Unicode em spaces");
        Check(LocalDbDelphiText.Trim("\u0000\t ") == string.Empty,
            "Trim returns empty for all control-space input");
        Check(LocalDbDelphiText.SameText(null, string.Empty) &&
              LocalDbDelphiText.SameText("Call.TXT", "cALL.txt"),
            "SameText treats empty strings equally and folds ASCII letters");
        Check(!LocalDbDelphiText.SameText("call-\u00c4.txt", "call-\u00e4.txt") &&
              !LocalDbDelphiText.SameText("\u0130", "i"),
            "SameText preserves non-ASCII case distinctions like Delphi CompareText");

        (string Input, int Expected)[] intCases =
        [
            ("0", 0),
            ("42", 42),
            ("+42", 42),
            ("-42", -42),
            ("  0042", 42),
            ("2147483647", int.MaxValue),
            ("-2147483648", int.MinValue),
            ("$FF", 255),
            ("0xFF", 255),
            ("x2A", 42),
            ("X2a", 42),
            ("+$10", 16),
            ("-$10", -16),
            ("+0x10", 16),
            ("-0x10", -16),
            ("+x10", 16),
            ("-x10", -16),
            ("$80000000", int.MinValue),
            ("-$80000000", int.MinValue),
            ("$FFFFFFFF", -1),
            ("-$FFFFFFFF", 1),
            ("$00000000FFFFFFFF", -1),
            ("12\0ignored", 12),
            (" +$10\0ignored", 16)
        ];

        foreach ((string input, int expected) in intCases)
        {
            Check(LocalDbDelphiText.StrToIntDef(input, 77) == expected,
                $"StrToIntDef valid form {Escape(input)}");
            Check(LocalDbDelphiText.TryStrToInt(input, out int parsed) && parsed == expected,
                $"TryStrToInt valid form {Escape(input)}");
            Check(LocalDbDelphiText.StrToInt(input) == expected,
                $"StrToInt valid form {Escape(input)}");
        }

        string[] invalidInts =
        [
            string.Empty,
            "   ",
            "\t42",
            "42 ",
            "\u00a042",
            "+",
            "-",
            "--1",
            "+-1",
            "$-1",
            "$",
            "0x",
            "x",
            "12x",
            "$-10",
            "+ 1",
            "\u0661",
            "2147483648",
            "-2147483649",
            "4294967295",
            "0x100000000",
            "$FFFFFFFF0",
            "12 \0ignored",
            " \0"
        ];
        foreach (string input in invalidInts)
        {
            Check(LocalDbDelphiText.StrToIntDef(input, 77) == 77,
                $"StrToIntDef rejects {Escape(input)}");
            Check(!LocalDbDelphiText.TryStrToInt(input, out _),
                $"TryStrToInt rejects {Escape(input)}");
            Throws<FormatException>(
                () => _ = LocalDbDelphiText.StrToInt(input),
                $"StrToInt throws for {Escape(input)}");
        }

        Check(LocalDbDelphiText.StrToIntDef(null, 77) == 77,
            "StrToIntDef uses the fallback for nil");

        (string Input, int Expected)[] strToIntCases =
        [
            ("10", 10),
            ("+10", 10),
            ("-10", -10),
            ("0x10", 16),
            ("+$10", 16),
            ("-$10", -16),
            ("2147483648", int.MinValue),
            ("4294967295", -1),
            ("4294967296", 0),
            ("9223372036854775807", -1),
            ("-9223372036854775808", 0),
            ("0xFFFFFFFF", -1),
            ("0xFFFFFFFFFFFFFFFF", -1),
            ("-0xFFFFFFFFFFFFFFFF", 1),
            ("0x10\0ignored", 16)
        ];
        foreach ((string input, int expected) in strToIntCases)
        {
            Check(LocalDbDelphiText.Str_ToInt(input, 77) == expected,
                $"Str_ToInt valid form {Escape(input)}");
        }

        string[] invalidStrToInt =
        [
            string.Empty,
            " 10",
            "\t10",
            "$10",
            "x10",
            "9223372036854775808",
            "-9223372036854775809",
            "18446744073709551615",
            "0x10000000000000000",
            "+"
        ];
        foreach (string input in invalidStrToInt)
        {
            Check(LocalDbDelphiText.Str_ToInt(input, 77) == 77,
                $"Str_ToInt rejects {Escape(input)}");
        }
        Check(LocalDbDelphiText.Str_ToInt(null, 77) == 77,
            "Str_ToInt uses the fallback for nil");

        (string Declared, bool IncludeTimestamp, LocalDbFieldDefinition Expected)[] fields =
        [
            ("varchar( 10)", false, new(LocalDbFieldKind.String, 10, 0)),
            ("varchar(0x10)", false, new(LocalDbFieldKind.String, 16, 0)),
            ("varchar(x10)", false, new(LocalDbFieldKind.String, 16, 0)),
            ("varchar(+20)", false, new(LocalDbFieldKind.String, 20, 0)),
            ("varchar($FFFFFFFF)", false, new(LocalDbFieldKind.String, -1, 0)),
            ("text($10)", false, new(LocalDbFieldKind.String, 32, 0)),
            ("text($40000000)", false, new(LocalDbFieldKind.String, int.MinValue, 0)),
            ("nvarchar( 10)", false, new(LocalDbFieldKind.WideString, 20, 0)),
            ("numeric(10, 2)", false, new(LocalDbFieldKind.Float, 10, 2)),
            ("numeric( 10,02)", false, new(LocalDbFieldKind.Float, 10, 2)),
            ("numeric(0x0A,$2)", false, new(LocalDbFieldKind.Float, 10, 2)),
            ("VaRcHaR(12)", false, new(LocalDbFieldKind.String, 12, 0)),
            ("te\u017Ft(10)", false, new(LocalDbFieldKind.String, 255, 0)),
            ("timestamp", false, new(LocalDbFieldKind.String, 255, 0)),
            ("timestamp", true, new(LocalDbFieldKind.TimeStamp, 12, 0))
        ];
        foreach ((string declared, bool includeTimestamp, LocalDbFieldDefinition expected) in fields)
        {
            LocalDbFieldDefinition actual =
                LocalDbSchema.ParseFieldInfo(declared, includeTimestamp);
            Check(actual == expected,
                $"ParseFieldInfo {declared} expected {expected}, got {actual}");
        }

        Throws<FormatException>(
            () => LocalDbSchema.ParseFieldInfo("varchar(2147483648)"),
            "GetFieldInfo propagates StrToInt overflow as a conversion failure");
        Throws<FormatException>(
            () => LocalDbSchema.ParseFieldInfo("varchar()"),
            "GetFieldInfo rejects an empty parameter");
    }

    private static void CheckTextFiles()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Encoding ansi = Encoding.GetEncoding(1252);
        string directory = Path.Combine(_tempRoot, "text");
        Directory.CreateDirectory(directory);

        string asciiPath = Path.Combine(directory, "ascii.txt");
        File.WriteAllBytes(asciiPath, Encoding.ASCII.GetBytes("alpha\r\nbeta\n\ngamma\r"));
        LocalDbTextDocument ascii = LocalDbTextFile.Read(asciiPath, defaultEncoding: ansi);
        Check(ascii.SelectedEncoding.CodePage == ansi.CodePage,
            "all-ASCII input falls back to the supplied ANSI encoding");
        CheckSequence(ascii.Lines, ["alpha", "beta", "", "gamma"],
            "CR, LF, and CRLF split like TStrings.SetTextStr without a trailing empty row");

        string utf8Path = Path.Combine(directory, "utf8.txt");
        File.WriteAllBytes(utf8Path, Encoding.UTF8.GetBytes("前缀\r\n第二行"));
        LocalDbTextDocument utf8 = LocalDbTextFile.Read(utf8Path, defaultEncoding: ansi);
        Check(utf8.SelectedEncoding.CodePage == Encoding.UTF8.CodePage,
            "valid non-ASCII BOM-less UTF-8 is detected");
        Check(utf8.SelectedEncoding.GetPreamble().Length == 0,
            "detected BOM-less UTF-8 has no preamble on round-trip save");
        CheckSequence(utf8.Lines, ["前缀", "第二行"], "BOM-less UTF-8 content decodes exactly");

        string utf8BomPath = Path.Combine(directory, "utf8-bom.txt");
        File.WriteAllBytes(
            utf8BomPath,
            Concat(Encoding.UTF8.GetPreamble(), Encoding.UTF8.GetBytes("alpha\r\nbeta")));
        LocalDbTextDocument utf8Bom = LocalDbTextFile.Read(utf8BomPath, defaultEncoding: ansi);
        Check(utf8Bom.SelectedEncoding.CodePage == Encoding.UTF8.CodePage &&
              utf8Bom.SelectedEncoding.GetPreamble().Length == 3,
            "UTF-8 BOM selects the BOM-emitting strict encoding");
        CheckSequence(utf8Bom.Lines, ["alpha", "beta"], "UTF-8 BOM is stripped before decoding");

        string malformedPath = Path.Combine(directory, "malformed.txt");
        File.WriteAllBytes(malformedPath, [0x41, 0xC3, 0x28]);
        LocalDbTextDocument malformed = LocalDbTextFile.Read(malformedPath, defaultEncoding: ansi);
        Check(malformed.SelectedEncoding.CodePage == ansi.CodePage &&
              malformed.Lines.Count == 1 &&
              malformed.Lines[0] == "A\u00c3(",
            "malformed BOM-less UTF-8 falls back to ANSI");

        string overlongPath = Path.Combine(directory, "overlong.txt");
        File.WriteAllBytes(overlongPath, [0xC0, 0xAF]);
        Throws<DecoderFallbackException>(
            () => LocalDbTextFile.Read(overlongPath, defaultEncoding: ansi),
            "legacy UTF-8 probe accepts overlong bytes and strict decode rejects them");

        string invalidBomPath = Path.Combine(directory, "invalid-bom.txt");
        File.WriteAllBytes(invalidBomPath, Concat(Encoding.UTF8.GetPreamble(), [0xC3, 0x28]));
        Throws<DecoderFallbackException>(
            () => LocalDbTextFile.Read(invalidBomPath, defaultEncoding: ansi),
            "UTF-8 BOM decoding is strict");

        string explicitAnsiPath = Path.Combine(directory, "explicit-ansi.txt");
        File.WriteAllBytes(explicitAnsiPath, Encoding.UTF8.GetBytes("é"));
        LocalDbTextDocument explicitAnsi =
            LocalDbTextFile.Read(explicitAnsiPath, encoding: ansi, defaultEncoding: Encoding.UTF8);
        Check(ReferenceEquals(explicitAnsi.SelectedEncoding, ansi) &&
              explicitAnsi.Lines.Count == 1 &&
              explicitAnsi.Lines[0] == "\u00c3\u00a9",
            "an explicit ANSI encoding suppresses BOM-less UTF-8 detection");

        string utf16LePath = Path.Combine(directory, "utf16le.txt");
        File.WriteAllBytes(
            utf16LePath,
            Concat(Encoding.Unicode.GetPreamble(), Encoding.Unicode.GetBytes("A\r\nB")));
        LocalDbTextDocument utf16Le = LocalDbTextFile.Read(utf16LePath, defaultEncoding: ansi);
        Check(utf16Le.SelectedEncoding.CodePage == Encoding.Unicode.CodePage,
            "UTF-16LE BOM selects code page 1200");
        CheckSequence(utf16Le.Lines, ["A", "B"], "UTF-16LE content decodes");

        string utf16BePath = Path.Combine(directory, "utf16be.txt");
        File.WriteAllBytes(
            utf16BePath,
            Concat(Encoding.BigEndianUnicode.GetPreamble(),
                Encoding.BigEndianUnicode.GetBytes("A\nB")));
        LocalDbTextDocument utf16Be =
            LocalDbTextFile.Read(utf16BePath, defaultEncoding: ansi);
        Check(utf16Be.SelectedEncoding.CodePage == Encoding.BigEndianUnicode.CodePage,
            "UTF-16BE BOM selects code page 1201");
        CheckSequence(utf16Be.Lines, ["A", "B"], "UTF-16BE content decodes");

        string oddUtf16Path = Path.Combine(directory, "utf16-odd.txt");
        File.WriteAllBytes(oddUtf16Path, Concat(Encoding.Unicode.GetPreamble(), [0x41, 0, 0x42]));
        LocalDbTextDocument oddUtf16 =
            LocalDbTextFile.Read(oddUtf16Path, defaultEncoding: ansi);
        CheckSequence(oddUtf16.Lines, ["A"],
            "UTF-16 ignores one trailing partial code unit when a complete unit exists");

        string oneByteUtf16Path = Path.Combine(directory, "utf16-one-byte.txt");
        File.WriteAllBytes(oneByteUtf16Path, Concat(Encoding.Unicode.GetPreamble(), [0x41]));
        Throws<DecoderFallbackException>(
            () => LocalDbTextFile.Read(oneByteUtf16Path, defaultEncoding: ansi),
            "UTF-16 rejects a non-empty payload without one complete code unit");

        string nulPath = Path.Combine(directory, "embedded-nul.txt");
        File.WriteAllBytes(nulPath, [0x41, 0x00, 0x42]);
        LocalDbTextDocument nulDocument = LocalDbTextFile.Read(nulPath, defaultEncoding: ansi);
        Check(nulDocument.Lines.Count == 1 && nulDocument.Lines[0] == "A\0B",
            "decoded NUL code units remain inside a line");

        Encoding utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
        string noBomWritePath = Path.Combine(directory, "write-no-bom.txt");
        LocalDbTextFile.Write(noBomWritePath, ["甲", "乙"], utf8NoBom);
        Check(File.ReadAllBytes(noBomWritePath).SequenceEqual(
                Encoding.UTF8.GetBytes("甲\r\n乙\r\n")),
            "saving uses encoding bytes, CRLF terminators, and no preamble when none is defined");

        Encoding utf8BomEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);
        string bomWritePath = Path.Combine(directory, "write-bom.txt");
        LocalDbTextFile.Write(bomWritePath, ["A"], utf8BomEncoding);
        Check(File.ReadAllBytes(bomWritePath).SequenceEqual(
                Concat(Encoding.UTF8.GetPreamble(), Encoding.UTF8.GetBytes("A\r\n"))),
            "saving writes the encoding preamble when TStrings.WriteBOM would");

        string noTrailingPath = Path.Combine(directory, "write-no-trailing.txt");
        LocalDbTextFile.Write(
            noTrailingPath, ["A", "B"], utf8NoBom, trailingLineBreak: false);
        Check(Encoding.UTF8.GetString(File.ReadAllBytes(noTrailingPath)) == "A\r\nB",
            "trailingLineBreak=false omits only the final terminator");

        string ansiWritePath = Path.Combine(directory, "write-ansi.txt");
        LocalDbTextFile.Write(ansiWritePath, ["é"], ansi);
        Check(File.ReadAllBytes(ansiWritePath).SequenceEqual(new byte[] { 0xE9, 0x0D, 0x0A }),
            "the default save encoding has no BOM and appends CRLF");

        string sharingPath = Path.Combine(directory, "sharing.txt");
        File.WriteAllText(sharingPath, "content");
        using (var writer = new FileStream(
            sharingPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
        {
            Throws<IOException>(
                () => LocalDbTextFile.Read(sharingPath, defaultEncoding: ansi),
                "a writer compatible with fmShareDenyNone conflicts with helper share-deny-write");
        }

        using (var reader = new FileStream(
            sharingPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            LocalDbTextDocument concurrent =
                LocalDbTextFile.Read(sharingPath, defaultEncoding: ansi);
            Check(concurrent.Lines.Count == 1 && concurrent.Lines[0] == "content",
                "helper read sharing permits another reader");

            byte[] before = File.ReadAllBytes(sharingPath);
            Throws<IOException>(
                () => LocalDbTextFile.Write(sharingPath, ["replacement"], utf8NoBom),
                "TStrings.SaveToFile-style exclusive creation conflicts with an open reader");
            Check(File.ReadAllBytes(sharingPath).SequenceEqual(before),
                "a failed exclusive open does not truncate the target");
        }
    }

    private static void CheckMarketRecords()
    {
        string originalDirectory = Environment.CurrentDirectory;
        string marketRoot = Path.Combine(_tempRoot, "market");
        Directory.CreateDirectory(marketRoot);
        Directory.SetCurrentDirectory(marketRoot);
        try
        {
            var codec = new LocalDbItemPriceCodec();
            byte[] encoded = new byte[8];
            codec.Write(new LocalDbItemPrice(0x1234, 0x01020304), encoded);
            Check(encoded.SequenceEqual(new byte[] { 0x34, 0x12, 0, 0, 0x04, 0x03, 0x02, 0x01 }),
                "TItemPrice encoder writes little-endian fields and two zero padding bytes");
            Check(codec.Read(encoded) == new LocalDbItemPrice(0x1234, 0x01020304),
                "TItemPrice decoder reads the aligned eight-byte record");

            Check(LocalDbMarketRecords.GoodFileHeaderSize == 1012 &&
                  LocalDbMarketRecords.GoodFileHeaderReservedIntegerCount == 252 &&
                  LocalDbMarketRecords.ItemPriceRecordSize == 8,
                "record-size constants match Delphi's current structures");

            Check(LocalDbPathConventions.GetGoodRecordPath("shop") ==
                      @".\Envir\Market_Saved\shop.sav" &&
                  LocalDbPathConventions.GetGoodPricePath("shop") ==
                      @".\Envir\Market_Prices\shop.prc" &&
                  LocalDbPathConventions.GetUpgradeWeaponPath("smith") ==
                      @".\Envir\Market_Upg\smith.upg",
                "path conventions append verbatim suffixes");
            Check(LocalDbPathConventions.GetGoodRecordPath(@"\root") ==
                      @".\Envir\Market_Saved\\root.sav" &&
                  LocalDbPathConventions.GetGoodPricePath("") ==
                      @".\Envir\Market_Prices\.prc" &&
                  LocalDbPathConventions.GetUpgradeWeaponPath("sub/npc") ==
                      @".\Envir\Market_Upg\sub/npc.upg",
                "path helpers concatenate strings instead of rooting with Path.Combine");

            CheckGoodRecordChecks(codec);
            CheckGoodPriceRecordChecks(codec);
            CheckUpgradeWeaponRecordChecks();
        }
        finally
        {
            Directory.SetCurrentDirectory(originalDirectory);
        }
    }

    private static void CheckGoodRecordChecks(LocalDbItemPriceCodec codec)
    {
        IReadOnlyList<IReadOnlyList<LocalDbItemPrice>> groups =
        [
            new LocalDbItemPrice[] { new(10, 101), new(10, 102) },
            new LocalDbItemPrice[] { new(20, 201) },
            new LocalDbItemPrice[] { new(10, 301) }
        ];
        Check(LocalDbMarketRecords.SaveGoodRecord("shop", groups, codec) == 1,
            "SaveGoodRecord returns one after creating a new file");

        string shopPath = LocalDbPathConventions.GetGoodRecordPath("shop");
        byte[] bytes = File.ReadAllBytes(shopPath);
        Check(bytes.Length == 1012 + (4 * 8),
            "good file contains the 1012-byte header plus every item");
        Check(BinaryPrimitives.ReadInt32LittleEndian(bytes) == 4,
            "good header stores the total across all groups");
        Check(bytes.AsSpan(4, LocalDbMarketRecords.GoodFileHeaderSize - 4)
                .ToArray().All(value => value == 0),
            "good header reserved integers are zero-filled");
        Check(bytes.AsSpan(1012).SequenceEqual(Encode(codec,
            new LocalDbItemPrice(10, 101), new LocalDbItemPrice(10, 102),
            new LocalDbItemPrice(20, 201), new LocalDbItemPrice(10, 301))),
            "good records are written in group and item order");

        var loadedGroups = new List<List<LocalDbItemPrice>>();
        Check(LocalDbMarketRecords.LoadGoodRecord(
                "shop", loadedGroups, codec, item => item.Index) == 1,
            "LoadGoodRecord returns one for a valid header");
        Check(loadedGroups.Count == 3 &&
              loadedGroups[0].SequenceEqual([new(10, 101), new(10, 102)]) &&
              loadedGroups[1].SequenceEqual([new(20, 201)]) &&
              loadedGroups[2].SequenceEqual([new(10, 301)]),
            "LoadGoodRecord rebuilds consecutive groups and starts a new group when the index returns");

        loadedGroups.Insert(0, [new LocalDbItemPrice(99, 999)]);
        Check(LocalDbMarketRecords.LoadGoodRecord(
                "shop", loadedGroups, codec, item => item.Index) == 1 &&
              loadedGroups.Count == 7 &&
              loadedGroups[0].SequenceEqual([new(99, 999)]) &&
              loadedGroups[1].SequenceEqual([new(10, 101), new(10, 102)]) &&
              loadedGroups[4].SequenceEqual([new(10, 101), new(10, 102)]),
            "LoadGoodRecord appends to an existing destination list");

        IReadOnlyList<IReadOnlyList<LocalDbItemPrice>> three =
        [
            new LocalDbItemPrice[] { new(1, 1) },
            new LocalDbItemPrice[] { new(2, 2) },
            new LocalDbItemPrice[] { new(3, 3) }
        ];
        Check(LocalDbMarketRecords.SaveGoodRecord("shrink", three, codec) == 1,
            "SaveGoodRecord creates the file used for overwrite checks");
        long longLength = new FileInfo(LocalDbPathConventions.GetGoodRecordPath("shrink")).Length;
        IReadOnlyList<IReadOnlyList<LocalDbItemPrice>> one =
        [
            new LocalDbItemPrice[] { new(7, 70) }
        ];
        Check(LocalDbMarketRecords.SaveGoodRecord("shrink", one, codec) == 1,
            "SaveGoodRecord rewrites an existing file");
        Check(new FileInfo(LocalDbPathConventions.GetGoodRecordPath("shrink")).Length == longLength,
            "existing files reopen without truncation, so trailing bytes remain");
        var shrinkLoaded = new List<List<LocalDbItemPrice>>();
        Check(LocalDbMarketRecords.LoadGoodRecord(
                "shrink", shrinkLoaded, codec, item => item.Index) == 1 &&
              shrinkLoaded.Count == 1 &&
              shrinkLoaded[0].SequenceEqual([new(7, 70)]),
            "loading uses the new count and ignores trailing bytes");

        string negativePath = LocalDbPathConventions.GetGoodRecordPath("negative");
        byte[] negativeHeader = new byte[1012];
        BinaryPrimitives.WriteInt32LittleEndian(negativeHeader, -1);
        File.WriteAllBytes(negativePath, negativeHeader);
        var negativeGroups = new List<List<LocalDbItemPrice>>();
        Check(LocalDbMarketRecords.LoadGoodRecord(
                "negative", negativeGroups, codec, item => item.Index) == 1 &&
              negativeGroups.Count == 0,
            "a negative item count yields no records and status one");

        foreach (int shortLength in new[] { 0, 1011 })
        {
            string shortName = $"short-header-{shortLength}";
            File.WriteAllBytes(
                LocalDbPathConventions.GetGoodRecordPath(shortName), new byte[shortLength]);
            var untouchedGroups = new List<List<LocalDbItemPrice>>
            {
                new() { new(88, 880) }
            };
            Check(LocalDbMarketRecords.LoadGoodRecord(
                    shortName, untouchedGroups, codec, item => item.Index) == -1 &&
                  untouchedGroups.Count == 1,
                $"good header length {shortLength} returns minus one without mutating the destination");
        }

        byte[] partial = new byte[1012 + 8 + 4];
        BinaryPrimitives.WriteInt32LittleEndian(partial, 2);
        Span<byte> fullRecord = stackalloc byte[8];
        codec.Write(new LocalDbItemPrice(42, 420), fullRecord);
        fullRecord.CopyTo(partial.AsSpan(1012, 8));
        File.WriteAllBytes(
            LocalDbPathConventions.GetGoodRecordPath("partial"), partial);
        var partialGroups = new List<List<LocalDbItemPrice>>();
        Check(LocalDbMarketRecords.LoadGoodRecord(
                "partial", partialGroups, codec, item => item.Index) == 1 &&
              partialGroups.Count == 1 &&
              partialGroups[0].SequenceEqual([new(42, 420)]),
            "LoadGoodRecord retains complete records and drops a partial trailing record");

        var zeroGroups = new List<List<LocalDbItemPrice>>();
        File.WriteAllBytes(
            LocalDbPathConventions.GetGoodRecordPath("zero"), new byte[1012]);
        Check(LocalDbMarketRecords.LoadGoodRecord(
                "zero", zeroGroups, codec, item => item.Index) == 1 &&
              zeroGroups.Count == 0,
            "a zero-count good file loads successfully with no groups");

        Check(LocalDbMarketRecords.LoadGoodRecord(
                "missing", zeroGroups, codec, item => item.Index) == -1,
            "a missing good file returns minus one");

        string blockedPath = LocalDbPathConventions.GetGoodRecordPath("blocked");
        Directory.CreateDirectory(blockedPath);
        Check(LocalDbMarketRecords.SaveGoodRecord("blocked", one, codec) == -1,
            "SaveGoodRecord returns minus one when the target cannot be opened");
        Check(LocalDbMarketRecords.LoadGoodRecord(
                "blocked", zeroGroups, codec, item => item.Index) == -1,
            "LoadGoodRecord returns minus one when the target cannot be opened");

        string sharingPath = LocalDbPathConventions.GetGoodRecordPath("sharing");
        Check(LocalDbMarketRecords.SaveGoodRecord("sharing", one, codec) == 1,
            "SaveGoodRecord creates the sharing fixture");
        byte[] original = File.ReadAllBytes(sharingPath);
        using (var denyingWriter = new FileStream(
            sharingPath, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Check(LocalDbMarketRecords.SaveGoodRecord("sharing", groups, codec) == -1,
                "existing files cannot be opened for write when a read-only deny-write handle is active");
            Check(File.ReadAllBytes(sharingPath).SequenceEqual(original),
                "a failed shared open leaves the existing file unchanged");
        }

        using (var sharedReader = new FileStream(
            sharingPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            Check(LocalDbMarketRecords.SaveGoodRecord("sharing", groups, codec) == 1,
                "fmShareDenyNone write succeeds beside another share-deny-none reader");
        }

        using (var denyingReader = new FileStream(
            sharingPath, FileMode.Open, FileAccess.Write, FileShare.Write))
        {
            Check(LocalDbMarketRecords.LoadGoodRecord(
                    "sharing", zeroGroups, codec, item => item.Index) == -1,
                "LoadGoodRecord returns minus one when an existing writer denies reads");
        }

        using (var sharedWriter = new FileStream(
            sharingPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
        {
            Check(LocalDbMarketRecords.LoadGoodRecord(
                    "sharing", zeroGroups, codec, item => item.Index) == 1,
                "fmShareDenyNone read succeeds beside another share-deny-none writer");
        }
    }

    private static void CheckGoodPriceRecordChecks(LocalDbItemPriceCodec codec)
    {
        LocalDbItemPrice[] prices = [new(11, 110), new(22, 220)];
        Check(LocalDbMarketRecords.SaveGoodPriceRecord("prices", prices, codec) == 1,
            "SaveGoodPriceRecord returns one for a new file");
        string path = LocalDbPathConventions.GetGoodPricePath("prices");
        Check(path == @".\Envir\Market_Prices\prices.prc" &&
              File.ReadAllBytes(path).Length == 1012 + 16,
            "price file uses the .prc path and 1012-byte header");
        Check(BinaryPrimitives.ReadInt32LittleEndian(File.ReadAllBytes(path)) == 2,
            "price header stores the item count");

        var loaded = new List<LocalDbItemPrice> { new(1, 1) };
        Check(LocalDbMarketRecords.LoadGoodPriceRecord("prices", loaded, codec) == 1 &&
              loaded.SequenceEqual([new(1, 1), new(11, 110), new(22, 220)]),
            "LoadGoodPriceRecord appends complete records in file order");

        Check(LocalDbMarketRecords.SaveGoodPriceRecord("prices-shrink", [new(1, 1), new(2, 2), new(3, 3)], codec) == 1,
            "SaveGoodPriceRecord creates an overwrite fixture");
        string shrinkPath = LocalDbPathConventions.GetGoodPricePath("prices-shrink");
        long longLength = new FileInfo(shrinkPath).Length;
        Check(LocalDbMarketRecords.SaveGoodPriceRecord("prices-shrink", [new(9, 90)], codec) == 1 &&
              new FileInfo(shrinkPath).Length == longLength,
            "price rewrites preserve trailing bytes in the existing file");

        byte[] partial = new byte[1012 + 8 + 3];
        BinaryPrimitives.WriteInt32LittleEndian(partial, 3);
        Span<byte> record = stackalloc byte[8];
        codec.Write(new LocalDbItemPrice(5, 50), record);
        record.CopyTo(partial.AsSpan(1012, 8));
        File.WriteAllBytes(LocalDbPathConventions.GetGoodPricePath("partial"), partial);
        var partialLoaded = new List<LocalDbItemPrice>();
        Check(LocalDbMarketRecords.LoadGoodPriceRecord("partial", partialLoaded, codec) == 1 &&
              partialLoaded.SequenceEqual([new(5, 50)]),
            "price loading stops at the first partial record and retains prior items");

        foreach (int shortLength in new[] { 0, 1011 })
        {
            string shortName = $"short-{shortLength}";
            File.WriteAllBytes(
                LocalDbPathConventions.GetGoodPricePath(shortName), new byte[shortLength]);
            var untouched = new List<LocalDbItemPrice> { new(8, 80) };
            Check(LocalDbMarketRecords.LoadGoodPriceRecord(shortName, untouched, codec) == 1 &&
                  untouched.SequenceEqual([new(8, 80)]),
                $"price header length {shortLength} returns one without mutating the destination");
        }
        Check(LocalDbMarketRecords.LoadGoodPriceRecord(
                "price-missing", new List<LocalDbItemPrice>(), codec) == -1,
            "a missing price file returns minus one");

        string blocked = LocalDbPathConventions.GetGoodPricePath("blocked");
        Directory.CreateDirectory(blocked);
        Check(LocalDbMarketRecords.SaveGoodPriceRecord("blocked", prices, codec) == -1 &&
              LocalDbMarketRecords.LoadGoodPriceRecord(
                  "blocked", new List<LocalDbItemPrice>(), codec) == -1,
            "price save/load return minus one when the target cannot be opened");
    }

    private static void CheckUpgradeWeaponRecordChecks()
    {
        var codec = new UpgradeFixtureCodec();
        UpgradeFixture[] items =
        [
            new() { Index = 1, Price = 10 },
            new() { Index = 2, Price = 20 }
        ];
        Check(LocalDbMarketRecords.SaveUpgradeWeaponRecord("smith", items, codec) == 1,
            "SaveUpgradeWeaponRecord returns one for a new file");
        string path = LocalDbPathConventions.GetUpgradeWeaponPath("smith");
        byte[] bytes = File.ReadAllBytes(path);
        Check(path == @".\Envir\Market_Upg\smith.upg" &&
              bytes.Length == 4 + 16 &&
              BinaryPrimitives.ReadInt32LittleEndian(bytes) == 2,
            "upgrade file uses a four-byte count rather than TGoodFileHeader");

        var loaded = new List<UpgradeFixture> { new() { Index = 99, Price = 990 } };
        Check(LocalDbMarketRecords.LoadUpgradeWeaponRecord(
                "smith", loaded, codec, item => item.ResetValue = 0) == 1,
            "LoadUpgradeWeaponRecord returns one");
        Check(loaded.Count == 3 &&
              loaded[1].Index == 1 && loaded[1].Price == 10 && loaded[1].ResetValue == 0 &&
              loaded[2].Index == 2 && loaded[2].Price == 20 && loaded[2].ResetValue == 0,
            "upgrade loading applies dwGetBackTick reset and appends complete records");

        Check(LocalDbMarketRecords.SaveUpgradeWeaponRecord("upgrade-shrink", items, codec) == 1,
            "upgrade overwrite fixture is created");
        string shrinkPath = LocalDbPathConventions.GetUpgradeWeaponPath("upgrade-shrink");
        long longLength = new FileInfo(shrinkPath).Length;
        Check(LocalDbMarketRecords.SaveUpgradeWeaponRecord(
                "upgrade-shrink", [items[0]], codec) == 1 &&
              new FileInfo(shrinkPath).Length == longLength,
            "upgrade rewrites do not truncate an existing file");

        byte[] partial = new byte[4 + 8 + 5];
        BinaryPrimitives.WriteInt32LittleEndian(partial, 2);
        Span<byte> record = stackalloc byte[8];
        codec.Write(items[0], record);
        record.CopyTo(partial.AsSpan(4, 8));
        File.WriteAllBytes(LocalDbPathConventions.GetUpgradeWeaponPath("partial"), partial);
        var partialLoaded = new List<UpgradeFixture>();
        Check(LocalDbMarketRecords.LoadUpgradeWeaponRecord(
                "partial", partialLoaded, codec, item => item.ResetValue = 0) == 1 &&
              partialLoaded.Count == 1 && partialLoaded[0].Index == 1 &&
              partialLoaded[0].ResetValue == 0,
            "upgrade loading keeps complete records and ignores a partial trailing record");

        File.WriteAllBytes(LocalDbPathConventions.GetUpgradeWeaponPath("negative-upgrade"),
            [0xFF, 0xFF, 0xFF, 0xFF]);
        var negativeLoaded = new List<UpgradeFixture>();
        Check(LocalDbMarketRecords.LoadUpgradeWeaponRecord(
                "negative-upgrade", negativeLoaded, codec) == 1 &&
              negativeLoaded.Count == 0,
            "a negative upgrade count yields no records and status one");

        foreach (int shortLength in new[] { 0, 1, 2, 3 })
        {
            string shortName = $"short-{shortLength}";
            File.WriteAllBytes(
                LocalDbPathConventions.GetUpgradeWeaponPath(shortName),
                new byte[shortLength]);
            var shortLoaded = new List<UpgradeFixture>();
            Check(LocalDbMarketRecords.LoadUpgradeWeaponRecord(
                    shortName, shortLoaded, codec) == 1 &&
                  shortLoaded.Count == 0,
                "a truncated upgrade count returns one with no records deterministically");
        }

        Check(LocalDbMarketRecords.LoadUpgradeWeaponRecord(
                "upgrade-missing", new List<UpgradeFixture>(), codec) == -1,
            "a missing upgrade file returns minus one");

        string blocked = LocalDbPathConventions.GetUpgradeWeaponPath("blocked");
        Directory.CreateDirectory(blocked);
        Check(LocalDbMarketRecords.SaveUpgradeWeaponRecord("blocked", items, codec) == -1 &&
              LocalDbMarketRecords.LoadUpgradeWeaponRecord(
                  "blocked", new List<UpgradeFixture>(), codec) == -1,
            "upgrade save/load return minus one when the target cannot be opened");
    }

    private static void CheckScriptMetadataAndCache()
    {
        string directory = Path.Combine(_tempRoot, "scripts");
        Directory.CreateDirectory(directory);

        const ulong creation = 132000000001234567;
        const ulong lastWrite = 132000000009876543;
        string mainPath = Path.Combine(directory, "main.txt");
        File.WriteAllText(mainPath, "first content");
        SetFileTimes(mainPath, creation, lastWrite);

        uint expected = ReferenceCrc(FileTimeBytes(creation, lastWrite));
        Check(expected == 0xAED0E1B5u,
            "independent reference CRC matches the fixed CheckCrc fixture");
        Check(LocalDbScriptFile.GetTimestampCrc(mainPath) == expected,
            "GetTimestampCrc hashes creation then last-write FILETIME bytes");

        File.WriteAllText(mainPath, "a different and longer file body");
        SetFileTimes(mainPath, creation, lastWrite);
        Check(LocalDbScriptFile.GetTimestampCrc(mainPath) == expected,
            "changing contents while restoring timestamps does not change the CRC");

        SetFileTimes(mainPath, creation, lastWrite + 1);
        uint changed = LocalDbScriptFile.GetTimestampCrc(mainPath);
        Check(changed == ReferenceCrc(FileTimeBytes(creation, lastWrite + 1)) &&
              changed != expected,
            "a one-tick last-write change changes the CRC");

        SetFileTimes(mainPath, creation, lastWrite, lastWrite + 999);
        Check(LocalDbScriptFile.GetTimestampCrc(mainPath) == expected,
            "last-access time is excluded from the timestamp CRC");
        Check(LocalDbScriptFile.GetTimestampCrc(
                Path.Combine(directory, "missing.txt")) == 0,
            "a missing script file has timestamp CRC zero");

        using (var sharedWriter = new FileStream(
            mainPath, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
        {
            Check(LocalDbScriptFile.GetTimestampCrc(mainPath) == expected,
                "timestamp CRC reads beside a share-deny-none writer");
        }

        string callPath = Path.Combine(directory, "call.txt");
        File.WriteAllText(callPath, "call");
        SetFileTimes(callPath, creation, lastWrite);
        var cache = new LocalDbScriptCache();
        Check(cache.MainCrc == 0, "a fresh script cache starts with main CRC zero");
        Check(cache.RememberMainFile(mainPath) == expected && cache.MainCrc == expected,
            "RememberMainFile captures and stores the current CRC");
        Check(!cache.CheckScriptFileChanged(mainPath),
            "an unchanged main and empty call list report no change");
        Check(cache.EnsureCallFileRegistered(callPath),
            "the first call-file registration is added");
        Check(!cache.EnsureCallFileRegistered(callPath.ToUpperInvariant()) &&
              cache.CallFileCount == 1,
            "ASCII-varying call-file registration is case-insensitive and stores the first CRC");

        string upperUmlautCall = Path.Combine(directory, "call-\u00c4.txt");
        string lowerUmlautCall = Path.Combine(directory, "call-\u00e4.txt");
        File.WriteAllText(upperUmlautCall, "call");
        File.WriteAllText(lowerUmlautCall, "call");
        SetFileTimes(upperUmlautCall, creation, lastWrite);
        SetFileTimes(lowerUmlautCall, creation, lastWrite);
        var sameTextCache = new LocalDbScriptCache();
        Check(sameTextCache.EnsureCallFileRegistered(upperUmlautCall) &&
              sameTextCache.EnsureCallFileRegistered(lowerUmlautCall) &&
              sameTextCache.CallFileCount == 2,
            "call-file registration folds only ASCII letters like Delphi SameText");

        Check(!cache.CheckScriptFileChanged(mainPath),
            "unchanged call files report no change");

        SetFileTimes(callPath, creation, lastWrite + 1);
        Check(cache.CheckScriptFileChanged(mainPath),
            "a changed call-file timestamp marks the script changed");
        SetFileTimes(callPath, creation, lastWrite);
        Check(!cache.CheckScriptFileChanged(mainPath),
            "restoring the call-file timestamp clears the detected change");

        SetFileTimes(mainPath, creation, lastWrite + 1);
        Check(cache.CheckScriptFileChanged(mainPath),
            "a changed main timestamp marks the script changed");
        Check(!cache.CheckScriptFileChanged(mainPath, stopRun: true),
            "stopRun short-circuits even when timestamps differ");
        SetFileTimes(mainPath, creation, lastWrite);

        File.Delete(callPath);
        Check(cache.CheckScriptFileChanged(mainPath),
            "deleting a registered call file changes its CRC from nonzero to zero");
        cache.ClearCallFiles();
        Check(!cache.EnsureCallFileRegistered(callPath) && cache.CallFileCount == 0,
            "a missing call file is not registered");

        File.Delete(mainPath);
        Check(cache.CheckScriptFileChanged(mainPath),
            "a missing main script always reports changed");
        Check(!cache.CheckScriptFileChanged(mainPath, stopRun: true),
            "stopRun also suppresses missing main-file change reporting");

        File.WriteAllText(mainPath, "concurrent");
        File.WriteAllText(callPath, "concurrent");
        SetFileTimes(mainPath, creation, lastWrite);
        SetFileTimes(callPath, creation, lastWrite);
        var concurrentCache = new LocalDbScriptCache();
        concurrentCache.RememberMainFile(mainPath);
        using var start = new ManualResetEventSlim();
        Task<bool>[] registrations = Enumerable.Range(0, 16)
            .Select(_ => Task.Run(() =>
            {
                start.Wait();
                return concurrentCache.EnsureCallFileRegistered(callPath);
            }))
            .ToArray();
        start.Set();
        Check(Task.WaitAll(registrations, TimeSpan.FromSeconds(5)),
            "concurrent call-file registrations complete");
        Check(registrations.Count(task => task.Result) == 1 &&
              concurrentCache.CallFileCount == 1,
            "concurrent registration adds one entry under the cache lock");
        Check(!concurrentCache.CheckScriptFileChanged(mainPath),
            "the concurrently populated cache remains consistent");
    }

    private static void CheckLocksAndAtomicFiles()
    {
        string key = $"gate-{Guid.NewGuid():N}";
        LocalDbLockHandle first = LocalDbKeyedLock.Acquire(key);
        using var secondStarted = new ManualResetEventSlim();
        using var secondAcquired = new ManualResetEventSlim();
        Task second = Task.Run(() =>
        {
            secondStarted.Set();
            using LocalDbLockHandle handle = LocalDbKeyedLock.Acquire(key.ToUpperInvariant());
            secondAcquired.Set();
        });
        Check(secondStarted.Wait(TimeSpan.FromSeconds(5)),
            "the competing keyed-lock task starts");
        Check(!secondAcquired.Wait(TimeSpan.FromMilliseconds(100)),
            "case-insensitive same-key acquisition waits for the current owner");

        string otherKey = $"gate-other-{Guid.NewGuid():N}";
        using (LocalDbKeyedLock.Acquire(otherKey)) { }

        first.Dispose();
        first.Dispose();
        Check(secondAcquired.Wait(TimeSpan.FromSeconds(5)) && second.Wait(TimeSpan.FromSeconds(5)),
            "releasing the owner admits the waiter and double dispose is harmless");

        Throws<MarkerException>(
            () =>
            {
                using LocalDbLockHandle handle = LocalDbKeyedLock.Acquire(key);
                throw new MarkerException("release on exception");
            },
            "the keyed-lock test exception propagates");
        Throws<OperationCanceledException>(
            () => LocalDbKeyedLock.Acquire(key, new CancellationToken(canceled: true)),
            "an already-canceled token is rejected even when the keyed lock is free");

        using (LocalDbKeyedLock.Acquire(key))
        using (var canceled = new CancellationTokenSource())
        {
            canceled.Cancel();
            Throws<OperationCanceledException>(
                () => LocalDbKeyedLock.Acquire(key, canceled.Token),
                "a canceled waiter does not acquire the keyed lock");
        }
        using (LocalDbKeyedLock.Acquire(key)) { }

        string atomicDirectory = Path.Combine(_tempRoot, "atomic");
        string nestedPath = Path.Combine(atomicDirectory, "new", "nested", "data.bin");
        LocalDbAtomicFile.Write(nestedPath, new byte[] { 1, 2, 3 });
        Check(File.ReadAllBytes(nestedPath).SequenceEqual(new byte[] { 1, 2, 3 }),
            "atomic write creates parent directories and writes the payload");
        AssertNoTemporaryFiles(Path.GetDirectoryName(nestedPath)!);

        LocalDbAtomicFile.Write(nestedPath, new byte[] { 4, 5 });
        Check(File.ReadAllBytes(nestedPath).SequenceEqual(new byte[] { 4, 5 }),
            "atomic write replaces an existing target");
        AssertNoTemporaryFiles(Path.GetDirectoryName(nestedPath)!);

        byte[] original = File.ReadAllBytes(nestedPath);
        Throws<MarkerException>(
            () => LocalDbAtomicFile.Write(nestedPath, stream =>
            {
                stream.Write(new byte[] { 9, 9, 9 });
                throw new MarkerException("writer failed before commit");
            }),
            "a writer exception is propagated");
        Check(File.ReadAllBytes(nestedPath).SequenceEqual(original),
            "a failed temp write leaves the original target unchanged");
        AssertNoTemporaryFiles(Path.GetDirectoryName(nestedPath)!);

        string blockedTarget = Path.Combine(atomicDirectory, "blocked-directory");
        Directory.CreateDirectory(blockedTarget);
        Throws<IOException>(
            () => LocalDbAtomicFile.Write(blockedTarget, new byte[] { 7 }),
            "moving the temp file onto a directory fails");
        Check(Directory.Exists(blockedTarget),
            "a failed commit keeps the pre-existing directory target");
        AssertNoTemporaryFiles(atomicDirectory);

        string concurrentPath = Path.Combine(atomicDirectory, "concurrent.bin");
        using var firstEntered = new ManualResetEventSlim();
        using var allowFirst = new ManualResetEventSlim();
        using var secondEntered = new ManualResetEventSlim();
        Task firstWrite = Task.Run(() => LocalDbAtomicFile.Write(concurrentPath, stream =>
        {
            firstEntered.Set();
            Check(allowFirst.Wait(TimeSpan.FromSeconds(5)),
                "the first atomic writer is released");
            stream.Write(new byte[] { 1, 1, 1 });
        }));
        Check(firstEntered.Wait(TimeSpan.FromSeconds(5)),
            "the first atomic writer enters");
        Task secondWrite = Task.Run(() => LocalDbAtomicFile.Write(concurrentPath, stream =>
        {
            secondEntered.Set();
            stream.Write(new byte[] { 2, 2, 2 });
        }));
        Check(!secondEntered.Wait(TimeSpan.FromMilliseconds(100)),
            "a concurrent atomic write to the same path waits");
        allowFirst.Set();
        Check(Task.WaitAll([firstWrite, secondWrite], TimeSpan.FromSeconds(5)),
            "both serialized atomic writers complete");
        Check(secondEntered.IsSet &&
              File.ReadAllBytes(concurrentPath).SequenceEqual(new byte[] { 2, 2, 2 }),
            "atomic writes to one path commit in serialized order without interleaving");
        AssertNoTemporaryFiles(atomicDirectory);
    }

    private static byte[] FileTimeBytes(ulong creation, ulong lastWrite)
    {
        byte[] bytes = new byte[16];
        BinaryPrimitives.WriteUInt64LittleEndian(bytes, creation);
        BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(8), lastWrite);
        return bytes;
    }

    private static void SetFileTimes(
        string path,
        ulong creation,
        ulong lastWrite,
        ulong? lastAccess = null)
    {
        File.SetCreationTimeUtc(path, DateTime.FromFileTimeUtc(unchecked((long)creation)));
        if (lastAccess is ulong access)
            File.SetLastAccessTimeUtc(path, DateTime.FromFileTimeUtc(unchecked((long)access)));
        File.SetLastWriteTimeUtc(path, DateTime.FromFileTimeUtc(unchecked((long)lastWrite)));
    }

    private static uint ReferenceCrc(ReadOnlySpan<byte> data)
    {
        uint[] table = new uint[256];
        for (uint index = 0; index < table.Length; index++)
        {
            uint value = index;
            for (int bit = 0; bit < 8; bit++)
                value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;
            table[index] = value;
        }

        uint crc = 0xDBC66688u ^ 0xFFFFFFFFu;
        foreach (byte value in data)
            crc = table[(crc ^ value) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    private static byte[] Encode<T>(
        ILocalDbRecordCodec<T> codec,
        params T[] values)
    {
        byte[] result = new byte[checked(codec.RecordSize * values.Length)];
        Span<byte> record = stackalloc byte[codec.RecordSize];
        for (int index = 0; index < values.Length; index++)
        {
            record.Clear();
            codec.Write(values[index], record);
            record.CopyTo(result.AsSpan(index * codec.RecordSize, codec.RecordSize));
        }
        return result;
    }

    private static byte[] Concat(byte[] first, byte[] second)
    {
        byte[] result = new byte[first.Length + second.Length];
        first.CopyTo(result, 0);
        second.CopyTo(result, first.Length);
        return result;
    }

    private static void AssertNoTemporaryFiles(string directory)
    {
        string[] leftovers = Directory.GetFiles(directory)
            .Where(path => path.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase) ||
                           path.EndsWith(".bak", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Check(leftovers.Length == 0,
            $"no temporary or backup files remain in {directory}");
    }

    private static string Normalize(string source) =>
        string.Join(' ', source.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string Escape(string value) =>
        value.Replace("\0", "\\0", StringComparison.Ordinal)
            .Replace("\r", "\\r", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal);

    private static void SourceContains(string source, string expected, string message) =>
        Check(source.Contains(expected, StringComparison.Ordinal), message);

    private static void CheckSequence<T>(
        IEnumerable<T> actual,
        IEnumerable<T> expected,
        string message)
    {
        Check(actual.SequenceEqual(expected), message);
    }

    private static void Check(bool condition, string message)
    {
        _checks++;
        if (!condition) throw new InvalidOperationException(message);
    }

    private static TException Throws<TException>(Action action, string message)
        where TException : Exception
    {
        try
        {
            action();
        }
        catch (TException exception)
        {
            _checks++;
            return exception;
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException(
                $"{message}: expected {typeof(TException).Name}, got {exception.GetType().Name}",
                exception);
        }

        throw new InvalidOperationException(
            $"{message}: expected {typeof(TException).Name}, but no exception was thrown");
    }
}

internal sealed class UpgradeFixture
{
    public ushort Index { get; init; }
    public int Price { get; init; }
    public int ResetValue { get; set; } = 99;
}

internal sealed class UpgradeFixtureCodec : ILocalDbRecordCodec<UpgradeFixture>
{
    public int RecordSize => 8;

    public void Write(UpgradeFixture value, Span<byte> destination)
    {
        if (destination.Length != RecordSize)
            throw new ArgumentException("Fixture record requires eight bytes.", nameof(destination));
        destination.Clear();
        BinaryPrimitives.WriteUInt16LittleEndian(destination, value.Index);
        BinaryPrimitives.WriteInt32LittleEndian(destination[4..], value.Price);
    }

    public UpgradeFixture Read(ReadOnlySpan<byte> source)
    {
        if (source.Length != RecordSize)
            throw new ArgumentException("Fixture record requires eight bytes.", nameof(source));
        return new UpgradeFixture
        {
            Index = BinaryPrimitives.ReadUInt16LittleEndian(source),
            Price = BinaryPrimitives.ReadInt32LittleEndian(source[4..])
        };
    }
}

internal sealed class MarkerException(string message) : Exception(message);
