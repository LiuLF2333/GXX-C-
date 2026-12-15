using GameOfGeeM2.CSharp.Common;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static string Hex(ReadOnlySpan<byte> bytes) => Convert.ToHexString(bytes);

// NIST SHA-1 vectors exercise padding around the 56-byte boundary and full blocks.
var vectors = new (int Length, string Digest)[]
{
    (0, "DA39A3EE5E6B4B0D3255BFEF95601890AFD80709"),
    (3, "7E240DE74FB1ED08FA08D38063F6A6A91462A815"),
    (55, "C1C8BBDC22796E28C0E15163D20899B65621D65A"),
    (56, "C2DB330F6083854C99D4B5BFB6E8F29F201BE699"),
    (63, "03F09F5B158A7A8CDAD920BDDC29B81C18A551F5"),
    (64, "0098BA824B5C16427BD7A1122A5A442A25EC644D"),
    (65, "11655326C708D70319BE2610E8A57D9A5B959D3B")
};

foreach ((int length, string digest) in vectors)
{
    byte[] input = Enumerable.Repeat((byte)'a', length).ToArray();
    Check(Hex(HashUnit.HashBytes(input)) == digest, $"raw SHA-1 vector length {length}");
}

// HashUnit.Hash(string) takes the first Length(string) bytes of Delphi UTF-16LE storage.
Check(Hex(HashUnit.Hash(string.Empty)) == "DA39A3EE5E6B4B0D3255BFEF95601890AFD80709", "empty Delphi string");
Check(Hex(HashUnit.Hash("abc")) == "4A3DEC2D1F8245280855C42DB0EE4239F917FDB8", "UTF-16 storage prefix for abc");

byte[] target = Enumerable.Repeat((byte)0xCC, 24).ToArray();
HashUnit.Hash("abc", target);
Check(Hex(target.AsSpan(20)) == "CCCCCCCC", "digest buffer tail preserved");
Check(Hex(target.AsSpan(0, 20)) == Hex(HashUnit.Hash("abc")), "digest buffer overload");

bool shortBufferRejected = false;
try { HashUnit.Hash("x", new byte[19]); }
catch (ArgumentException) { shortBufferRejected = true; }
Check(shortBufferRejected, "short digest buffer rejected");

Console.WriteLine("wave2_024 checks passed");
