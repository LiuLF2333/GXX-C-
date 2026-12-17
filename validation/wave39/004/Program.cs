using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

        string tempRoot = Path.Combine(
            Path.GetTempPath(),
            "GameOfGeeM2-wave39-004-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);
        try
        {
            CheckSourceAnchors();
            CheckDefaultAcpAndBomDetection();
            CheckAnsiBestFitCanonicalization();
            CheckHistoryCodecAndRoundTrip(tempRoot);
            CheckScriptBomAndEncodingRoundTrip(tempRoot);
            CheckSynEditLineEndingRules(tempRoot);
            CheckFormIntegration(tempRoot);
            CheckFailureBoundaries(tempRoot);
            Console.WriteLine("Wave 39 / 004 fTxtEditor ACP, history, BOM, and line-ending checks passed.");
        }
        finally
        {
            Directory.Delete(tempRoot, recursive: true);
        }
    }

    private static void CheckSourceAnchors()
    {
        string pas = Read("fTxtEditor.pas");
        string dfm = Read("fTxtEditor.dfm");
        string candidate = Read("fTxtEditor.cs");
        string synEdit = Read("SynEditTextBuffer.pas");

        Check(pas.Contains("tmpStrs := TStringList.Create;", StringComparison.Ordinal) &&
              pas.Contains("tmpStrs.LoadFromFile(tmpFile);", StringComparison.Ordinal) &&
              pas.Contains("tmpStrs.SaveToFile(ExtractFilePath(ParamStr(0)) + 'EditorHisory.txt');", StringComparison.Ordinal),
            "Delphi loads and saves EditorHisory.txt through TStringList instances");
        Check(pas.Contains("syndtScriptEditor.Lines.LoadFromFile(AFilePath);", StringComparison.Ordinal) &&
              pas.Contains("syndtScriptEditor.Lines.SaveToFile(FCurrFile);", StringComparison.Ordinal),
            "Delphi loads and saves script text through SynEdit.Lines");
        Check(pas.Contains("FileName: string;", StringComparison.Ordinal) &&
              pas.Contains("FilePath: string;", StringComparison.Ordinal),
            "THistory path fields are Delphi string values rather than bounded ShortStrings");

        int saveAsStart = dfm.IndexOf("object actSaveAs: TAction", StringComparison.Ordinal);
        int saveAsEnd = saveAsStart < 0 ? -1 : dfm.IndexOf("end", saveAsStart, StringComparison.Ordinal);
        string saveAsBlock = saveAsStart >= 0 && saveAsEnd > saveAsStart
            ? dfm[saveAsStart..saveAsEnd]
            : string.Empty;
        Check(dfm.Contains("object syndtScriptEditor: TSynEdit", StringComparison.Ordinal) &&
              !dfm.Contains("FileFormat =", StringComparison.Ordinal) &&
              !dfm.Contains("AppendNewLineAtEOF =", StringComparison.Ordinal),
            "the DFM does not override SynEdit's default DOS line-ending format");
        Check(saveAsBlock.Length > 0 && !saveAsBlock.Contains("OnExecute", StringComparison.Ordinal),
            "Delphi leaves actSaveAs without an execution handler");

        Check(synEdit.Contains("SetFileFormat(sffDos);", StringComparison.Ordinal) &&
              synEdit.Contains("LB := WideCRLF;", StringComparison.Ordinal) &&
              synEdit.Contains("sffUnix:", StringComparison.Ordinal) &&
              synEdit.Contains("LB := WideLF;", StringComparison.Ordinal) &&
              synEdit.Contains("sffMac:", StringComparison.Ordinal) &&
              synEdit.Contains("LB := WideCR;", StringComparison.Ordinal) &&
              synEdit.Contains("sffUnicode:", StringComparison.Ordinal) &&
              synEdit.Contains("LB := WideLineSeparator;", StringComparison.Ordinal),
            "SynEdit defaults to CRLF and streams DOS, Unix, Mac, and Unicode line separators");

        Check(candidate.Contains("private Encoding _fileEncoding = TxtEditorFileCodec.DefaultAnsiEncoding;", StringComparison.Ordinal) &&
              candidate.Contains("private string _fileLineEnding = TxtEditorFileCodec.DefaultLineEnding;", StringComparison.Ordinal) &&
              candidate.Contains("TxtEditorFileCodec.ReadHistoryFile(HistoryPath)", StringComparison.Ordinal) &&
              candidate.Contains("TxtEditorFileCodec.WriteHistoryFile(", StringComparison.Ordinal) &&
              candidate.Contains("private static readonly UTF8Encoding StrictUtf8Decoder", StringComparison.Ordinal) &&
              candidate.Contains("FileShare.Read", StringComparison.Ordinal) &&
              candidate.Contains("FileShare.None", StringComparison.Ordinal) &&
              !candidate.Contains("new UTF8Encoding(false)", StringComparison.Ordinal) &&
              !candidate.Contains("File.ReadAllLines(HistoryPath)", StringComparison.Ordinal) &&
              !candidate.Contains("File.WriteAllLines(HistoryPath)", StringComparison.Ordinal),
            "managed editor defaults and history I/O no longer use implicit UTF-8");
    }

    private static void CheckDefaultAcpAndBomDetection()
    {
        int expectedCodePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : 1252;
        Check(TxtEditorFileCodec.DefaultAnsiEncoding.CodePage == expectedCodePage,
            "default editor encoding follows Windows GetACP rather than UTF-8");

        CultureInfo originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            Check(TxtEditorFileCodec.DefaultAnsiEncoding.CodePage == expectedCodePage,
                "default editor encoding is independent of CurrentCulture");
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }

        Encoding cp1252 = CodePage(1252);
        CheckDetected([], cp1252, 1252, false, "empty file falls back to the supplied ACP");
        CheckDetected([0xFF], cp1252, 1252, false, "one-byte UTF-16 prefix is not a BOM");
        CheckDetected([0xEF, 0xBB], cp1252, 1252, false, "truncated UTF-8 BOM is not detected");
        CheckDetected([0xEF, 0xBB, 0xBF, 0x41], cp1252, Encoding.UTF8.CodePage, true,
            "UTF-8 BOM selects UTF-8");
        CheckDetected([0xFF, 0xFE, 0x41, 0x00], cp1252, Encoding.Unicode.CodePage, true,
            "UTF-16LE BOM selects Unicode");
        CheckDetected([0xFE, 0xFF, 0x00, 0x41], cp1252, Encoding.BigEndianUnicode.CodePage, true,
            "UTF-16BE BOM selects BigEndianUnicode");
        CheckDetected([0xFF, 0xFE, 0x00, 0x00], cp1252, Encoding.Unicode.CodePage, true,
            "Delphi's BOM order classifies a UTF-32LE prefix as UTF-16LE");
    }

    private static void CheckAnsiBestFitCanonicalization()
    {
        Encoding cp1252 = CodePage(1252);
        Encoding cp936 = CodePage(936);

        Check(TxtEditorFileCodec.EncodeScript("A\u03A9B", cp1252, hasBom: false, "\r\n")
                .SequenceEqual(Encoding.ASCII.GetBytes("AOB")),
            "CP1252 file encoding uses Windows flags-zero best fit (A-omega-B -> AOB)");
        Check(TxtEditorFileCodec.EncodeScript("A\u00B2B", cp936, hasBom: false, "\r\n")
                .SequenceEqual(Encoding.ASCII.GetBytes("A2B")),
            "CP936 file encoding uses Windows flags-zero best fit (A-superscript2-B -> A2B)");
        Check(TxtEditorFileCodec.EncodeScript("A\u4E2DB", cp1252, hasBom: false, "\r\n")
                .SequenceEqual(Encoding.ASCII.GetBytes("A?B")),
            "unmappable file text uses the Windows ANSI replacement character");

        byte[] cp936Chinese = TxtEditorFileCodec.EncodeScript(
            "A\u4E2DB", cp936, hasBom: false, "\r\n");
        Check(cp936Chinese.SequenceEqual(new byte[] { 0x41, 0xD6, 0xD0, 0x42 }),
            "CP936 representable Chinese text keeps exact double-byte code units");
        var decoded = TxtEditorFileCodec.DecodeScript(cp936Chinese, cp936);
        Check(decoded.Text == "A\u4E2DB" &&
              decoded.Encoding.CodePage == 936 &&
              !decoded.HasBom &&
              decoded.LineEnding == "\r\n",
            "ACP bytes round-trip through the detected encoding");

        byte[] history = TxtEditorFileCodec.EncodeHistoryLines(["A\u03A9B"], cp1252);
        Check(history.SequenceEqual(Encoding.ASCII.GetBytes("AOB\r\n")),
            "history persistence shares the same ANSI best-fit conversion");
        Check(TxtEditorFileCodec.DecodeHistoryLines(history, cp1252).SequenceEqual(["AOB"]),
            "history reload observes the canonicalized ANSI path text");
    }

    private static void CheckHistoryCodecAndRoundTrip(string tempRoot)
    {
        Encoding cp1252 = CodePage(1252);
        Encoding cp936 = CodePage(936);
        string historyPath = Path.Combine(tempRoot, "history-cp936.txt");

        TxtEditorFileCodec.WriteHistoryFile(
            historyPath,
            [@"C:\中.txt"],
            cp936);
        byte[] expected = [0x43, 0x3A, 0x5C, 0xD6, 0xD0, 0x2E, 0x74, 0x78, 0x74, 0x0D, 0x0A];
        Check(File.ReadAllBytes(historyPath).SequenceEqual(expected),
            "history output is ACP encoded, BOM-less, CRLF terminated, and trailing-newline terminated");
        Check(TxtEditorFileCodec.ReadHistoryFile(historyPath, cp936).SequenceEqual([@"C:\中.txt"]),
            "ACP history bytes decode to the original path");

        string emptyHistory = Path.Combine(tempRoot, "history-empty.txt");
        TxtEditorFileCodec.WriteHistoryFile(emptyHistory, [], cp936);
        Check(File.ReadAllBytes(emptyHistory).Length == 0 &&
              TxtEditorFileCodec.ReadHistoryFile(emptyHistory, cp936).Length == 0,
            "an empty TStringList history creates an empty file and reloads as zero entries");

        Check(TxtEditorFileCodec.DecodeHistoryLines(
                cp1252.GetBytes("a\r\nb\nc\rd\r\n"), cp1252)
                .SequenceEqual(["a", "b", "c", "d"]),
            "history loading splits CRLF, LF, and CR like TStrings.SetTextStr");
        Check(TxtEditorFileCodec.DecodeHistoryLines(
                cp1252.GetBytes("a\r\n"), cp1252).SequenceEqual(["a"]) &&
              TxtEditorFileCodec.DecodeHistoryLines(
                cp1252.GetBytes("a\r\n\r\n"), cp1252).SequenceEqual(["a", ""]) &&
              TxtEditorFileCodec.DecodeHistoryLines(
                cp1252.GetBytes("\r\n"), cp1252).SequenceEqual([""]),
            "TStrings history parsing keeps blank records but does not invent an extra final line");

        foreach ((Encoding encoding, string label) in new[]
                 {
                     (Encoding.UTF8, "UTF-8"),
                     (Encoding.Unicode, "UTF-16LE"),
                     (Encoding.BigEndianUnicode, "UTF-16BE")
                 })
        {
            string bomHistory = Path.Combine(tempRoot, "history-" + encoding.CodePage + ".txt");
            string pathLine = @"C:\一.txt";
            File.WriteAllBytes(
                bomHistory,
                Concat(encoding.GetPreamble(), encoding.GetBytes(pathLine + "\r\n")));
            Check(TxtEditorFileCodec.ReadHistoryFile(bomHistory, cp936).SequenceEqual([pathLine]),
                $"{label} BOM history is decoded before loading");

            TxtEditorFileCodec.WriteHistoryFile(bomHistory, [pathLine], cp936);
            byte[] rewritten = File.ReadAllBytes(bomHistory);
            Check(rewritten.SequenceEqual(new byte[]
                  {
                      0x43, 0x3A, 0x5C, 0xD2, 0xBB, 0x2E, 0x74, 0x78, 0x74, 0x0D, 0x0A
                  }),
                $"history save rebuilds a fresh {label}-independent ACP TStringList");
        }

        string defaultHistory = Path.Combine(tempRoot, "history-default.txt");
        TxtEditorFileCodec.WriteHistoryFile(defaultHistory, [@"C:\plain.txt"]);
        Check(File.ReadAllBytes(defaultHistory).SequenceEqual(
                Encoding.ASCII.GetBytes("C:\\plain.txt\r\n")),
            "default history persistence writes bytes compatible with Windows ACP");

        string longHistoryPath = Path.Combine(tempRoot, "history-long.txt");
        string longEntry = @"C:\" + new string('x', 300) + ".txt";
        TxtEditorFileCodec.WriteHistoryFile(longHistoryPath, [longEntry], cp936);
        Check(File.ReadAllBytes(longHistoryPath).Length == longEntry.Length + 2 &&
              TxtEditorFileCodec.ReadHistoryFile(longHistoryPath, cp936).SequenceEqual([longEntry]),
            "history records are Unicode strings without a 255-byte ShortString truncation");
    }

    private static void CheckScriptBomAndEncodingRoundTrip(string tempRoot)
    {
        Encoding cp1252 = CodePage(1252);
        Encoding cp936 = CodePage(936);

        string acpPath = Path.Combine(tempRoot, "script-acp.txt");
        File.WriteAllBytes(acpPath, [0x41, 0xD6, 0xD0, 0x42, 0x0D, 0x0A]);
        var acp = TxtEditorFileCodec.ReadScriptFile(acpPath, cp936);
        Check(acp.Text == "A\u4E2DB\r\n" &&
              acp.Encoding.CodePage == 936 &&
              !acp.HasBom &&
              acp.LineEnding == "\r\n",
            "BOM-less script bytes use the fallback ACP and detect CRLF");
        TxtEditorFileCodec.WriteScriptFile(
            acpPath, acp.Text, acp.Encoding, acp.HasBom, acp.LineEnding);
        Check(File.ReadAllBytes(acpPath).AsSpan().SequenceEqual(
                new byte[] { 0x41, 0xD6, 0xD0, 0x42, 0x0D, 0x0A }),
            "ACP script round-trip stays BOM-less and preserves its double-byte characters");

        string bomlessUtf8Path = Path.Combine(tempRoot, "script-bomless-utf8.txt");
        File.WriteAllBytes(bomlessUtf8Path, [0xC3, 0xA9, 0x0A]);
        var bomless = TxtEditorFileCodec.ReadScriptFile(bomlessUtf8Path, cp1252);
        Check(bomless.Text == "\u00C3\u00A9\n" &&
              bomless.Encoding.CodePage == 1252 &&
              !bomless.HasBom &&
              bomless.Text != "\u00E9\n",
            "BOM-less UTF-8 is not sniffed and is decoded through the ACP fallback");

        string utf8Path = Path.Combine(tempRoot, "script-utf8-bom.txt");
        string utf8Text = "第一行\n第二行\n";
        File.WriteAllBytes(
            utf8Path,
            Concat(Encoding.UTF8.GetPreamble(), Encoding.UTF8.GetBytes(utf8Text)));
        var utf8 = TxtEditorFileCodec.ReadScriptFile(utf8Path, cp936);
        Check(utf8.Text == utf8Text &&
              utf8.Encoding.CodePage == Encoding.UTF8.CodePage &&
              utf8.HasBom &&
              utf8.LineEnding == "\n",
            "UTF-8 BOM selects UTF-8, strips one BOM, and detects LF");
        string utf8Changed = "第一行\n第二行\n第三行\n";
        TxtEditorFileCodec.WriteScriptFile(
            utf8Path, utf8Changed, utf8.Encoding, utf8.HasBom, utf8.LineEnding);
        byte[] utf8Saved = File.ReadAllBytes(utf8Path);
        Check(utf8Saved.AsSpan(0, 3).SequenceEqual(Encoding.UTF8.Preamble) &&
              utf8Saved.Length == 3 + Encoding.UTF8.GetByteCount(utf8Changed) &&
              Encoding.UTF8.GetString(utf8Saved, 3, utf8Saved.Length - 3) == utf8Changed,
            "saving a UTF-8 BOM document preserves exactly one BOM and LF endings");

        foreach (Encoding utf16 in new[] { Encoding.Unicode, Encoding.BigEndianUnicode })
        {
            string path = Path.Combine(tempRoot, "script-" + utf16.CodePage + ".txt");
            string original = "\u7532\r\n\u4E59\r\n";
            File.WriteAllBytes(
                path,
                Concat(utf16.GetPreamble(), utf16.GetBytes(original)));
            var loaded = TxtEditorFileCodec.ReadScriptFile(path, cp936);
            Check(loaded.Text == original &&
                  loaded.Encoding.CodePage == utf16.CodePage &&
                  loaded.HasBom &&
                  loaded.LineEnding == "\r\n",
                $"UTF-16 code page {utf16.CodePage} preserves its BOM and text");

            string changed = "\u4E19\r\n\u4E01\r\n";
            TxtEditorFileCodec.WriteScriptFile(
                path, changed, loaded.Encoding, loaded.HasBom, loaded.LineEnding);
            byte[] saved = File.ReadAllBytes(path);
            Check(saved.AsSpan(0, 2).SequenceEqual(utf16.GetPreamble()) &&
                  utf16.GetString(saved, 2, saved.Length - 2) == changed,
                $"UTF-16 code page {utf16.CodePage} reload/save round-trips its BOM");

            string surrogatePath = Path.Combine(tempRoot, "script-surrogate-" + utf16.CodePage + ".txt");
            byte[] loneSurrogate = utf16.CodePage == Encoding.Unicode.CodePage
                ? [0x00, 0xD8]
                : [0xD8, 0x00];
            File.WriteAllBytes(surrogatePath, Concat(utf16.GetPreamble(), loneSurrogate));
            var surrogateLoaded = TxtEditorFileCodec.ReadScriptFile(surrogatePath, cp936);
            Check(surrogateLoaded.Text == "\uD800" &&
                  surrogateLoaded.Encoding.CodePage == utf16.CodePage &&
                  surrogateLoaded.HasBom,
                $"UTF-16 code page {utf16.CodePage} preserves an unpaired surrogate code unit");
            TxtEditorFileCodec.WriteScriptFile(
                surrogatePath,
                surrogateLoaded.Text,
                surrogateLoaded.Encoding,
                surrogateLoaded.HasBom,
                surrogateLoaded.LineEnding);
            Check(File.ReadAllBytes(surrogatePath).SequenceEqual(
                    Concat(utf16.GetPreamble(), loneSurrogate)),
                $"UTF-16 code page {utf16.CodePage} saves an unpaired surrogate without replacement");
        }

        string oddUtf16Path = Path.Combine(tempRoot, "script-utf16-odd-byte.txt");
        File.WriteAllBytes(oddUtf16Path, [0xFF, 0xFE, 0x41, 0x00, 0x42]);
        var oddUtf16 = TxtEditorFileCodec.ReadScriptFile(oddUtf16Path, cp1252);
        Check(oddUtf16.Text == "A" &&
              oddUtf16.Encoding.CodePage == Encoding.Unicode.CodePage &&
              oddUtf16.HasBom,
            "UTF-16LE decode ignores an odd trailing byte after a complete code unit");
        TxtEditorFileCodec.WriteScriptFile(
            oddUtf16Path, oddUtf16.Text, oddUtf16.Encoding, oddUtf16.HasBom, oddUtf16.LineEnding);
        Check(File.ReadAllBytes(oddUtf16Path).AsSpan().SequenceEqual(
                new byte[] { 0xFF, 0xFE, 0x41, 0x00 }),
            "saving a once-odd UTF-16 payload emits complete code units only");

        foreach ((Encoding encoding, string label) in new[]
                 {
                     (Encoding.UTF8, "UTF-8"),
                     (Encoding.Unicode, "UTF-16LE")
                 })
        {
            string bomOnlyPath = Path.Combine(tempRoot, "bom-only-" + encoding.CodePage + ".txt");
            File.WriteAllBytes(bomOnlyPath, encoding.GetPreamble());
            var bomOnly = TxtEditorFileCodec.ReadScriptFile(bomOnlyPath, cp1252);
            Check(bomOnly.Text.Length == 0 && bomOnly.Encoding.CodePage == encoding.CodePage && bomOnly.HasBom,
                $"{label} BOM-only file loads as an empty document with that encoding");
            TxtEditorFileCodec.WriteScriptFile(
                bomOnlyPath, "", bomOnly.Encoding, bomOnly.HasBom, bomOnly.LineEnding);
            Check(File.ReadAllBytes(bomOnlyPath).SequenceEqual(encoding.GetPreamble()),
                $"{label} BOM-only file saves back as only its preamble");
        }

        string utf32PrefixPath = Path.Combine(tempRoot, "script-utf32-prefix.txt");
        File.WriteAllBytes(utf32PrefixPath, [0xFF, 0xFE, 0x00, 0x00]);
        var utf32Prefix = TxtEditorFileCodec.ReadScriptFile(utf32PrefixPath, cp1252);
        Check(utf32Prefix.Encoding.CodePage == Encoding.Unicode.CodePage &&
              utf32Prefix.HasBom &&
              utf32Prefix.Text == "\0",
            "UTF-32LE prefix follows Delphi's UTF-16LE BOM classification");
        TxtEditorFileCodec.WriteScriptFile(
            utf32PrefixPath,
            utf32Prefix.Text,
            utf32Prefix.Encoding,
            utf32Prefix.HasBom,
            utf32Prefix.LineEnding);
        Check(File.ReadAllBytes(utf32PrefixPath).SequenceEqual(new byte[] { 0xFF, 0xFE, 0x00, 0x00 }),
            "UTF-32LE-prefix bytes survive the UTF-16LE classification round-trip");
    }

    private static void CheckSynEditLineEndingRules(string tempRoot)
    {
        Check(TxtEditorFileCodec.DetectLineEnding("") == "\r\n" &&
              TxtEditorFileCodec.DetectLineEnding("plain") == "\r\n" &&
              TxtEditorFileCodec.DetectLineEnding("a\r\nb") == "\r\n" &&
              TxtEditorFileCodec.DetectLineEnding("a\nb") == "\n" &&
              TxtEditorFileCodec.DetectLineEnding("a\rb") == "\r" &&
              TxtEditorFileCodec.DetectLineEnding("a\u2028b") == "\u2028",
            "SynEdit format detection selects DOS default, CRLF, LF, CR, and U+2028");
        Check(TxtEditorFileCodec.DetectLineEnding("a\nb\r\nc") == "\r\n" &&
              TxtEditorFileCodec.DetectLineEnding("a\nb\u2028c") == "\u2028",
            "mixed separators follow SynEdit precedence: U+2028, then DOS for mixed CR/LF");

        string mixed = "a\nb\r\nc\rd\u2028e";
        Check(TxtEditorFileCodec.DecodeScript(
                TxtEditorFileCodec.EncodeScript(mixed, Encoding.UTF8, false, "\r\n"),
                Encoding.UTF8).Text == "a\r\nb\r\nc\r\nd\r\ne",
            "DOS save normalizes every separator to CRLF");
        Check(TxtEditorFileCodec.DecodeScript(
                TxtEditorFileCodec.EncodeScript(mixed, Encoding.UTF8, false, "\n"),
                Encoding.UTF8).Text == "a\nb\nc\nd\ne",
            "Unix save normalizes every separator to LF");
        Check(TxtEditorFileCodec.DecodeScript(
                TxtEditorFileCodec.EncodeScript(mixed, Encoding.UTF8, false, "\r"),
                Encoding.UTF8).Text == "a\rb\rc\rd\re",
            "Mac save normalizes every separator to CR");
        Check(TxtEditorFileCodec.DecodeScript(
                TxtEditorFileCodec.EncodeScript(mixed, Encoding.UTF8, false, "\u2028"),
                Encoding.UTF8).Text == "a\u2028b\u2028c\u2028d\u2028e",
            "Unicode-format save normalizes every separator to U+2028");
        Check(TxtEditorFileCodec.DecodeScript(
                TxtEditorFileCodec.EncodeScript("a\n\n", Encoding.UTF8, false, "\r\n"),
                Encoding.UTF8).Text == "a\r\n\r\n",
            "line-ending normalization preserves trailing empty lines");
        Check(Encoding.UTF8.GetString(
                  TxtEditorFileCodec.EncodeScript("a", Encoding.UTF8, false, "\r\n")) == "a" &&
              Encoding.UTF8.GetString(
                  TxtEditorFileCodec.EncodeScript("a\n", Encoding.UTF8, false, "\r\n")) == "a\r\n",
            "line-ending normalization preserves absence or presence of the final terminator");
        Check(TxtEditorFileCodec.NormalizeLineEndings("a\vb", "\u2028") == "a\u2028b" &&
              TxtEditorFileCodec.NormalizeLineEndings("a\vb", "\n") == "a\vb",
            "RichTextBox's U+2028-to-VT display conversion is restored only for Unicode format");

        string fileMixed = "a\nb\r\nc\rd";
        string path = Path.Combine(tempRoot, "mixed-endings.txt");
        byte[] raw = Encoding.UTF8.GetBytes(fileMixed);
        File.WriteAllBytes(path, raw);
        var loaded = TxtEditorFileCodec.ReadScriptFile(path, Encoding.UTF8);
        Check(loaded.Text == fileMixed &&
              loaded.Encoding.CodePage == Encoding.UTF8.CodePage &&
              !loaded.HasBom &&
              loaded.LineEnding == "\r\n",
            "loaded mixed text remains readable and selects SynEdit DOS format");
        TxtEditorFileCodec.WriteScriptFile(
            path, loaded.Text, loaded.Encoding, loaded.HasBom, loaded.LineEnding);
        Check(File.ReadAllBytes(path).SequenceEqual(
                Encoding.UTF8.GetBytes("a\r\nb\r\nc\r\nd")),
            "saving a mixed-ending file rewrites it in the detected SynEdit format");

        string unicodePath = Path.Combine(tempRoot, "unicode-endings.txt");
        File.WriteAllBytes(unicodePath, Encoding.UTF8.GetBytes("x\r\ny\u2028z"));
        var unicodeLoaded = TxtEditorFileCodec.ReadScriptFile(unicodePath, Encoding.UTF8);
        Check(unicodeLoaded.Text == "x\r\ny\u2028z" &&
              unicodeLoaded.LineEnding == "\u2028",
            "a U+2028 separator overrides CR/LF and selects SynEdit Unicode format");
        TxtEditorFileCodec.WriteScriptFile(
            unicodePath,
            unicodeLoaded.Text,
            unicodeLoaded.Encoding,
            unicodeLoaded.HasBom,
            unicodeLoaded.LineEnding);
        Check(File.ReadAllBytes(unicodePath).SequenceEqual(
                Encoding.UTF8.GetBytes("x\u2028y\u2028z")),
            "saving a U+2028 file normalizes all separators to U+2028");
    }

    private static void CheckFormIntegration(string tempRoot)
    {
        int expectedCodePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : 1252;
        FieldInfo encodingField = Field(typeof(TfrmTXTEditor), "_fileEncoding");
        FieldInfo hasBomField = Field(typeof(TfrmTXTEditor), "_fileHasBom");
        FieldInfo lineEndingField = Field(typeof(TfrmTXTEditor), "_fileLineEnding");
        FieldInfo currentFileField = Field(typeof(TfrmTXTEditor), "_currentFile");
        MethodInfo saveCurrentFile = Method(typeof(TfrmTXTEditor), "SaveCurrentFile");
        MethodInfo loadScriptTxt = Method(typeof(TfrmTXTEditor), "LoadScriptTxt");

        using var form = new TfrmTXTEditor();
        Check(((Encoding)encodingField.GetValue(form)!).CodePage == expectedCodePage &&
              !(bool)hasBomField.GetValue(form)! &&
              (string)lineEndingField.GetValue(form)! == "\r\n",
            "fresh editor starts with ACP, no BOM, and SynEdit's default CRLF format");

        string probeCharacter = FindRepresentableCharacter(TxtEditorFileCodec.DefaultAnsiEncoding);
        string probeText = "header-" + probeCharacter + "\nsecond\n";
        string expectedNewText = "header-" + probeCharacter + "\r\nsecond\r\n";
        string newPath = Path.Combine(tempRoot, "new-document.txt");
        form.ScriptEditor.Text = probeText;
        form.ScriptEditor.Modified = true;
        currentFileField.SetValue(form, newPath);
        saveCurrentFile.Invoke(form, null);

        byte[] newBytes = File.ReadAllBytes(newPath);
        Check(!HasBomPrefix(newBytes) && !form.ScriptEditor.Modified,
            "first save of a new document writes no UTF-8/UTF-16 BOM and clears Modified");
        var newDecoded = TxtEditorFileCodec.DecodeScript(newBytes, TxtEditorFileCodec.DefaultAnsiEncoding);
        Check(newDecoded.Text == expectedNewText &&
              !newDecoded.HasBom &&
              newDecoded.LineEnding == "\r\n",
            "first save of a new document uses ACP and CRLF");
        if (expectedCodePage != Encoding.UTF8.CodePage && probeCharacter.Length > 0)
        {
            Check(!newBytes.SequenceEqual(Encoding.UTF8.GetBytes(expectedNewText)),
                "new-document bytes differ from UTF-8 for ACP-representable non-ASCII text");
        }

        bool loaded = (bool)loadScriptTxt.Invoke(form, [newPath, false])!;
        Check(loaded, "reloading the new document succeeds");
        Check(form.CurrentFile == newPath, "reloading the new document restores CurrentFile");
        Check(form.ScriptEditor.Text == probeText,
            "reloading the new document restores its text through RichTextBox's LF view");
        Check(((Encoding)encodingField.GetValue(form)!).CodePage == expectedCodePage,
            "reloading the new document restores the ACP encoding");
        Check(!(bool)hasBomField.GetValue(form)!,
            "reloading the new document restores no-BOM state");
        Check((string)lineEndingField.GetValue(form)! == "\r\n",
            "reloading the new document restores CRLF format");
        form.ScriptEditor.Modified = true;
        saveCurrentFile.Invoke(form, null);
        Check(TxtEditorFileCodec.DecodeScript(
                  File.ReadAllBytes(newPath), TxtEditorFileCodec.DefaultAnsiEncoding).Text ==
              expectedNewText,
            "saving a reloaded CRLF document restores RichTextBox's LF view back to CRLF on disk");

        string utf8Path = Path.Combine(tempRoot, "form-utf8-bom.txt");
        string utf8Text = "甲\n乙\n";
        File.WriteAllBytes(
            utf8Path,
            Concat(Encoding.UTF8.GetPreamble(), Encoding.UTF8.GetBytes(utf8Text)));
        loaded = (bool)loadScriptTxt.Invoke(form, [utf8Path, false])!;
        Check(loaded &&
              form.ScriptEditor.Text == utf8Text &&
              ((Encoding)encodingField.GetValue(form)!).CodePage == Encoding.UTF8.CodePage &&
              (bool)hasBomField.GetValue(form)! &&
              (string)lineEndingField.GetValue(form)! == "\n",
            "form load retains UTF-8 BOM encoding and LF format");
        form.ScriptEditor.Text = "甲\n乙\n丙\n";
        form.ScriptEditor.Modified = true;
        saveCurrentFile.Invoke(form, null);
        byte[] utf8Saved = File.ReadAllBytes(utf8Path);
        Check(utf8Saved.AsSpan(0, 3).SequenceEqual(Encoding.UTF8.Preamble) &&
              utf8Saved.Length == 3 + Encoding.UTF8.GetByteCount("甲\n乙\n丙\n") &&
              Encoding.UTF8.GetString(utf8Saved, 3, utf8Saved.Length - 3) == "甲\n乙\n丙\n" &&
              !form.ScriptEditor.Modified,
            "form save preserves a loaded UTF-8 BOM and LF endings");

        string lfAcpPath = Path.Combine(tempRoot, "form-lf-acp.txt");
        File.WriteAllBytes(
            lfAcpPath,
            TxtEditorFileCodec.EncodeScript(
                "one\ntwo\n", TxtEditorFileCodec.DefaultAnsiEncoding, false, "\n"));
        loaded = (bool)loadScriptTxt.Invoke(form, [lfAcpPath, false])!;
        Check(loaded &&
              form.ScriptEditor.Text == "one\ntwo\n" &&
              (string)lineEndingField.GetValue(form)! == "\n",
            "form load records a BOM-less ACP document's LF format");
        form.ScriptEditor.Text = "rewritten\r\nline\r\n";
        form.ScriptEditor.Modified = true;
        saveCurrentFile.Invoke(form, null);
        byte[] lfSaved = File.ReadAllBytes(lfAcpPath);
        Check(TxtEditorFileCodec.DecodeScript(lfSaved, TxtEditorFileCodec.DefaultAnsiEncoding).Text ==
              "rewritten\nline\n" &&
              lfSaved.AsSpan().IndexOf((byte)'\r') < 0,
            "form save rewrites RichTextBox CRLF input using the loaded LF format");
        loaded = (bool)loadScriptTxt.Invoke(form, [lfAcpPath, false])!;
        Check(loaded && form.ScriptEditor.Text == "rewritten\nline\n",
            "normalized LF output reloads with LF text");

        string crAcpPath = Path.Combine(tempRoot, "form-cr-acp.txt");
        File.WriteAllBytes(
            crAcpPath,
            TxtEditorFileCodec.EncodeScript(
                "one\rtwo\r", TxtEditorFileCodec.DefaultAnsiEncoding, false, "\r"));
        loaded = (bool)loadScriptTxt.Invoke(form, [crAcpPath, false])!;
        Check(loaded &&
              (string)lineEndingField.GetValue(form)! == "\r",
            "form load records a BOM-less ACP document's Mac CR format");
        form.ScriptEditor.Text = "one\ntwo\n";
        form.ScriptEditor.Modified = true;
        saveCurrentFile.Invoke(form, null);
        byte[] crSaved = File.ReadAllBytes(crAcpPath);
        Check(crSaved.SequenceEqual(
                TxtEditorFileCodec.EncodeScript(
                    "one\rtwo\r", TxtEditorFileCodec.DefaultAnsiEncoding, false, "\r")) &&
              !crSaved.Contains((byte)'\n'),
            "form save rewrites RichTextBox line separators using the loaded CR format");

        string unicodePath = Path.Combine(tempRoot, "form-unicode-format.txt");
        string unicodeOriginal = "x\r\ny\u2028z";
        File.WriteAllBytes(
            unicodePath,
            Concat(Encoding.UTF8.GetPreamble(), Encoding.UTF8.GetBytes(unicodeOriginal)));
        loaded = (bool)loadScriptTxt.Invoke(form, [unicodePath, false])!;
        Check(loaded &&
              ((Encoding)encodingField.GetValue(form)!).CodePage == Encoding.UTF8.CodePage &&
              (bool)hasBomField.GetValue(form)! &&
              (string)lineEndingField.GetValue(form)! == "\u2028",
            "form load retains a UTF-8 BOM U+2028 formatted document");
        form.ScriptEditor.Modified = true;
        saveCurrentFile.Invoke(form, null);
        byte[] unicodeSaved = File.ReadAllBytes(unicodePath);
        Check(unicodeSaved.SequenceEqual(
                Concat(
                    Encoding.UTF8.GetPreamble(),
                    Encoding.UTF8.GetBytes("x\u2028y\u2028z"))),
            "form save restores all U+2028 separators after RichTextBox handle conversion");
    }

    private static void CheckFailureBoundaries(string tempRoot)
    {
        Encoding encoding = TxtEditorFileCodec.DefaultAnsiEncoding;
        string lockedScript = Path.Combine(tempRoot, "locked-script.txt");
        byte[] original = [0x01, 0x02, 0x03, 0x04];
        File.WriteAllBytes(lockedScript, original);
        using (var hold = new FileStream(
                   lockedScript, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            CheckThrows<IOException>(
                () => TxtEditorFileCodec.ReadScriptFile(lockedScript),
                "locked script load propagates an I/O failure");
            CheckThrows<IOException>(
                () => TxtEditorFileCodec.WriteScriptFile(
                    lockedScript, "changed", encoding, false, "\r\n"),
                "locked script save propagates an I/O failure");
        }
        Check(File.ReadAllBytes(lockedScript).SequenceEqual(original),
            "a failed script save does not truncate the locked target");

        string sharedScript = Path.Combine(tempRoot, "shared-script.txt");
        File.WriteAllBytes(sharedScript, Encoding.ASCII.GetBytes("shared\r\n"));
        using (var reader = new FileStream(
                   sharedScript, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var shared = TxtEditorFileCodec.ReadScriptFile(sharedScript);
            Check(shared.Text == "shared\r\n",
                "script loading permits another reader while denying writers");
        }
        using (var writer = new FileStream(
                   sharedScript, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
        {
            CheckThrows<IOException>(
                () => TxtEditorFileCodec.ReadScriptFile(sharedScript),
                "script loading refuses to open while a writer handle exists");
        }

        string lockedHistory = Path.Combine(tempRoot, "locked-history.txt");
        File.WriteAllBytes(lockedHistory, original);
        using (var hold = new FileStream(
                   lockedHistory, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            CheckThrows<IOException>(
                () => TxtEditorFileCodec.ReadHistoryFile(lockedHistory),
                "locked history load propagates an I/O failure");
            CheckThrows<IOException>(
                () => TxtEditorFileCodec.WriteHistoryFile(lockedHistory, ["changed"]),
                "locked history save propagates an I/O failure");
        }
        Check(File.ReadAllBytes(lockedHistory).SequenceEqual(original),
            "a failed history save does not truncate the locked target");

        string malformedUtf8 = Path.Combine(tempRoot, "malformed-utf8-bom.txt");
        File.WriteAllBytes(malformedUtf8, [0xEF, 0xBB, 0xBF, 0xC3, 0x28]);
        CheckThrows<DecoderFallbackException>(
            () => TxtEditorFileCodec.ReadScriptFile(malformedUtf8),
            "UTF-8 BOM with malformed bytes raises a strict decode failure");
        CheckThrows<DecoderFallbackException>(
            () => TxtEditorFileCodec.ReadHistoryFile(malformedUtf8),
            "history loading shares Delphi's strict UTF-8 BOM decode failure");
        CheckThrows<DecoderFallbackException>(
            () => TxtEditorFileCodec.DecodeScript([0xEF, 0xBB, 0xBF, 0xC0, 0xAF]),
            "overlong UTF-8 after a BOM is rejected rather than replaced");

        var malformedBomless = TxtEditorFileCodec.DecodeScript([0xC3, 0x28], CodePage(1252));
        Check(malformedBomless.Text == "\u00C3(" && !malformedBomless.HasBom,
            "malformed bytes without a BOM still use the ACP rather than UTF-8 sniffing");

        foreach ((byte[] bom, string label) in new[]
                 {
                     (new byte[] { 0xFF, 0xFE }, "UTF-16LE"),
                     (new byte[] { 0xFE, 0xFF }, "UTF-16BE")
                 })
        {
            string oneByteUtf16 = Path.Combine(tempRoot, "one-byte-" + label + ".txt");
            File.WriteAllBytes(oneByteUtf16, Concat(bom, [0x41]));
            CheckThrows<DecoderFallbackException>(
                () => TxtEditorFileCodec.ReadScriptFile(oneByteUtf16),
                $"{label} BOM plus one payload byte raises a decode failure");
            CheckThrows<DecoderFallbackException>(
                () => TxtEditorFileCodec.ReadHistoryFile(oneByteUtf16),
                $"{label} BOM plus one history byte raises a decode failure");
        }

        string missing = Path.Combine(tempRoot, "missing-script.txt");
        CheckThrows<FileNotFoundException>(
            () => TxtEditorFileCodec.ReadScriptFile(missing),
            "missing script path fails with FileNotFoundException");
        string missingParent = Path.Combine(tempRoot, "missing-parent", "script.txt");
        CheckThrows<DirectoryNotFoundException>(
            () => TxtEditorFileCodec.WriteScriptFile(
                missingParent, "text", encoding, false, "\r\n"),
            "missing parent directory fails before creating a script file");

        string directoryPath = Path.Combine(tempRoot, "directory-as-file");
        Directory.CreateDirectory(directoryPath);
        CheckThrowsAny(
            () => TxtEditorFileCodec.ReadScriptFile(directoryPath),
            "directory path is rejected by script loading",
            typeof(IOException),
            typeof(UnauthorizedAccessException));
        CheckThrowsAny(
            () => TxtEditorFileCodec.WriteScriptFile(
                directoryPath, "text", encoding, false, "\r\n"),
            "directory path is rejected by script saving",
            typeof(IOException),
            typeof(UnauthorizedAccessException));

        if (OperatingSystem.IsWindows())
        {
            string readOnlyScript = Path.Combine(tempRoot, "read-only-script.txt");
            byte[] readOnlyOriginal = [0x41, 0x42, 0x43];
            File.WriteAllBytes(readOnlyScript, readOnlyOriginal);
            File.SetAttributes(readOnlyScript, FileAttributes.ReadOnly);
            try
            {
                CheckThrowsAny(
                    () => TxtEditorFileCodec.WriteScriptFile(
                        readOnlyScript, "changed", encoding, false, "\r\n"),
                    "read-only target rejects a script save",
                    typeof(IOException),
                    typeof(UnauthorizedAccessException));
                Check(File.ReadAllBytes(readOnlyScript).SequenceEqual(readOnlyOriginal),
                    "a failed read-only save leaves the original bytes untouched");
            }
            finally
            {
                File.SetAttributes(readOnlyScript, FileAttributes.Normal);
            }
        }

        CheckThrows<ArgumentNullException>(
            () => TxtEditorFileCodec.EncodeScript(null!, Encoding.ASCII, false, "\r\n"),
            "null script text is rejected");
        CheckThrows<ArgumentNullException>(
            () => TxtEditorFileCodec.EncodeScript("text", null!, false, "\r\n"),
            "null encoding is rejected");
        CheckThrows<ArgumentException>(
            () => TxtEditorFileCodec.NormalizeLineEndings("text", "invalid"),
            "unsupported line-ending policy is rejected");
        CheckThrows<ArgumentNullException>(
            () => TxtEditorFileCodec.DecodeHistoryLines(null!),
            "null history bytes are rejected");
        CheckThrows<ArgumentException>(
            () => TxtEditorFileCodec.EncodeHistoryLines([null!]),
            "null history records are rejected");
    }

    private static Encoding CodePage(int codePage) =>
        Encoding.GetEncoding(
            codePage,
            EncoderFallback.ReplacementFallback,
            DecoderFallback.ReplacementFallback);

    private static void CheckDetected(
        byte[] bytes,
        Encoding fallback,
        int codePage,
        bool hasBom,
        string message)
    {
        var detected = TxtEditorFileCodec.DetectEncoding(bytes, fallback);
        Check(detected.Encoding.CodePage == codePage && detected.HasBom == hasBom, message);
    }

    private static string FindRepresentableCharacter(Encoding encoding)
    {
        if (encoding.CodePage == Encoding.UTF8.CodePage)
            return "";
        foreach (char candidate in "\u00E9\u03A9\u4E2D\u3042\u0416")
        {
            string text = candidate.ToString();
            byte[] bytes = TxtEditorFileCodec.EncodeScript(text, encoding, false, "\r\n");
            if (bytes.Length > 0 &&
                !bytes.All(value => value == (byte)'?') &&
                !bytes.SequenceEqual(Encoding.UTF8.GetBytes(text)) &&
                TxtEditorFileCodec.DecodeScript(bytes, encoding).Text == text)
            {
                return text;
            }
        }
        for (int codePoint = 0x00A0; codePoint <= 0xFFFF; codePoint++)
        {
            if (codePoint is >= 0xD800 and <= 0xDFFF)
                continue;
            string text = ((char)codePoint).ToString();
            byte[] bytes = TxtEditorFileCodec.EncodeScript(text, encoding, false, "\r\n");
            if (bytes.Length > 0 &&
                !bytes.All(value => value == (byte)'?') &&
                !bytes.SequenceEqual(Encoding.UTF8.GetBytes(text)) &&
                TxtEditorFileCodec.DecodeScript(bytes, encoding).Text == text)
            {
                return text;
            }
        }
        return "";
    }

    private static bool HasBomPrefix(byte[] bytes) =>
        bytes.AsSpan().StartsWith(Encoding.UTF8.Preamble) ||
        (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) ||
        (bytes.Length >= 2 && bytes[0] == 0xFE && bytes[1] == 0xFF);

    private static byte[] Concat(byte[] first, byte[] second)
    {
        byte[] result = new byte[first.Length + second.Length];
        first.CopyTo(result, 0);
        second.CopyTo(result, first.Length);
        return result;
    }

    private static string Read(string fileName) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, fileName));

    private static FieldInfo Field(Type type, string name) =>
        type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("FAILED: field not found: " + name);

    private static MethodInfo Method(Type type, string name) =>
        type.GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("FAILED: method not found: " + name);

    private static void CheckThrows<TException>(Action action, string message)
        where TException : Exception
    {
        bool threw = false;
        try
        {
            action();
        }
        catch (TException)
        {
            threw = true;
        }
        Check(threw, message);
    }

    private static void CheckThrowsAny(
        Action action,
        string message,
        params Type[] exceptionTypes)
    {
        bool threw = false;
        try
        {
            action();
        }
        catch (Exception ex) when (exceptionTypes.Any(type => type.IsInstanceOfType(ex)))
        {
            threw = true;
        }
        Check(threw, message);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException("FAILED: " + message);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}
