using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

int checks = 0;

CheckSourceAnchors();
CheckBufferEncoding();
CheckUtf8Decoding();
CheckUtf16Decoding();
CheckWindowsLegacyDecoding();
CheckTextParsing();
CheckStreamAndFileBoundaries();
CheckNullAndRangeBoundaries();

Console.WriteLine($"StringListHelper Wave39/012 parity checks passed ({checks} checks).");

void CheckSourceAnchors()
{
    string helperPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "StringListHelper.pas"));
    Check(helperPas.Contains("TFileStream.Create(FileName, fmOpenRead or fmShareDenyWrite)", StringComparison.Ordinal),
        "Delphi opens files read-only while sharing reads");
    Check(helperPas.Contains("Size := Stream.Size - Stream.Position", StringComparison.Ordinal) &&
          helperPas.Contains("Stream.Read(Buffer, 0, Size)", StringComparison.Ordinal),
        "Delphi reads the declared stream remainder with one Read call");
    Check(helperPas.Contains("TEncoding.GetBufferEncoding(Buffer, Encoding, DefaultEncoding)", StringComparison.Ordinal) &&
          helperPas.Contains("SetEncoding(Encoding)", StringComparison.Ordinal) &&
          helperPas.Contains("SetTextStr(Encoding.GetString(Buffer, Size, Length(Buffer) - Size))", StringComparison.Ordinal),
        "Delphi detects encoding, retains it, and parses the decoded text");
    Check(helperPas.Contains("BeginUpdate", StringComparison.Ordinal) &&
          helperPas.Contains("finally", StringComparison.Ordinal) &&
          helperPas.Contains("EndUpdate", StringComparison.Ordinal),
        "Delphi balances update notifications");

    string encodingPas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EncodingHelper.pas"));
    Check(encodingPas.Contains("IsBufferUTF8(Buffer)", StringComparison.Ordinal) &&
          encodingPas.Contains("TEncoding.NoBomUTF8", StringComparison.Ordinal) &&
          encodingPas.Contains("$F8..$FB", StringComparison.Ordinal) &&
          encodingPas.Contains("$FC..$FD", StringComparison.Ordinal),
        "Delphi BOM-less UTF-8 probing retains legacy five- and six-byte forms");
}

