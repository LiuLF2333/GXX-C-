using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "StringListHelper.pas"));
Check(source.Contains("Size := Stream.Size - Stream.Position", StringComparison.Ordinal) &&
      source.Contains("Stream.Read(Buffer, 0, Size)", StringComparison.Ordinal),
    "Delphi reads exactly the remaining stream length with one Read call");
Check(source.Contains("TEncoding.GetBufferEncoding(Buffer, Encoding, DefaultEncoding)", StringComparison.Ordinal) &&
      source.Contains("SetEncoding(Encoding)", StringComparison.Ordinal) &&
      source.Contains("SetTextStr(Encoding.GetString(Buffer, Size, Length(Buffer) - Size))", StringComparison.Ordinal),
    "Delphi selects the buffer encoding, retains it on the list, and parses decoded text");
Check(source.Contains("BeginUpdate", StringComparison.Ordinal) && source.Contains("finally", StringComparison.Ordinal) &&
      source.Contains("EndUpdate", StringComparison.Ordinal),
    "Delphi balances the string-list update notification when loading throws");

string encodingSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "EncodingHelper.pas"));
Check(encodingSource.Contains("IsBufferUTF8(Buffer)", StringComparison.Ordinal) &&
      encodingSource.Contains("TEncoding.NoBomUTF8", StringComparison.Ordinal) &&
      encodingSource.Contains("$F8..$FB", StringComparison.Ordinal) &&
      encodingSource.Contains("$FC..$FD", StringComparison.Ordinal),
    "the Delphi encoding helper recognizes BOM-less legacy UTF-8 byte patterns");
string candidate = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "StringListHelper.candidate.cs"));
Check(candidate.Contains("IsDelphiUtf8(buffer)", StringComparison.Ordinal) &&
      candidate.Contains("FileShare.Read", StringComparison.Ordinal) &&
      candidate.Contains("_ = stream.Read(buffer, 0, buffer.Length)", StringComparison.Ordinal),
    "the C# slice retains encoding detection, read sharing, and single-read behavior");

var utf8Lines = new List<string>();
byte[] utf8 = Encoding.UTF8.GetBytes("ASCII 中文\r\n\nbeta\n第二行\r");
using (var stream = new MemoryStream(utf8))
{
    Encoding selected = StringListHelper.LoadFromStream(stream, utf8Lines, defaultEncoding: Encoding.Latin1);
    Check(selected.CodePage == Encoding.UTF8.CodePage, "BOM-less multibyte UTF-8 selects no-BOM UTF-8");
    Check(utf8Lines.SequenceEqual(["ASCII 中文", "", "beta", "第二行"]),
        "text splitting recognizes CRLF, LF and CR while preserving interior empty rows");
    Check(stream.Position == stream.Length, "the loader consumes the declared remainder from its current position");
}

byte[] prefixedUtf8 = Encoding.UTF8.GetBytes("skipASCII 中文\nlast");
using (var stream = new MemoryStream(prefixedUtf8))
{
    stream.Position = Encoding.UTF8.GetByteCount("skip");
    var rows = new List<string>();
    Encoding selected = StringListHelper.LoadFromStream(stream, rows, defaultEncoding: Encoding.Latin1);
    Check(selected.CodePage == Encoding.UTF8.CodePage && rows.SequenceEqual(["ASCII 中文", "last"]),
        "encoding classification uses bytes from the stream's current position through end-of-stream");
}

var asciiRows = new List<string>();
using (var stream = new MemoryStream(Encoding.ASCII.GetBytes("plain ASCII")))
{
    Encoding selected = StringListHelper.LoadFromStream(stream, asciiRows, defaultEncoding: Encoding.Latin1);
    Check(selected.CodePage == Encoding.Latin1.CodePage && asciiRows.SequenceEqual(["plain ASCII"]),
        "all-ASCII content uses the supplied default encoding");
}

var legacyRows = new List<string>();
using (var stream = new MemoryStream([0x41, 0xC3, 0x28]))
{
    Encoding selected = StringListHelper.LoadFromStream(stream, legacyRows, defaultEncoding: Encoding.Latin1);
    Check(selected.CodePage == Encoding.Latin1.CodePage && legacyRows.SequenceEqual(["AÃ("]),
        "malformed UTF-8 falls back to the supplied legacy encoding");
}

byte[] utf16 = Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("one\ntwo")).ToArray();
var utf16Rows = new List<string>();
using (var stream = new MemoryStream(utf16))
{
    Encoding selected = StringListHelper.LoadFromStream(stream, utf16Rows, defaultEncoding: Encoding.Latin1);
    Check(selected.CodePage == Encoding.Unicode.CodePage && utf16Rows.SequenceEqual(["one", "two"]),
        "a recognized UTF-16LE BOM is skipped and its encoding is selected");
}

string path = Path.Combine(Path.GetTempPath(), "wave34-string-list-" + Guid.NewGuid().ToString("N") + ".txt");
try
{
    File.WriteAllBytes(path, Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("file\nloaded")).ToArray());
    var fileRows = new List<string>();
    StringListHelper.LoadFromFile(path, fileRows, defaultEncoding: Encoding.Latin1);
    Check(fileRows.SequenceEqual(["file", "loaded"]), "LoadFromFile reads and decodes the full file");
}
finally
{
    File.Delete(path);
}

Console.WriteLine("StringListHelper Delphi parity checks passed.");
