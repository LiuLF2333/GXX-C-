using System.Text;
using GameOfGeeM2.CSharp.Common;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void EqualBytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: expected {Convert.ToHexString(expected)}, got {Convert.ToHexString(actual)}");
}

static void EqualString(string expected, string actual, string message)
{
    if (!StringComparer.Ordinal.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected '{expected}', got '{actual}'");
}

byte[] key = Encoding.ASCII.GetBytes(EncryptUnitLf.DefaultNewEncryptionKey.ToString());
EqualBytes(Encoding.ASCII.GetBytes("3230393649"), key, "default unsigned LongWord key representation");

for (int length = 0; length <= 84; length++)
{
    byte[] plain = Enumerable.Range(0, length).Select(i => unchecked((byte)((i * 73) + 0x31))).ToArray();
    byte[] cipher = EncryptUnitLf.EncryBufferA_LF(plain);
    EqualBytes(UnitDes.EncryptDes(plain, key), cipher, $"raw encryption vs Common.UnitDes len={length}");
    EqualBytes(plain, EncryptUnitLf.DecryBufferA_LF(cipher), $"raw decrypt roundtrip len={length}");

    byte[] output = new byte[length];
    EncryptUnitLf.EncryBufferA_LF(plain, output);
    EqualBytes(cipher, output, $"caller-buffer encrypt len={length}");
    byte[] restored = new byte[length];
    EncryptUnitLf.DecryBufferA_LF(cipher, restored, length);
    EqualBytes(plain, restored, $"caller-buffer decrypt len={length}");
}

byte[] vector = Encoding.ASCII.GetBytes("RunGate LF wrapper vector: 20 byte chaining");
byte[] directCipher = UnitDes.EncryptDes(vector, key);
EqualBytes(directCipher, EncryptUnitLf.EncryBufferA_LF(vector), "raw A buffer encryption");
EqualBytes(vector, EncryptUnitLf.DecryBufferA_LF(directCipher), "raw A buffer roundtrip");

// UnicodeString-to-AnsiString conversion of a buffer filled through PChar is
// code-page dependent and may be lossy. ACP/PChar vectors live in wave2_013.
EqualString(string.Empty, EncryptUnitLf.EncryString_LF(string.Empty), "empty string encryption");
EqualString(string.Empty, EncryptUnitLf.DecryString_LF(string.Empty), "empty string decryption");

bool rejectedShortWrappedBuffer = false;
try
{
    EncryptUnitLf.DecryBuffer_LF("AAAA", new byte[vector.Length - 1], vector.Length);
}
catch (ArgumentException)
{
    rejectedShortWrappedBuffer = true;
}
Check(rejectedShortWrappedBuffer, "wrapped decode must reject a short destination");

Console.WriteLine("EncryptUnit_LF raw cipher vectors passed.");