void CheckBufferEncoding()
{
    Encoding latin1 = Encoding.Latin1;
    Encoding? selected = null;

    int preamble = StringListHelper.GetBufferEncoding(Encoding.UTF8.GetPreamble(), ref selected, latin1);
    Check(preamble == 3 && selected?.CodePage == Encoding.UTF8.CodePage,
        "UTF-8 BOM selects UTF-8 and returns the three-byte preamble length");
    Check(selected?.DecoderFallback is DecoderExceptionFallback,
        "detected UTF-8 uses Delphi's strict decoder fallback");

    selected = null;
    preamble = StringListHelper.GetBufferEncoding(Encoding.Unicode.GetPreamble(), ref selected, latin1);
    Check(preamble == 2 && selected?.CodePage == Encoding.Unicode.CodePage,
        "UTF-16LE BOM selects codepage 1200");

    selected = null;
    preamble = StringListHelper.GetBufferEncoding(Encoding.BigEndianUnicode.GetPreamble(), ref selected, latin1);
    Check(preamble == 2 && selected?.CodePage == Encoding.BigEndianUnicode.CodePage,
        "UTF-16BE BOM selects codepage 1201");

    selected = null;
    preamble = StringListHelper.GetBufferEncoding([0xFF, 0xFE, 0x00, 0x00], ref selected, latin1);
    Check(preamble == 2 && selected?.CodePage == Encoding.Unicode.CodePage,
        "UTF-16LE BOM is matched before UTF-32LE bytes, matching Delphi RTL order");

    selected = null;
    preamble = StringListHelper.GetBufferEncoding([0x20, 0x00, 0x7F], ref selected, latin1);
    Check(preamble == 0 && ReferenceEquals(selected, latin1),
        "all-ASCII input uses the supplied default encoding without probing UTF-8");

    selected = null;
    preamble = StringListHelper.GetBufferEncoding([0x41, 0xC3, 0xA9], ref selected, latin1);
    Check(preamble == 0 && selected?.CodePage == Encoding.UTF8.CodePage,
        "valid non-ASCII BOM-less UTF-8 selects a no-preamble UTF-8 encoding");
    Check(selected?.GetPreamble().Length == 0,
        "BOM-less UTF-8 detection returns an encoding with no preamble");
    Check(selected?.DecoderFallback is DecoderExceptionFallback,
        "BOM-less detected UTF-8 is strict");

    selected = null;
    preamble = StringListHelper.GetBufferEncoding([0xC3, 0x28], ref selected, latin1);
    Check(preamble == 0 && ReferenceEquals(selected, latin1),
        "syntactically malformed UTF-8 falls back to the supplied default");

    selected = null;
    preamble = StringListHelper.GetBufferEncoding([0xC0, 0xAF], ref selected, latin1);
    Check(preamble == 0 && selected?.CodePage == Encoding.UTF8.CodePage,
        "the legacy UTF-8 probe accepts an overlong form before strict decoding");

    selected = null;
    preamble = StringListHelper.GetBufferEncoding([], ref selected, latin1);
    Check(preamble == 0 && ReferenceEquals(selected, latin1),
        "empty input selects the default encoding");

    Encoding explicitEncoding = Encoding.Unicode;
    selected = explicitEncoding;
    preamble = StringListHelper.GetBufferEncoding([0xFF, 0xFE, 0x41, 0x00], ref selected, latin1);
    Check(preamble == 2 && ReferenceEquals(selected, explicitEncoding),
        "an explicit encoding keeps its identity and strips its matching preamble");

    selected = explicitEncoding;
    preamble = StringListHelper.GetBufferEncoding([0x41, 0x00], ref selected, latin1);
    Check(preamble == 0 && ReferenceEquals(selected, explicitEncoding),
        "an explicit encoding is retained when its preamble is absent");

    Encoding? fallback = null;
    preamble = StringListHelper.GetBufferEncoding([0x41], ref fallback);
    Check(preamble == 0 && fallback is not null &&
          fallback.CodePage == StringListHelper.GetWindowsAnsiFallback().CodePage,
        "the two-argument overload defaults to the Windows ANSI fallback");
}

