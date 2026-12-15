using GameCenterConv = GameOfGeeM2.CSharp.GameCenter.ParadoxConv;
using GameCenterEncoding = GameOfGeeM2.CSharp.GameCenter.ParadoxConv.TEncoding;
using RunGateConv = GameOfGeeM2.CSharp.RunGateNewIocp2.ParadoxConv;
using RunGateEncoding = GameOfGeeM2.CSharp.RunGateNewIocp2.TextEncoding;

// These byte vectors and exception fields are transcribed from the matching
// Delphi ParadoxConv.pas source in GameCenter and RunGate-NewIOCP2.  In
// particular, the UTF-8 vectors preserve that source's historical permissive
// prefix-run decoder instead of assuming modern Unicode validation.
CheckBytes("UTF8 ASCII and 2/3/4-byte code points", [0x41, 0xC2, 0x80, 0xE0, 0xA0, 0x80, 0xF0, 0x90, 0x80, 0x80],
    "00000041 00000080 00000800 00010000", GameCenterEncoding.UTF8, GameCenterEncoding.UCS4,
    RunGateEncoding.UTF8, RunGateEncoding.UCS4);
CheckBytes("legacy lone continuation bytes", [0x80, 0xBF], "00000000 0000007E",
    GameCenterEncoding.UTF8, GameCenterEncoding.UCS4, RunGateEncoding.UTF8, RunGateEncoding.UCS4);
CheckBytes("legacy overlong sequence", [0xC0, 0x80], "00000000",
    GameCenterEncoding.UTF8, GameCenterEncoding.UCS4, RunGateEncoding.UTF8, RunGateEncoding.UCS4);
CheckBytes("legacy five-byte UTF-8 range", [0xF8, 0x88, 0x80, 0x80, 0x80], "00200000",
    GameCenterEncoding.UTF8, GameCenterEncoding.UCS4, RunGateEncoding.UTF8, RunGateEncoding.UCS4);
CheckBytes("legacy six-byte UTF-8 range", [0xFC, 0x84, 0x80, 0x80, 0x80, 0x80], "04000000",
    GameCenterEncoding.UTF8, GameCenterEncoding.UCS4, RunGateEncoding.UTF8, RunGateEncoding.UCS4);

CheckBytes("UCS4 to UTF8 source boundary forms", Hex("0000007F 00000080 000007FF 00000800 0000FFFF 00010000"),
    "7FC280DFBFE0A080EFBFBFF0908080", GameCenterEncoding.UCS4, GameCenterEncoding.UTF8,
    RunGateEncoding.UCS4, RunGateEncoding.UTF8);
CheckBytes("empty UCS4 to UTF8", [], "", GameCenterEncoding.UCS4, GameCenterEncoding.UTF8,
    RunGateEncoding.UCS4, RunGateEncoding.UTF8);
CheckBytes("CP1251 Russian letters", [0xF0, 0xE0], "00000440 00000430",
    GameCenterEncoding.CP1251, GameCenterEncoding.UCS4, RunGateEncoding.CP1251, RunGateEncoding.UCS4);
CheckBytes("ISO-8859-5 Russian letters", [0xD0, 0xD1], "00000430 00000431",
    GameCenterEncoding.ISO88595, GameCenterEncoding.UCS4, RunGateEncoding.ISO88595, RunGateEncoding.UCS4);
CheckBytes("CP866 Russian letters", Hex("00000430 00000431"), "A0A1",
    GameCenterEncoding.UCS4, GameCenterEncoding.CP866, RunGateEncoding.UCS4, RunGateEncoding.CP866);
CheckBytes("KOI8-R Russian letters", [0xC1, 0xC2], "00000430 00000431",
    GameCenterEncoding.KOI8R, GameCenterEncoding.UCS4, RunGateEncoding.KOI8R, RunGateEncoding.UCS4);
CheckBytes("CP1251 UCS4 round trip", Hex("00000440 00000430"), "F0E0",
    GameCenterEncoding.UCS4, GameCenterEncoding.CP1251, RunGateEncoding.UCS4, RunGateEncoding.CP1251);

CheckError("malformed UTF8 continuation", [0xC2, 0x41], "Utf8", "UCS4", "",
    GameCenterEncoding.UTF8, GameCenterEncoding.UCS4, RunGateEncoding.UTF8, RunGateEncoding.UCS4);
CheckError("truncated UTF8 sequence", [0xE2, 0x82], "Utf8", "UCS4", "",
    GameCenterEncoding.UTF8, GameCenterEncoding.UCS4, RunGateEncoding.UTF8, RunGateEncoding.UCS4);
CheckError("undefined CP1251 byte", [0x98], "Cp1251", "UCS4", "$98",
    GameCenterEncoding.CP1251, GameCenterEncoding.UCS4, RunGateEncoding.CP1251, RunGateEncoding.UCS4);
CheckError("short UCS4 buffer", [0x00, 0x00, 0x41], "UCS4", "Utf8", "",
    GameCenterEncoding.UCS4, GameCenterEncoding.UTF8, RunGateEncoding.UCS4, RunGateEncoding.UTF8);
