using System.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using GameOfGeeM2.CSharp.M2Engine;

static void Equal<T>(T expected, T actual, string name)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{name}: expected {expected}; got {actual}");
}

static void Lines(byte[] bytes, string[] expected, string name, Encoding? encoding = null, Encoding? fallback = null)
{
    using var stream = new MemoryStream(bytes);
    var list = new List<string>();
    Encoding actual = StringListHelper.LoadFromStream(stream, list, encoding, fallback ?? Encoding.Latin1);
    if (!list.SequenceEqual(expected))
        throw new InvalidOperationException($"{name}: [{string.Join("|", list)}]");
    Equal(bytes.Length, checked((int)stream.Position), name + " stream position");
    Console.WriteLine($"PASS {name}: {actual.WebName}");
}

Lines(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("alpha\r\nbeta\nγ\r" )).ToArray(),
    ["alpha", "beta", "γ"], "utf8 BOM and mixed newlines");
Lines(Encoding.Unicode.GetPreamble().Concat(Encoding.Unicode.GetBytes("一行\r\n二行" )).ToArray(),
    ["一行", "二行"], "utf16le BOM");
Lines(Encoding.UTF8.GetBytes("ASCII 中文\n第二行"), ["ASCII 中文", "第二行"], "no BOM UTF8");
Lines(Encoding.ASCII.GetBytes("a\r\nb\r\nc"), ["a", "b", "c"], "ASCII fallback");
Lines(Encoding.Latin1.GetBytes("é\nÿ"), ["é", "ÿ"], "invalid UTF8 ANSI fallback");
Lines(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("x\ny" )).ToArray(),
    ["x", "y"], "explicit UTF8 encoding detects its own BOM", Encoding.UTF8);
Lines(Array.Empty<byte>(), [], "empty input");
Lines(Encoding.UTF8.GetBytes("first\n\nthird\n"), ["first", "", "third"], "empty middle line and terminal delimiter");

if (OperatingSystem.IsWindows())
{
    CultureInfo originalCulture = CultureInfo.CurrentCulture;
    try
    {
        // Thread culture can differ from the process ACP. Delphi's default
        // ANSI encoding follows GetACP, so verify both lookup and real decoding.
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        int processAcp = checked((int)GetACP());
        Encoding actualFallback = StringListHelper.GetWindowsAnsiFallback();
        Equal(processAcp, actualFallback.CodePage, "Windows ACP fallback code page");
        using var acpStream = new MemoryStream(actualFallback.GetBytes("中文"));
        var acpLines = new List<string>();
        Encoding selected = StringListHelper.LoadFromStream(acpStream, acpLines);
        Equal(processAcp, selected.CodePage, "default load selected ACP");
        if (!acpLines.SequenceEqual(new[] { "中文" }))
            throw new InvalidOperationException("default ACP decoding mismatch");
        Console.WriteLine($"PASS Windows ACP fallback: {processAcp} with en-US thread culture");
    }
    finally
    {
        CultureInfo.CurrentCulture = originalCulture;
    }
}

// LoadFromFile starts at byte zero and the helper reads the whole file. Use UTF8 BOM.
string path = Path.Combine(Path.GetTempPath(), "StringListHelper_" + Guid.NewGuid().ToString("N") + ".txt");
try
{
    File.WriteAllBytes(path, Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("file\nread")).ToArray());
    var fileLines = new List<string>();
    StringListHelper.LoadFromFile(path, fileLines, defaultEncoding: Encoding.Latin1);
    if (!fileLines.SequenceEqual(new[] { "file", "read" }))
        throw new InvalidOperationException("LoadFromFile content mismatch");
    Console.WriteLine("PASS LoadFromFile");
}
finally
{
    File.Delete(path);
}

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();