void CheckUtf8Decoding()
{
    string chinese = "前缀\n第二行";
    var loaded = Load(Encoding.UTF8.GetBytes(chinese));
    Equal(Encoding.UTF8.CodePage, loaded.Selected.CodePage, "BOM-less UTF-8 code page");
    LinesEqual(["前缀", "第二行"], loaded.Lines, "BOM-less UTF-8 content");

    byte[] withBom = Concat(Encoding.UTF8.GetPreamble(), Encoding.UTF8.GetBytes("alpha\r\nbeta"));
    loaded = Load(withBom);
    Equal(Encoding.UTF8.CodePage, loaded.Selected.CodePage, "UTF-8 BOM code page");
    LinesEqual(["alpha", "beta"], loaded.Lines, "UTF-8 BOM is removed before splitting");

    loaded = Load(Encoding.UTF8.GetBytes("plain ASCII"));
    Equal(Encoding.Latin1.CodePage, loaded.Selected.CodePage, "ASCII selects default");
    LinesEqual(["plain ASCII"], loaded.Lines, "ASCII content");

    string emoji = "\U0001F600";
    loaded = Load(Encoding.UTF8.GetBytes(emoji));
    Equal(Encoding.UTF8.CodePage, loaded.Selected.CodePage, "four-byte UTF-8 selection");
    LinesEqual([emoji], loaded.Lines, "four-byte UTF-8 decode");

    var alreadySelected = new List<string> { "stale" };
    loaded = Load([], destination: alreadySelected);
    Equal(0, loaded.Lines.Count, "empty input still clears the destination");
    Equal(0, loaded.Position, "empty input reaches end of stream");

    byte[] shifted = Encoding.UTF8.GetBytes("skip中文\nlast");
    loaded = Load(shifted, start: Encoding.UTF8.GetByteCount("skip"));
    Equal(Encoding.UTF8.CodePage, loaded.Selected.CodePage, "stream remainder UTF-8 selection");
    LinesEqual(["中文", "last"], loaded.Lines, "loading starts at the current stream position");
    Equal(shifted.Length, checked((int)loaded.Position), "stream remainder is fully consumed");

    loaded = Load([0xC3, 0x28]);
    Equal(Encoding.Latin1.CodePage, loaded.Selected.CodePage, "malformed BOM-less UTF-8 fallback");
    LinesEqual(["Ã("], loaded.Lines, "malformed BOM-less UTF-8 uses fallback decoding");

    var stale = new List<string> { "stale" };
    using (var invalidExplicit = new MemoryStream([0x41, 0xC3, 0x28]))
    {
        Throws<DecoderFallbackException>(
            () => StringListHelper.LoadFromStream(invalidExplicit, stale,
                encoding: Encoding.UTF8, defaultEncoding: Encoding.Latin1),
            "explicit UTF-8 rejects malformed bytes");
    }
    LinesEqual(["stale"], stale, "failed explicit UTF-8 decode preserves the destination");

    stale = ["stale"];
    using (var invalidBom = new MemoryStream(Concat(Encoding.UTF8.GetPreamble(), [0xC3, 0x28])))
    {
        Throws<DecoderFallbackException>(
            () => StringListHelper.LoadFromStream(invalidBom, stale, defaultEncoding: Encoding.Latin1),
            "UTF-8 BOM with malformed bytes still decodes strictly");
    }
    LinesEqual(["stale"], stale, "failed BOM UTF-8 decode preserves the destination");

    byte[][] structurallyUtf8ButInvalid =
    [
        [0xC0, 0xAF],
        [0xED, 0xA0, 0x80],
        [0xF4, 0x90, 0x80, 0x80],
        [0xFD, 0xBF, 0xBF, 0xBF, 0xBF, 0xBF]
    ];
    string[] names =
    [
        "overlong UTF-8",
        "UTF-8 encoded surrogate",
        "out-of-range four-byte UTF-8",
        "obsolete six-byte UTF-8"
    ];
    for (int i = 0; i < structurallyUtf8ButInvalid.Length; i++)
    {
        using var stream = new MemoryStream(structurallyUtf8ButInvalid[i]);
        var destination = new List<string> { "keep" };
        Throws<DecoderFallbackException>(
            () => StringListHelper.LoadFromStream(stream, destination, defaultEncoding: Encoding.Latin1),
            names[i] + " passes the legacy probe but fails strict UTF-8 decode");
        LinesEqual(["keep"], destination, names[i] + " preserves destination on failure");
    }
}