CheckError("unrepresentable supplementary scalar", Hex("0001F600"), "UCS4", "Cp1251", "$0001F600",
    GameCenterEncoding.UCS4, GameCenterEncoding.CP1251, RunGateEncoding.UCS4, RunGateEncoding.CP1251);
CheckError("surrogate scalar", Hex("0000D800"), "UCS4", "Cp1251", "$0000D800",
    GameCenterEncoding.UCS4, GameCenterEncoding.CP1251, RunGateEncoding.UCS4, RunGateEncoding.CP1251);
CheckError("out-of-range scalar", Hex("00110000"), "UCS4", "Cp1251", "$00110000",
    GameCenterEncoding.UCS4, GameCenterEncoding.CP1251, RunGateEncoding.UCS4, RunGateEncoding.CP1251);
CheckError("unrepresentable ISO-8859-5 scalar", Hex("000020AC"), "UCS4", "ISO 8859-5", "$000020AC",
    GameCenterEncoding.UCS4, GameCenterEncoding.ISO88595, RunGateEncoding.UCS4, RunGateEncoding.ISO88595);

// The Pascal dispatcher leaves identity conversions and all CP866-source
// conversions unimplemented; both candidate variants must therefore return
// the initial empty result for those pairs, even when input bytes are present.
foreach (var encoding in Enum.GetValues<GameCenterEncoding>())
    CheckBytes($"GameCenter identity dispatch {encoding}", [0x41], "", encoding, encoding,
        (RunGateEncoding)encoding, (RunGateEncoding)encoding);
foreach (var destination in Enum.GetValues<GameCenterEncoding>())
    CheckBytes($"CP866 source dispatch to {destination}", [0xFF], "", GameCenterEncoding.CP866, destination,
        RunGateEncoding.CP866, (RunGateEncoding)destination);

Console.WriteLine("Wave12/011 ParadoxConv source-differential checks passed (both variants).");

static void CheckBytes(string label, byte[] input, string expectedHex,
    GameCenterEncoding gcSource, GameCenterEncoding gcDestination,
    RunGateEncoding rgSource, RunGateEncoding rgDestination)
{
    var expected = Hex(expectedHex);
    var gc = Capture(() => GameCenterConv.Encoding(gcSource, gcDestination, input));
    var rg = Capture(() => RunGateConv.Encoding(rgSource, rgDestination, input));
    Require(!gc.Threw && !rg.Threw, $"{label}: conversion unexpectedly threw");
    Require(gc.Bytes!.SequenceEqual(expected), $"{label}: GameCenter got {Format(gc.Bytes)}, expected {Format(expected)}");
    Require(rg.Bytes!.SequenceEqual(expected), $"{label}: RunGate got {Format(rg.Bytes)}, expected {Format(expected)}");
    Require(gc.Bytes.SequenceEqual(rg.Bytes), $"{label}: candidate variants differ");
}

static void CheckError(string label, byte[] input, string source, string destination, string symbol,
    GameCenterEncoding gcSource, GameCenterEncoding gcDestination,
    RunGateEncoding rgSource, RunGateEncoding rgDestination)
{
    var gc = Capture(() => GameCenterConv.Encoding(gcSource, gcDestination, input));
    var rg = Capture(() => RunGateConv.Encoding(rgSource, rgDestination, input));
    var expectedMessage = $"Can't convert from {source} to {destination} symbol {symbol}";
    CheckException(gc, label + " GameCenter", source, destination, symbol, expectedMessage);
    CheckException(rg, label + " RunGate", source, destination, symbol, expectedMessage);
    Require(gc.Message == rg.Message, $"{label}: candidate exception messages differ");
}

static void CheckException(Outcome outcome, string label, string source, string destination, string symbol, string message)
{
    Require(outcome.Threw, $"{label}: expected conversion error");
    Require(outcome.Source == source && outcome.Destination == destination && outcome.Symbol == symbol,
        $"{label}: got fields ({outcome.Source}, {outcome.Destination}, {outcome.Symbol})");
    Require(outcome.Message == message, $"{label}: got message '{outcome.Message}', expected '{message}'");
}

static Outcome Capture(Func<byte[]> action)
{
    try { return new Outcome(action(), false, null, null, null, null); }
    catch (GameCenterConv.EConvException error)
    {
        return new Outcome(null, true, error.SrcEncoding, error.DstEncoding, error.Symbol, error.Message);
    }
    catch (GameOfGeeM2.CSharp.RunGateNewIocp2.ConvException error)
    {
        return new Outcome(null, true, error.SrcEncoding, error.DstEncoding, error.Symbol, error.Message);
    }
}

static byte[] Hex(string value) => Convert.FromHexString(string.Concat(value.Where(c => !char.IsWhiteSpace(c))));
static string Format(byte[]? value) => value is null ? "<null>" : Convert.ToHexString(value);
static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed record Outcome(byte[]? Bytes, bool Threw, string? Source, string? Destination, string? Symbol, string? Message);
