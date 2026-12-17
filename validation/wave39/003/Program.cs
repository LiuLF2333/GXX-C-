using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

internal static class Program
{
    private const string Chinese = "\u4E2D\u6587";
    private const string LineA = "\u7532";
    private const string LineB = "\u4E59";
    private const string LineC = "\u4E19";
    private const string LineD = "\u4E01";

    private static readonly byte[] Utf8Preamble = [0xEF, 0xBB, 0xBF];
    private static readonly byte[] Utf16LePreamble = [0xFF, 0xFE];
    private static readonly byte[] Utf16BePreamble = [0xFE, 0xFF];
    private static readonly Encoding Utf8NoBom = new UTF8Encoding(
        encoderShouldEmitUTF8Identifier: false,
        throwOnInvalidBytes: false);

    private static void Main()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        CheckSourceAnchors();

        string tempRoot = Path.Combine(
            Path.GetTempPath(),
            "wave39-003-npcaction-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            CheckDefaultAcpAndCreation(tempRoot);
            CheckAnsiLinesAndRemoval(tempRoot);
            CheckUtf8BomAndNoBom(tempRoot);
            CheckUtf16Bom(tempRoot);
            CheckFailureHandling(tempRoot);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }

        Check(!Directory.Exists(tempRoot), "the temporary local test directory is removed");
        Console.WriteLine("Wave 39 / 003 NpcActionCmd ANSI file I/O checks passed.");
    }

    private static void CheckSourceAnchors()
    {
        string npc = Read("NpcActionCmd.pas");
        Check(npc.Contains("StringListHelper", StringComparison.Ordinal) &&
              npc.Contains("procedure AddList(sHumName, sListFileName: string);", StringComparison.Ordinal) &&
              npc.Contains("procedure DelList(sHumName, sListFileName: string);", StringComparison.Ordinal) &&
              npc.Contains("LoadList.LoadFromFile(sListFileName);", StringComparison.Ordinal) &&
              npc.Contains("LoadList.SaveToFile(sListFileName);", StringComparison.Ordinal) &&
              npc.Contains("if not DirectoryExists(s10) then", StringComparison.Ordinal) &&
              npc.Contains("ForceDirectories(s10);", StringComparison.Ordinal) &&
              !npc.Contains("TStringStream", StringComparison.Ordinal),
            "NpcActionCmd uses the TStringList helper for load/save rather than TStringStream");

        string helper = Read("StringListHelper.pas");
        Check(helper.Contains("LoadFromStream(Stream, nil);", StringComparison.Ordinal) &&
              helper.Contains("TEncoding.GetBufferEncoding(Buffer, Encoding, DefaultEncoding)", StringComparison.Ordinal) &&
              helper.Contains("SetEncoding(Encoding); // Keep Encoding in case the stream is saved", StringComparison.Ordinal) &&
              helper.Contains("SetTextStr(Encoding.GetString(Buffer, Size, Length(Buffer) - Size));", StringComparison.Ordinal),
            "StringListHelper detects an encoding, stores it on TStringList, and then parses decoded text");

        string encoding = Read("EncodingHelper.pas");
        Check(encoding.Contains("TEncoding.UTF8.GetPreamble", StringComparison.Ordinal) &&
              encoding.Contains("TEncoding.Unicode.GetPreamble", StringComparison.Ordinal) &&
              encoding.Contains("TEncoding.BigEndianUnicode.GetPreamble", StringComparison.Ordinal) &&
              encoding.Contains("else if IsBufferUTF8(Buffer) then", StringComparison.Ordinal) &&
              encoding.Contains("AEncoding := TEncoding.NoBomUTF8", StringComparison.Ordinal) &&
              encoding.Contains("$F8..$FB", StringComparison.Ordinal) &&
              encoding.Contains("$FC..$FD", StringComparison.Ordinal),
            "EncodingHelper checks BOMs first, then the legacy permissive UTF-8 pattern, then the default ACP");

        string port = Read("NpcActionCmd.cs");
        Check(!port.Contains("File.ReadAllLines", StringComparison.Ordinal) &&
              !port.Contains("File.WriteAllLines", StringComparison.Ordinal) &&
              !port.Contains("DllImport", StringComparison.Ordinal) &&
              !port.Contains("GetACP", StringComparison.Ordinal) &&
              port.Contains("SelectDelphiListEncoding", StringComparison.Ordinal) &&
              port.Contains("Encoding.GetEncoding(", StringComparison.Ordinal),
            "the managed file path no longer delegates to UTF-8 File text APIs and adds no native ACP import");
    }

    private static void CheckDefaultAcpAndCreation(string tempRoot)
    {
        var logs = new List<string>();
        Encoding defaultEncoding = ExpectedDefaultEncoding();
        const string relative = "missing-default.txt";
        string path = Path.Combine(tempRoot, relative);

        NpcActionCmd.AddListEntry(tempRoot, relative, Chinese, logs.Add);
        Check(logs.Count == 0, "creating a missing list reports no errors");
        CheckFileBytes(path, SavedBytes(defaultEncoding, Chinese + "\r\n"),
            "a missing file is created with the default ACP and no UTF-8-only policy");
        if (OperatingSystem.IsWindows() && defaultEncoding.CodePage == 936)
        {
            CheckFileBytes(path, [0xD6, 0xD0, 0xCE, 0xC4, 0x0D, 0x0A],
                "zh-CN ACP936 saves Chinese as D6 D0 CE C4 and CRLF");
            Check(!File.ReadAllBytes(path).AsSpan().StartsWith(Utf8Preamble),
                "ACP936 save does not emit a UTF-8 BOM");
        }

        string nestedRelative = Path.Combine("nested", "lists", "names.txt");
        NpcActionCmd.AddListEntry(tempRoot, nestedRelative, "Player", logs.Add);
        Check(logs.Count == 0, "creating a nested list reports no errors");
        CheckFileBytes(Path.Combine(tempRoot, nestedRelative), Encoding.ASCII.GetBytes("Player\r\n"),
            "a missing parent directory is created before SaveToFile");

        string emptyRelative = "empty.txt";
        string emptyPath = Path.Combine(tempRoot, emptyRelative);
        File.WriteAllBytes(emptyPath, []);
        NpcActionCmd.AddListEntry(tempRoot, emptyRelative, LineA, logs.Add, CodePage(936));
        Check(logs.Count == 0, "adding to an empty file reports no errors");
        CheckFileBytes(emptyPath, CodePage(936).GetBytes(LineA + "\r\n"),
            "an empty file falls back to the ACP and saves CRLF without a BOM");
    }

    private static void CheckAnsiLinesAndRemoval(string tempRoot)
    {
        Encoding ansi936 = CodePage(936);
        var logs = new List<string>();
        const string linesRelative = "ansi-lines.txt";
        string linesPath = Path.Combine(tempRoot, linesRelative);
        File.WriteAllBytes(linesPath, ansi936.GetBytes(LineA + "\n\n" + LineB + "\r\n" + LineC + "\r"));

        NpcActionCmd.AddListEntry(tempRoot, linesRelative, LineD, logs.Add, ansi936);
        Check(logs.Count == 0, "adding to a CP936 list reports no errors");
        CheckFileBytes(
            linesPath,
            ansi936.GetBytes(LineA + "\r\n\r\n" + LineB + "\r\n" + LineC + "\r\n" + LineD + "\r\n"),
            "LF, CRLF, CR, and interior empty lines parse and save as trailing-CRLF CP936");

        const string duplicateRelative = "ansi-duplicate.txt";
        string duplicatePath = Path.Combine(tempRoot, duplicateRelative);
        byte[] originalDuplicate = ansi936.GetBytes("  " + LineA + "  \n");
        File.WriteAllBytes(duplicatePath, originalDuplicate);
        NpcActionCmd.AddListEntry(tempRoot, duplicateRelative, LineA, logs.Add, ansi936);
        Check(logs.Count == 0, "a trimmed duplicate is a no-op");
        CheckFileBytes(duplicatePath, originalDuplicate,
            "a duplicate match does not rewrite the original encoding or line ending");

        const string removeRelative = "ansi-remove.txt";
        string removePath = Path.Combine(tempRoot, removeRelative);
        File.WriteAllBytes(removePath, ansi936.GetBytes(LineA + "\r\n" + LineB + "\r\n"));

        NpcActionCmd.RemoveListEntry(tempRoot, removeRelative, LineB, logs.Add, ansi936);
        Check(logs.Count == 0, "removing an existing ACP entry reports no errors");
        CheckFileBytes(removePath, ansi936.GetBytes(LineA + "\r\n"),
            "removal saves the remaining CP936 entries with CRLF");

        NpcActionCmd.RemoveListEntry(tempRoot, removeRelative, LineA, logs.Add, ansi936);
        CheckFileBytes(removePath, [], "removing the last ACP entry leaves a zero-byte file without a BOM");

        const string missingRelative = "absent.txt";
        string missingPath = Path.Combine(tempRoot, missingRelative);
        NpcActionCmd.RemoveListEntry(tempRoot, missingRelative, LineA, logs.Add, ansi936);
        Check(logs.Count == 1 && logs[0] == "文件不存在 => " + missingPath && !File.Exists(missingPath),
            "removing from a missing file logs the Delphi message and does not create it");
    }

    private static void CheckUtf8BomAndNoBom(string tempRoot)
    {
        Encoding ansi936 = CodePage(936);
        var logs = new List<string>();

        const string noBomRelative = "utf8-nobom.txt";
        string noBomPath = Path.Combine(tempRoot, noBomRelative);
        File.WriteAllBytes(noBomPath, Utf8NoBom.GetBytes(LineA + "\n" + LineB + "\n"));
        NpcActionCmd.AddListEntry(tempRoot, noBomRelative, LineC, logs.Add, ansi936);
        Check(logs.Count == 0, "adding to a BOM-less UTF-8 list reports no errors");
        CheckFileBytes(
            noBomPath,
            Concat(Utf8Preamble, Utf8NoBom.GetBytes(LineA + "\r\n" + LineB + "\r\n" + LineC + "\r\n")),
            "BOM-less UTF-8 is detected, decoded as UTF-8, and saved as BOM UTF-8 after the SetEncoding clone");

        const string noBomDuplicateRelative = "utf8-nobom-duplicate.txt";
        string noBomDuplicatePath = Path.Combine(tempRoot, noBomDuplicateRelative);
        byte[] originalNoBom = Utf8NoBom.GetBytes(LineA + "\n");
        File.WriteAllBytes(noBomDuplicatePath, originalNoBom);
        NpcActionCmd.AddListEntry(tempRoot, noBomDuplicateRelative, LineA, logs.Add, ansi936);
        CheckFileBytes(noBomDuplicatePath, originalNoBom,
            "a duplicate in BOM-less UTF-8 is not rewritten and stays BOM-less with LF");

        const string bomRelative = "utf8-bom.txt";
        string bomPath = Path.Combine(tempRoot, bomRelative);
        File.WriteAllBytes(bomPath, Concat(Utf8Preamble, Utf8NoBom.GetBytes(LineA + "\n" + LineB)));
        NpcActionCmd.AddListEntry(tempRoot, bomRelative, LineC, logs.Add, ansi936);
        CheckFileBytes(
            bomPath,
            Concat(Utf8Preamble, Utf8NoBom.GetBytes(LineA + "\r\n" + LineB + "\r\n" + LineC + "\r\n")),
            "UTF-8 BOM is stripped for parsing and retained on save");

        const string removeBomRelative = "utf8-bom-remove.txt";
        string removeBomPath = Path.Combine(tempRoot, removeBomRelative);
        File.WriteAllBytes(removeBomPath, Concat(Utf8Preamble, Utf8NoBom.GetBytes(LineA + "\n")));
        NpcActionCmd.RemoveListEntry(tempRoot, removeBomRelative, LineA, logs.Add, ansi936);
        CheckFileBytes(removeBomPath, Utf8Preamble,
            "removing the last UTF-8 BOM entry saves only the encoding preamble");

        const string removeNoBomRelative = "utf8-nobom-remove.txt";
        string removeNoBomPath = Path.Combine(tempRoot, removeNoBomRelative);
        File.WriteAllBytes(removeNoBomPath, Utf8NoBom.GetBytes(LineA));
        NpcActionCmd.RemoveListEntry(tempRoot, removeNoBomRelative, LineA, logs.Add, ansi936);
        CheckFileBytes(removeNoBomPath, Utf8Preamble,
            "saving an emptied list loaded from BOM-less UTF-8 also writes the cloned BOM encoding");
    }

    private static void CheckUtf16Bom(string tempRoot)
    {
        Encoding ansi936 = CodePage(936);
        var logs = new List<string>();

        CheckUtf16RoundTrip(tempRoot, "utf16le.txt", Encoding.Unicode, Utf16LePreamble, logs, ansi936);
        CheckUtf16RoundTrip(tempRoot, "utf16be.txt", Encoding.BigEndianUnicode, Utf16BePreamble, logs, ansi936);
    }

    private static void CheckUtf16RoundTrip(
        string tempRoot,
        string relative,
        Encoding encoding,
        byte[] preamble,
        List<string> logs,
        Encoding ansi936)
    {
        string path = Path.Combine(tempRoot, relative);
        File.WriteAllBytes(path, Concat(preamble, encoding.GetBytes(LineA + "\n" + LineB)));
        NpcActionCmd.AddListEntry(tempRoot, relative, LineC, logs.Add, ansi936);
        Check(logs.Count == 0, $"{relative} add reports no errors");
        CheckFileBytes(
            path,
            Concat(preamble, encoding.GetBytes(LineA + "\r\n" + LineB + "\r\n" + LineC + "\r\n")),
            $"{relative} retains its decoded encoding and BOM across save");
    }

    private static void CheckFailureHandling(string tempRoot)
    {
        Encoding ansi936 = CodePage(936);
        var logs = new List<string>();

        const string invalidRelative = "invalid\0name.txt";
        NpcActionCmd.AddListEntry(tempRoot, invalidRelative, "Player", logs.Add, ansi936);
        Check(logs.SequenceEqual(["保存失败 => " + Path.Combine(tempRoot, invalidRelative)]),
            "an invalid path is caught as a save failure");

        string blocker = Path.Combine(tempRoot, "blocker");
        File.WriteAllBytes(blocker, [0x41]);
        string blockedRelative = Path.Combine("blocker", "child.txt");
        logs.Clear();
        NpcActionCmd.AddListEntry(tempRoot, blockedRelative, "Player", logs.Add, ansi936);
        Check(logs.SequenceEqual(["保存失败 => " + Path.Combine(tempRoot, blockedRelative)]),
            "a file blocking parent directory creation is caught as a save failure");

        if (OperatingSystem.IsWindows())
        {
            const string lockedRelative = "locked.txt";
            string lockedPath = Path.Combine(tempRoot, lockedRelative);
            byte[] original = ansi936.GetBytes(LineA + "\r\n");
            File.WriteAllBytes(lockedPath, original);
            logs.Clear();
            using (var lockStream = new FileStream(lockedPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                NpcActionCmd.AddListEntry(tempRoot, lockedRelative, LineB, logs.Add, ansi936);
            }
            Check(logs.SequenceEqual([
                    "读取失败 => " + lockedPath,
                    "保存失败 => " + lockedPath
                ]),
                "an unreadable file logs the read failure and then the ACP fallback save failure");
            CheckFileBytes(lockedPath, original, "a failed locked load/save leaves the original bytes untouched");
        }
    }

    private static Encoding ExpectedDefaultEncoding()
    {
        if (!OperatingSystem.IsWindows())
            return Encoding.Default;
        return Encoding.GetEncoding(
            0,
            EncoderFallback.ReplacementFallback,
            DecoderFallback.ReplacementFallback);
    }

    private static Encoding CodePage(int codePage) =>
        Encoding.GetEncoding(
            codePage,
            EncoderFallback.ReplacementFallback,
            DecoderFallback.ReplacementFallback);

    private static byte[] SavedBytes(Encoding encoding, string text)
    {
        byte[] body = encoding.GetBytes(text);
        byte[] preamble = encoding.GetPreamble();
        return preamble.Length == 0 ? body : Concat(preamble, body);
    }

    private static byte[] Concat(params byte[][] parts)
    {
        int length = 0;
        foreach (byte[] part in parts)
            length += part.Length;

        byte[] result = new byte[length];
        int offset = 0;
        foreach (byte[] part in parts)
        {
            Buffer.BlockCopy(part, 0, result, offset, part.Length);
            offset += part.Length;
        }
        return result;
    }

    private static void CheckFileBytes(string path, byte[] expected, string message)
    {
        byte[] actual = File.ReadAllBytes(path);
        if (!actual.AsSpan().SequenceEqual(expected))
        {
            throw new InvalidOperationException(
                "FAILED: " + message +
                "\n  expected: " + Convert.ToHexString(expected) +
                "\n  actual:   " + Convert.ToHexString(actual));
        }
    }

    private static string Read(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("FAILED: " + message);
    }
}