void CheckUtf16Decoding()
{
    byte[] le = Encoding.Unicode.GetPreamble();
    byte[] be = Encoding.BigEndianUnicode.GetPreamble();

    var loaded = Load(Concat(le, [0x41, 0x00, 0x0D, 0x00, 0x0A, 0x00, 0x42, 0x00]));
    Equal(Encoding.Unicode.CodePage, loaded.Selected.CodePage, "UTF-16LE selection");
    LinesEqual(["A", "B"], loaded.Lines, "UTF-16LE text splitting");

    loaded = Load(Concat(be, [0x00, 0x41, 0x00, 0x0D, 0x00, 0x0A, 0x00, 0x42]));
    Equal(Encoding.BigEndianUnicode.CodePage, loaded.Selected.CodePage, "UTF-16BE selection");
    LinesEqual(["A", "B"], loaded.Lines, "UTF-16BE text splitting");

    loaded = Load(Concat(le, [0x41, 0x00, 0x42]));
    LinesEqual(["A"], loaded.Lines, "UTF-16LE ignores a trailing partial code unit when another exists");

    loaded = Load(Concat(be, [0x00, 0x41, 0x42]));
    LinesEqual(["A"], loaded.Lines, "UTF-16BE ignores a trailing partial code unit when another exists");

    loaded = Load([0x41, 0x00, 0x42], encoding: Encoding.Unicode);
    LinesEqual(["A"], loaded.Lines, "explicit UTF-16LE ignores an odd trailing byte");

    var stale = new List<string> { "stale" };
    using (var lone = new MemoryStream(Concat(le, [0x41])))
    {
        Throws<DecoderFallbackException>(
            () => StringListHelper.LoadFromStream(lone, stale, defaultEncoding: Encoding.Latin1),
            "a single UTF-16 payload byte raises an encoding error");
    }
    LinesEqual(["stale"], stale, "failed one-byte UTF-16 decode preserves destination");

    loaded = Load(Concat(le, [0x00, 0xD8]));
    LinesEqual(["\uD800"], loaded.Lines, "UTF-16LE preserves an unpaired high surrogate code unit");

    loaded = Load(Concat(le, [0x00, 0xDC]));
    LinesEqual(["\uDC00"], loaded.Lines, "UTF-16LE preserves an unpaired low surrogate code unit");

    loaded = Load(Concat(be, [0xD8, 0x00]));
    LinesEqual(["\uD800"], loaded.Lines, "UTF-16BE preserves an unpaired surrogate code unit");

    loaded = Load(Concat(le, [0x3D, 0xD8, 0x00, 0xDE]));
    LinesEqual(["\U0001F600"], loaded.Lines, "UTF-16 surrogate pairs round-trip");

    loaded = Load(Concat(le, [0x41, 0x00, 0x00, 0x00, 0x42, 0x00]));
    LinesEqual(["A\0B"], loaded.Lines, "UTF-16 embedded NUL is preserved");

    loaded = Load(le);
    LinesEqual([], loaded.Lines, "BOM-only UTF-16 clears destination to an empty list");
}

void CheckWindowsLegacyDecoding()
{
    Check(OperatingSystem.IsWindows(), "this validator requires Windows for Win32 code-page checks");
    Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    var loaded = Load([0x41, 0x80, 0xFF], encoding: Encoding.ASCII);
    Equal(Encoding.ASCII.CodePage, loaded.Selected.CodePage, "explicit ASCII code page");
    LinesEqual(["A\0\u007F"], loaded.Lines, "Delphi ASCII maps high bytes with byte-and-$7F and keeps NUL");

    loaded = Load([0xC3, 0x28], fallback: Encoding.ASCII);
    Equal(Encoding.ASCII.CodePage, loaded.Selected.CodePage, "ASCII default fallback selection");
    LinesEqual(["C("], loaded.Lines, "ASCII fallback follows Win32 CP20127 mapping");

    loaded = Load([0xC3, 0x28], fallback: Encoding.Default);
    Equal(Encoding.UTF8.CodePage, loaded.Selected.CodePage, "managed Encoding.Default fallback selection");
    LinesEqual(["\uFFFD("], loaded.Lines, "managed Encoding.Default retains non-strict replacement decoding");

    Encoding cp936 = Encoding.GetEncoding(936);
    loaded = Load([0x81, 0x00], encoding: cp936);
    LinesEqual(["?\0"], loaded.Lines, "CP936 invalid lead followed by NUL keeps the NUL like Delphi Win32");

    Encoding cp932 = Encoding.GetEncoding(932);
    loaded = Load([0x81, 0x00], encoding: cp932);
    LinesEqual(["・\0"], loaded.Lines, "CP932 invalid lead followed by NUL keeps the NUL like Delphi Win32");

    loaded = Load([0xD6, 0xD0], encoding: cp936);
    LinesEqual(["中"], loaded.Lines, "CP936 valid multibyte decoding");

    Encoding cp1252 = Encoding.GetEncoding(1252);
    loaded = Load([0x80, 0xE9], encoding: cp1252);
    LinesEqual(["€é"], loaded.Lines, "CP1252 valid ANSI decoding");

    Encoding cp28591 = Encoding.GetEncoding(28591);
    loaded = Load([0x00, 0xE9], encoding: cp28591);
    LinesEqual(["\0é"], loaded.Lines, "ISO-8859-1 preserves leading NUL and decodes E9");

    CultureInfo originalCulture = CultureInfo.CurrentCulture;
    try
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        Encoding fallback = StringListHelper.GetWindowsAnsiFallback();
        Equal(checked((int)NativeMethods.GetACP()), fallback.CodePage,
            "Windows fallback uses process ACP rather than thread culture");

        byte[] acpBytes = fallback.GetBytes("ACP\nline");
        using var acpStream = new MemoryStream(acpBytes);
        var acpLines = new List<string>();
        Encoding selected = StringListHelper.LoadFromStream(acpStream, acpLines);
        Equal(fallback.CodePage, selected.CodePage, "default load returns ACP encoding");
        LinesEqual(["ACP", "line"], acpLines, "default load decodes using ACP");
    }
    finally
    {
        CultureInfo.CurrentCulture = originalCulture;
    }
}

