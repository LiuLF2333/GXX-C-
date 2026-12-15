using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DelphiHUtil32.pas"));
Check(source.Contains("function Str_ToInt(Str: string; Def: LongInt): LongInt", StringComparison.Ordinal) &&
      source.Contains("Result := StrToInt64(Str)", StringComparison.Ordinal), "integer conversion behavior is traceable to Delphi source");
Check(source.Contains("if not TryStrToInt(tNode, Node[0]) then", StringComparison.Ordinal), "IP address components use Delphi TryStrToInt");

Equal(0x2A, HUtil32.HexToInt("2A"), "hex digit conversion");
Equal(0x20, HUtil32.HexToInt("2Z"), "invalid hex digit contributes zero");
Equal(unchecked((int)0x80000000), HUtil32.HexToInt("80000000"), "hex accumulation wraps as 32-bit integer");
Equal(unchecked((int)0x80000000), HUtil32.Str_ToInt("2147483648", -1), "Int64 to LongInt assignment wraps when range checking is off");
Equal(-1, HUtil32.Str_ToInt("9223372036854775808", -1), "Int64 parse overflow returns default");
Equal(-1, HUtil32.Str_ToInt(" 12", -1), "leading whitespace fails first-character gate");
Check(HUtil32.CompareBuffer(new byte[] { 1 }, new byte[] { 2 }, -1), "negative buffer length has an empty Delphi loop");
Check(HUtil32.CompareBuffer(new byte[] { 1 }, new byte[] { 2 }, 0), "zero buffer length has an empty Delphi loop");

Check(HUtil32.IsIPaddr("192.168.1.10"), "decimal address accepted");
Check(HUtil32.IsIPaddr("$C0.$A8.1.$0A"), "Delphi dollar-prefixed hex octets accepted");
Check(HUtil32.IsIPaddr("001.002.003.004"), "leading zero decimal octets accepted");
Check(!HUtil32.IsIPaddr("256.1.1.1") && !HUtil32.IsIPaddr("1.2.3") &&
      !HUtil32.IsIPaddr("0xC0.168.1.10"), "invalid address forms rejected");

Equal("two", HUtil32.GetValidStr3("||one|two", out string first, '|'), "tokenizer skips leading delimiters");
Equal("one", first, "tokenizer first token");
Equal(string.Empty, HUtil32.GetValidStr3("|||", out string delimitersOnly, '|'), "all delimiters yield empty remainder");
Equal("|||", delimitersOnly, "multi-delimiter tokenizer preserves all-delimiter destination");
Equal(string.Empty, HUtil32.GetValidStr3_Ex("|||", out string delimitersOnlyEx, '|'), "single-delimiter tokenizer all-delimiter remainder");
Equal(string.Empty, delimitersOnlyEx, "single-delimiter tokenizer all-delimiter destination");
byte[] byteDelimiters = "|||"u8.ToArray();
Equal(0, HUtil32.GetValidStr3(byteDelimiters, out byte[] byteOnly, (byte)'|').Length, "ANSI tokenizer all-delimiter remainder");
Check(byteOnly.SequenceEqual(byteDelimiters), "ANSI multi-delimiter tokenizer preserves all-delimiter destination");

string spaces = "   ";
Equal(0, HUtil32.KillFirstSpace(ref spaces), "all-space leading trim returns initialized count");
Equal("   ", spaces, "all-space leading trim leaves source untouched");
string padded = "  value ";
Equal(2, HUtil32.KillFirstSpace(ref padded), "leading spaces are counted");
Equal("value ", padded, "leading trim stops at first non-space");
Equal(" x", HUtil32.GetFirstWord("word x", out string word, out int front), "word remainder includes separator");
Equal("word", word, "first word extracted");
Equal(0, front, "no leading spaces counted");
Check(HUtil32.IsNumber("-") && HUtil32.IsStringNumber(string.Empty), "legacy empty digit loop semantics");
DateTime beforeTime = DateTime.Now;
DateTime parsedEmptyTime = HUtil32.Str_ToTime(" ");
DateTime afterTime = DateTime.Now;
Check(parsedEmptyTime >= beforeTime.AddSeconds(-1) && parsedEmptyTime <= afterTime.AddSeconds(1), "empty time defaults to the current time");

Console.WriteLine("HUtil32 numeric, IP, tokenizer, and spacing checks passed.");
