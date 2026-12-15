using System.Text;
using GameOfGeeM2.CSharp.Common;

string root = FindGameRoot();
CheckPascalSource(root);
CheckByteBehavior();
CheckStringBehavior();
Console.WriteLine("Wave14 Common/Base64 strict Release checks passed.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "Common", "Base64.pas")) &&
            Directory.Exists(Path.Combine(directory.FullName, "CSharpPort", "staged")))
            return directory.FullName;

    throw new DirectoryNotFoundException("Could not locate GameOfGeeM2 source root.");
}

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static void CheckPascalSource(string root)
{
    string source = File.ReadAllText(Path.Combine(root, "Common", "Base64.pas"));
    Check(source.Contains("B64: array[0..63] of byte= (65,66,67,68,69,70,71,72,73,74,75,76,77,78,79,80,", StringComparison.Ordinal) &&
          source.Contains("54,55,56,57,43,47)", StringComparison.Ordinal),
        "Pascal alphabet is A-Z, a-z, 0-9, plus and slash");
    Check(source.Contains("byte('=')", StringComparison.Ordinal), "Pascal encoder uses equals padding");
    Check(source.Contains("for i:= 1 to (Size div 4) do", StringComparison.Ordinal),
        "Pascal decoder consumes complete quartets only");
    int decodeCase = source.IndexOf("case Input^[iptr] of", StringComparison.Ordinal);
    int decodeCaseEnd = source.IndexOf("Inc(iptr)", decodeCase, StringComparison.Ordinal);
    string decodeCaseSource = decodeCase >= 0 && decodeCaseEnd >= 0 ? source[decodeCase..decodeCaseEnd] : string.Empty;
    Check(decodeCaseSource.Contains("61     : Temp[j]:= $FF;", StringComparison.Ordinal) &&
          !decodeCaseSource.Contains("else", StringComparison.Ordinal),
        "Pascal decoder maps padding and has no invalid-character default branch");
    Check(source.Contains("function Base64EncodeStr(const Value: AnsiString)", StringComparison.Ordinal) &&
          source.Contains("function Base64DecodeStr(const Value: AnsiString)", StringComparison.Ordinal),
        "Pascal string wrappers accept AnsiString values, including empty values");
}

static void CheckByteBehavior()
{
    Equal("", Encoding.ASCII.GetString(Base64.Encode([])), "empty encode");
    Equal("Zg==", Encoding.ASCII.GetString(Base64.Encode("f"u8)), "one-byte padding");
    Equal("Zm8=", Encoding.ASCII.GetString(Base64.Encode("fo"u8)), "two-byte padding");
    Equal("Zm9v", Encoding.ASCII.GetString(Base64.Encode("foo"u8)), "unpadded full group");
    Bytes("f"u8, Base64.Decode("Zg=="u8), "single-byte decode");
    Bytes("fo"u8, Base64.Decode("Zm8="u8), "two-byte decode");
    Bytes("foo"u8, Base64.Decode("Zm9v"u8), "full decode");
    Bytes("f"u8, Base64.Decode("Zg==x"u8), "incomplete trailing byte ignored");
    Bytes([], Base64.Decode("Zg="u8), "incomplete quartet ignored");

    // The Pascal case statement has no default. Initially invalid slots retain
    // zero; in later quartets they retain the prior quartet's corresponding slot.
    Bytes([0, 0, 0], Base64.Decode("!!!!"u8), "invalid bytes in first quartet retain initial slots");
    Bytes([0x66, 0x66], Base64.Decode("Zg==!!!!"u8), "invalid bytes retain previous quartet slots");
    Bytes([0x64, 0x08], Base64.Decode("Z\ng=="u8), "whitespace is not skipped inside quartets");
}

static void CheckStringBehavior()
{
    Equal("", Base64.Base64EncodeStr(null), "null AnsiString encode is empty");
    Equal("", Base64.Base64DecodeStr(null), "null AnsiString decode is empty");
    Equal("Zg==", Base64.Base64EncodeStr("f"), "AnsiString encode");
    Equal("f", Base64.Base64DecodeStr("Zg=="), "AnsiString decode");
    Equal("", Base64.Base64DecodeStr("Zg="), "incomplete encoded AnsiString");
    Span<byte> output = stackalloc byte[1];
    output[0] = 0xA5;
    Check(Base64.Base64DecryBuffer((string?)null, output, 0) == 0 && output[0] == 0xA5,
        "null Base64DecryBuffer source acts as empty and writes nothing");
}

static void Equal(string expected, string actual, string message)
{
    if (!StringComparer.Ordinal.Equals(expected, actual))
        throw new InvalidOperationException($"FAILED: {message}: expected '{expected}', got '{actual}'");
}

static void Bytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"FAILED: {message}: expected {Convert.ToHexString(expected)}, got {Convert.ToHexString(actual)}");
}