void CheckTextParsing()
{
    (string Text, string[] Expected, string Name)[] edgeCases =
    [
        ("", [], "empty text produces no lines"),
        ("\r", [""], "single CR produces one empty line"),
        ("\n", [""], "single LF produces one empty line"),
        ("\r\n", [""], "single CRLF produces one empty line"),
        ("\n\r", ["", ""], "LF then CR produces two empty lines"),
        ("a\r\n\r\n", ["a", ""], "terminal CRLF after an empty line adds no extra row"),
        ("\r\nx", ["", "x"], "leading CRLF produces a leading empty line"),
        ("x\n\ry", ["x", "", "y"], "mixed LF and CR produce an interior empty line"),
        ("a\r\r\nb", ["a", "", "b"], "CR followed by CRLF produces an empty line"),
        ("a\n\n\nb", ["a", "", "", "b"], "consecutive line breaks retain all interior empties"),
        ("a\0b\nc", ["a\0b", "c"], "embedded NUL is not a default line delimiter"),
        ("\0", ["\0"], "NUL-only text is one nonempty line")
    ];

    foreach (var item in edgeCases)
        LinesEqual(item.Expected, Parse(item.Text), item.Name);

    string padded = "  \0\u00A0keep\u2003\t ";
    string quoted = "\"quoted,value\";semi|pipe";
    string longLine = new string('x', 300) + "中文";
    string combined = padded + "\r\n" + quoted + "\n" + longLine + "\r\n";
    var loaded = Load(Encoding.UTF8.GetBytes(combined));
    LinesEqual([padded, quoted, longLine], loaded.Lines,
        "text parsing preserves NUL, Unicode spacing, quotes, delimiters, and long non-ShortString lines");

    var unsorted = Load(Encoding.UTF8.GetBytes("b\r\nA\r\na\r\nA"));
    LinesEqual(["b", "A", "a", "A"], unsorted.Lines,
        "default unsorted TStringList order and duplicates are preserved");
}

