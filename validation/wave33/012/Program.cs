using System.Reflection;
using System.Text;
using GameOfGeeM2.CSharp.M2Engine;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Bytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: expected {Convert.ToHexString(expected)}, got {Convert.ToHexString(actual)}");
}

static void Throws<TException>(Action action, string message) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException(message);
}

static int Count(string value, string search)
{
    int count = 0;
    int offset = 0;
    while ((offset = value.IndexOf(search, offset, StringComparison.Ordinal)) >= 0)
    {
        count++;
        offset += search.Length;
    }
    return count;
}

string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "DesUtils.pas"));
Check(source.Contains("Move(KeyA, Key64[0], SizeOf(KeyA));", StringComparison.Ordinal) &&
      source.Contains("Move(KeyB, Key64[4], SizeOf(KeyB));", StringComparison.Ordinal) &&
      Count(source, "DoInit(@KeyB, @KeyData);") == 2,
    "Pascal source keeps the explicit eight-byte key buffer and the four-byte-local address passed to DoInit");
Check(Count(source, "KeyB: LongWord;") == 2 &&
      source.Contains("c := KeyB^[0] or (KeyB^[1] shl 8) or (KeyB^[2] shl 16) or (KeyB^[3] shl 24);", StringComparison.Ordinal) &&
      source.Contains("d := KeyB^[4] or (KeyB^[5] shl 8) or (KeyB^[6] shl 16) or (KeyB^[7] shl 24);", StringComparison.Ordinal),
    "DoInit reads offsets 0..3 inside the four-byte KeyB local and offsets 4..7 across its stack boundary");
Check(Count(source, "and $33333331") == 8 && Count(source, "and $33333333") == 4,
    "Pascal source uses 0x33333331 for data/tail blocks and 0x33333333 for chain initialization");

byte[] input = Convert.FromHexString(
    "000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F202122232425262728292A2B2C2D2E2F");
const string key = "KnownAnswerKey";
var deriveMethod = typeof(DesUtils).GetMethod(
    "DeriveDesKey", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new MissingMethodException("DesUtils.DeriveDesKey");
var deriveDesKey = deriveMethod.CreateDelegate<DeriveDesKeyDelegate>();
byte[] intendedDesKey = deriveDesKey(Encoding.ASCII.GetBytes(key));
Bytes(Convert.FromHexString("0F0184D6DBF2D628"), intendedDesKey,
    "C# intended key layout is KeyA little-endian followed by KeyB little-endian");
byte[] diagnosticStackLayoutKey = [.. intendedDesKey[4..], .. intendedDesKey[..4]];
Bytes(Convert.FromHexString("DBF2D6280F0184D6"), diagnosticStackLayoutKey,
    "tested dcc32 stack layout supplies KeyB little-endian followed by adjacent KeyA little-endian");

byte[] encrypted = new byte[input.Length];
DesUtils.EncryptDesNew(input, encrypted, input.Length, key);
Bytes(Convert.FromHexString(
    "DF7405CDB877025187868584838281809F9E9D9CFD0DECAF8E0CE6BA9B9B9B9BA3A3A3A3BBBBBBBB7DD2E4A95018054F"),
    encrypted, "intended KeyA_LE||KeyB_LE ciphertext with 0x33333333 init and 0x33333331 data/tail masks");

byte[] decrypted = new byte[input.Length];
DesUtils.DecryptDesNew(encrypted, decrypted, encrypted.Length, key);
Bytes(input, decrypted, "candidate decrypt restores the two-block-plus-tail payload");

byte[] zeroBlock = new byte[20];
byte[] zeroBlockEncrypted = new byte[20];
DesUtils.EncryptDesNew(zeroBlock, zeroBlockEncrypted, zeroBlock.Length, key);
Bytes(Convert.FromHexString(
    "17F8DF940719FC7E8F8F8F8F8F8F8F8F8F8F8F8F"),
    zeroBlockEncrypted, "20-byte all-zero KnownAnswerKey ciphertext with both Delphi masks");
byte[] zeroBlockDecrypted = new byte[20];
DesUtils.DecryptDesNew(zeroBlockEncrypted, zeroBlockDecrypted, zeroBlockEncrypted.Length, key);
Bytes(zeroBlock, zeroBlockDecrypted, "20-byte all-zero KnownAnswerKey ciphertext decrypts back to zero");

int[] payloadLengths = [0, 1, 7, 8, 19, 20, 21, 39, 40, 41];
int[] keyLengths = [0, 1, 7, 8, 11, 12, 13, 23, 24, 25];
foreach (int keyLength in keyLengths)
{
    byte[] keyBytes = Enumerable.Range(0, keyLength).Select(i => (byte)(i * 29 + 7)).ToArray();
    foreach (int length in payloadLengths)
    {
        byte[] plain = Enumerable.Range(0, length).Select(i => (byte)(i * 31 + keyLength)).ToArray();
        byte[] cipher = Enumerable.Repeat((byte)0xA5, length + 3).ToArray();
        DesUtils.EncryptDesNew(plain, cipher, length, keyBytes);
        Check(cipher.Skip(length).All(value => value == 0xA5), $"encrypt leaves output beyond size untouched for key={keyLength}, size={length}");
        byte[] restored = Enumerable.Repeat((byte)0x5A, length + 3).ToArray();
        DesUtils.DecryptDesNew(cipher, restored, length, keyBytes);
        Bytes(plain, restored.AsSpan(0, length), $"round trip key={keyLength}, size={length}");
        Check(restored.Skip(length).All(value => value == 0x5A), $"decrypt leaves output beyond size untouched for key={keyLength}, size={length}");

        byte[] inPlace = plain.ToArray();
        DesUtils.EncryptDesNew(inPlace, inPlace, length, keyBytes);
        DesUtils.DecryptDesNew(inPlace, inPlace, length, keyBytes);
        Bytes(plain, inPlace, $"in-place round trip key={keyLength}, size={length}");
    }
}

byte[] asciiKey = "ASCII-key"u8.ToArray();
byte[] viaBytes = new byte[input.Length];
byte[] viaString = new byte[input.Length];
DesUtils.EncryptDesNew(input, viaBytes, input.Length, asciiKey);
DesUtils.EncryptDesNew(input, viaString, input.Length, "ASCII-key");
Bytes(viaBytes, viaString, "ASCII string-key overload matches byte-key overload");

Throws<ArgumentOutOfRangeException>(() => DesUtils.EncryptDesNew(input, new byte[input.Length], -1, key),
    "negative size is rejected");
Throws<ArgumentException>(() => DesUtils.EncryptDesNew(input.AsSpan(0, 1), new byte[2], 2, key),
    "short input is rejected");
Throws<ArgumentException>(() => DesUtils.DecryptDesNew(input, new byte[1], 2, key),
    "short output is rejected");

Console.WriteLine("M2Engine DesUtils deterministic-format and boundary checks passed.");

delegate byte[] DeriveDesKeyDelegate(ReadOnlySpan<byte> key);