void CheckStreamAndFileBoundaries()
{
    byte[] shortReadBytes = Encoding.UTF8.GetBytes("one\r\ntwo\n");
    var oneRead = new ControlledReadStream(shortReadBytes, maxBytesPerRead: 2);
    var shortReadLines = new List<string>();
    Encoding shortReadEncoding = StringListHelper.LoadFromStream(
        oneRead, shortReadLines, defaultEncoding: Encoding.UTF8);
    Equal(Encoding.UTF8.CodePage, shortReadEncoding.CodePage, "short-read encoding");
    Check(oneRead.ReadCalls == 1, "LoadFromStream performs exactly one Read call even on a short read");

    string zeroTail = "on" + new string('\0', shortReadBytes.Length - 2);
    LinesEqual([zeroTail], shortReadLines, "unread tail bytes stay zero-initialized");

    var zeroLength = new ControlledReadStream([], int.MaxValue);
    var emptyDestination = new List<string> { "stale" };
    StringListHelper.LoadFromStream(zeroLength, emptyDestination, defaultEncoding: Encoding.Latin1);
    Check(zeroLength.ReadCalls == 1, "zero-length load still invokes Stream.Read once");
    LinesEqual([], emptyDestination, "zero-length load clears destination");

    var huge = new SyntheticStream((long)int.MaxValue + 1, 0);
    var untouched = new List<string> { "stale" };
    Throws<IOException>(() => StringListHelper.LoadFromStream(huge, untouched, defaultEncoding: Encoding.Latin1),
        "remainder above Int32.MaxValue is rejected");
    Check(huge.ReadCalls == 0, "out-of-range remainder is rejected before Stream.Read");
    LinesEqual(["stale"], untouched, "out-of-range remainder preserves destination");

    var negative = new SyntheticStream(1, 2);
    Throws<IOException>(() => StringListHelper.LoadFromStream(negative, untouched, defaultEncoding: Encoding.Latin1),
        "negative remainder is rejected");
    Check(negative.ReadCalls == 0, "negative remainder is rejected before Stream.Read");

    string path = Path.Combine(Path.GetTempPath(),
        "StringListHelper_wave39_012_" + Guid.NewGuid().ToString("N") + ".txt");
    try
    {
        byte[] validFile = Concat(Encoding.UTF8.GetPreamble(), Encoding.UTF8.GetBytes("file\r\n\0keep"));
        File.WriteAllBytes(path, validFile);
        var fileLines = new List<string> { "stale" };
        StringListHelper.LoadFromFile(path, fileLines, defaultEncoding: Encoding.Latin1);
        LinesEqual(["file", "\0keep"], fileLines, "LoadFromFile decodes and replaces destination");

        using (var reader = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var concurrentReaderLines = new List<string>();
            StringListHelper.LoadFromFile(path, concurrentReaderLines, defaultEncoding: Encoding.Latin1);
            LinesEqual(["file", "\0keep"], concurrentReaderLines,
                "LoadFromFile permits another reader while denying writers");
        }

        using (var writer = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite))
        {
            Throws<IOException>(
                () => StringListHelper.LoadFromFile(path, new List<string>(), defaultEncoding: Encoding.Latin1),
                "LoadFromFile refuses to open while a writer handle exists");
        }

        File.WriteAllBytes(path, Concat(Encoding.UTF8.GetPreamble(), [0xC3, 0x28]));
        var preserved = new List<string> { "old" };
        Throws<DecoderFallbackException>(
            () => StringListHelper.LoadFromFile(path, preserved, defaultEncoding: Encoding.Latin1),
            "LoadFromFile rejects malformed UTF-8 after a BOM");
        LinesEqual(["old"], preserved, "failed LoadFromFile preserves destination");
        File.Delete(path);
        Check(!File.Exists(path), "LoadFromFile closes its file handle after decode failure");
    }
    finally
    {
        if (File.Exists(path)) File.Delete(path);
    }
}

void CheckNullAndRangeBoundaries()
{
    Throws<ArgumentNullException>(
        () => StringListHelper.LoadFromFile(null!, new List<string>()),
        "null file name is rejected");

    Exception emptyName = Capture(
        () => StringListHelper.LoadFromFile(string.Empty, new List<string>()),
        "empty file name throws");
    Check(emptyName.GetType() == typeof(ArgumentException),
        "empty file name throws ArgumentException rather than ArgumentNullException");

    Throws<ArgumentNullException>(
        () => StringListHelper.LoadFromFile("not-opened.txt", null!),
        "null file destination is rejected before opening the file");

    Throws<ArgumentNullException>(
        () => StringListHelper.LoadFromStream(null!, new List<string>()),
        "null stream is rejected");

    using (var readable = new MemoryStream())
    {
        Throws<ArgumentNullException>(
            () => StringListHelper.LoadFromStream(readable, null!),
            "null stream destination is rejected");
    }

    var unreadable = new ControlledReadStream([], int.MaxValue, canRead: false);
    Throws<ArgumentException>(
        () => StringListHelper.LoadFromStream(unreadable, new List<string>()),
        "unreadable stream is rejected");

    var nonSeekable = new ControlledReadStream([], int.MaxValue, canSeek: false);
    Throws<ArgumentException>(
        () => StringListHelper.LoadFromStream(nonSeekable, new List<string>()),
        "non-seekable stream is rejected because Delphi reads Size and Position");
}

void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
    checks++;
}

void Equal<T>(T expected, T actual, string name) where T : notnull
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{name}: expected {expected}; got {actual}");
    checks++;
}

void LinesEqual(IReadOnlyList<string> expected, IReadOnlyList<string> actual, string name)
{
    if (expected.Count != actual.Count || !expected.SequenceEqual(actual, StringComparer.Ordinal))
    {
        throw new InvalidOperationException(
            $"{name}: expected {Describe(expected)}; got {Describe(actual)}");
    }
    checks++;
}

Exception Capture(Action action, string name)
{
    try
    {
        action();
    }
    catch (Exception exception)
    {
        return exception;
    }
    throw new InvalidOperationException($"{name}: expected an exception but none was thrown");
}

void Throws<T>(Action action, string name) where T : Exception
{
    Exception exception = Capture(action, name);
    if (exception is not T)
        throw new InvalidOperationException($"{name}: expected {typeof(T).Name}; got {exception.GetType().Name}");
    checks++;
}

(List<string> Lines, Encoding Selected, long Position) Load(
    byte[] bytes,
    Encoding? encoding = null,
    Encoding? fallback = null,
    int start = 0,
    List<string>? destination = null)
{
    using var stream = new MemoryStream(bytes, writable: false);
    stream.Position = start;
    List<string> lines = destination ?? [];
    Encoding selected = StringListHelper.LoadFromStream(
        stream, lines, encoding, fallback ?? Encoding.Latin1);
    return (lines, selected, stream.Position);
}

List<string> Parse(string text) =>
    Load(Encoding.UTF8.GetBytes(text)).Lines;

static byte[] Concat(byte[] first, byte[] second)
{
    byte[] result = new byte[first.Length + second.Length];
    first.CopyTo(result, 0);
    second.CopyTo(result, first.Length);
    return result;
}

static string Describe(IReadOnlyList<string> lines)
{
    static string Units(string value)
    {
        var builder = new StringBuilder();
        int limit = Math.Min(value.Length, 24);
        for (int i = 0; i < limit; i++)
            builder.Append("U+").Append(((int)value[i]).ToString("X4", CultureInfo.InvariantCulture)).Append(' ');
        if (value.Length > limit) builder.Append("...");
        return builder.ToString().TrimEnd();
    }

    return "[" + string.Join(" | ", lines.Select(Units)) + "]";
}

sealed class ControlledReadStream(byte[] bytes, int maxBytesPerRead, bool canRead = true, bool canSeek = true)
    : Stream
{
    private long _position;

    public int ReadCalls { get; private set; }
    public override bool CanRead => canRead;
    public override bool CanSeek => canSeek;
    public override bool CanWrite => false;
    public override long Length => canSeek ? bytes.Length : throw new NotSupportedException();
    public override long Position
    {
        get => _position;
        set => _position = value;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ReadCalls++;
        if (!canRead) throw new NotSupportedException();
        int available = (int)Math.Max(0, bytes.Length - _position);
        int actual = Math.Min(Math.Min(available, count), maxBytesPerRead);
        Array.Copy(bytes, _position, buffer, offset, actual);
        _position += actual;
        return actual;
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}

sealed class SyntheticStream(long length, long position) : Stream
{
    private long _position = position;

    public int ReadCalls { get; private set; }
    public override bool CanRead => true;
    public override bool CanSeek => true;
    public override bool CanWrite => false;
    public override long Length => length;
    public override long Position
    {
        get => _position;
        set => _position = value;
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        ReadCalls++;
        throw new InvalidOperationException("Read must not be reached after range validation.");
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}

static class NativeMethods
{
    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    public static extern uint GetACP();
}
