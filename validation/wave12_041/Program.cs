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

static byte[] DeriveDesKey(string value)
{
    var method = typeof(DesUtils).GetMethod(
        "DeriveDesKey", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new MissingMethodException("DesUtils.DeriveDesKey");
    return method.CreateDelegate<DeriveDesKeyDelegate>()(Encoding.ASCII.GetBytes(value));
}

static byte[] EncryptWithExplicitDesKey(ReadOnlySpan<byte> input, ReadOnlySpan<byte> keyBytes)
{
    const int chainBlockSize = 20;
    var (createRoundKeys, transformBlock) = ExplicitDesPrimitive();
    ulong[] roundKeys = createRoundKeys(keyBytes);

    var output = new byte[input.Length];
    Span<byte> chain = stackalloc byte[chainBlockSize];
    chain.Fill(0x8F);
    transformBlock(chain[..8], roundKeys, decrypt: false, 0x33333333u);

    Span<byte> block = stackalloc byte[chainBlockSize];
    int offset = 0;
    while (input.Length - offset >= chainBlockSize)
    {
        input.Slice(offset, chainBlockSize).CopyTo(block);
        for (int i = 0; i < chainBlockSize; i++)
            block[i] ^= chain[i];
        transformBlock(block[..8], roundKeys, decrypt: false, 0x33333331u);
        block.CopyTo(output.AsSpan(offset, chainBlockSize));
        block.CopyTo(chain);
        offset += chainBlockSize;
    }

    int remaining = input.Length - offset;
    if (remaining != 0)
    {
        transformBlock(chain[..8], roundKeys, decrypt: false, 0x33333331u);
        for (int i = 0; i < remaining; i++)
            output[offset + i] = (byte)(input[offset + i] ^ chain[i]);
    }

    return output;
}

static byte[] TransformBlockWithExplicitDesKey(
    ReadOnlySpan<byte> input, ReadOnlySpan<byte> keyBytes, uint permutationMask)
{
    if (input.Length != 8)
        throw new ArgumentException("A raw DES block must be exactly eight bytes.", nameof(input));
    var (createRoundKeys, transformBlock) = ExplicitDesPrimitive();
    byte[] block = input.ToArray();
    transformBlock(block, createRoundKeys(keyBytes), decrypt: false, permutationMask);
    return block;
}

static (CreateRoundKeysDelegate CreateRoundKeys, TransformDesBlockCoreDelegate TransformBlock) ExplicitDesPrimitive()
{
    var createRoundKeysMethod = typeof(DesUtils).GetMethod(
        "CreateRoundKeys", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new MissingMethodException("DesUtils.CreateRoundKeys");
    var transformMethod = typeof(DesUtils).GetMethod(
        "TransformDesBlockCore", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new MissingMethodException("DesUtils.TransformDesBlockCore");
    return (
        createRoundKeysMethod.CreateDelegate<CreateRoundKeysDelegate>(),
        transformMethod.CreateDelegate<TransformDesBlockCoreDelegate>());
}

var input = Convert.FromHexString(
    "000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F202122232425262728292A2B2C2D2E2F");
const string key = "KnownAnswerKey";

var intendedKey = DeriveDesKey(key);
Bytes(Convert.FromHexString("0F0184D6DBF2D628"), intendedKey,
    "intended key layout is KeyA little-endian followed by KeyB little-endian");

var diagnosticStackKey = new byte[8];
intendedKey.AsSpan(4, 4).CopyTo(diagnosticStackKey.AsSpan(0, 4));
intendedKey.AsSpan(0, 4).CopyTo(diagnosticStackKey.AsSpan(4, 4));
Bytes(Convert.FromHexString("DBF2D6280F0184D6"), diagnosticStackKey,
    "tested dcc32 layout reads KeyB little-endian followed by adjacent KeyA little-endian");

var encrypted = new byte[input.Length];
DesUtils.EncryptDesNew(input, encrypted, input.Length, key);
Bytes(Convert.FromHexString(
    "DF7405CDB877025187868584838281809F9E9D9CFD0DECAF8E0CE6BA9B9B9B9BA3A3A3A3BBBBBBBB7DD2E4A95018054F"),
    encrypted, "intended-key ciphertext with 0x33333333 chain init and 0x33333331 data/tail masks");

var decrypted = new byte[input.Length];
DesUtils.DecryptDesNew(encrypted, decrypted, encrypted.Length, key);
Bytes(input, decrypted, "candidate decryption restores the input");

byte[] zeroBlock = new byte[20];
byte[] zeroBlockEncrypted = new byte[20];
DesUtils.EncryptDesNew(zeroBlock, zeroBlockEncrypted, zeroBlock.Length, key);
Bytes(Convert.FromHexString(
    "17F8DF940719FC7E8F8F8F8F8F8F8F8F8F8F8F8F"),
    zeroBlockEncrypted, "20-byte all-zero KnownAnswerKey fixture with both Delphi masks");
byte[] zeroBlockDecrypted = new byte[20];
DesUtils.DecryptDesNew(zeroBlockEncrypted, zeroBlockDecrypted, zeroBlockEncrypted.Length, key);
Bytes(zeroBlock, zeroBlockDecrypted, "20-byte all-zero fixture decrypts back to zero");

byte[] rawPlainBlock = Convert.FromHexString("0123456789ABCDEF");
byte[] delphiMaskBlock = TransformBlockWithExplicitDesKey(rawPlainBlock, diagnosticStackKey, 0x33333331u);
Bytes(Convert.FromHexString("4D981C497F824695"), delphiMaskBlock,
    "raw block with dcc32 key and 0x33333331 mask");
byte[] standardMaskBlock = TransformBlockWithExplicitDesKey(rawPlainBlock, diagnosticStackKey, 0x33333333u);
Bytes(Convert.FromHexString("A5D1927A221771B9"), standardMaskBlock,
    "raw block with dcc32 key and 0x33333333 mask");

byte[] observedDcc32Cipher = EncryptWithExplicitDesKey(input, diagnosticStackKey);
Bytes(Convert.FromHexString(
    "4D809290555952EB87868584838281809F9E9D9CA620982CB540FF219B9B9B9BA3A3A3A3BBBBBBBBDE3DE37729E11DB2"),
    observedDcc32Cipher, "tested dcc32 stack-layout key reproduces the recorded Delphi ciphertext");
Check(observedDcc32Cipher.AsSpan().SequenceEqual(encrypted) == false,
    "the diagnostic stack over-read must not be conflated with the intended key layout");

Console.WriteLine("M2ENGINE_DESUTILS_INTENDED_KEY=" + Convert.ToHexString(intendedKey));
Console.WriteLine("M2ENGINE_DESUTILS_DCC32_OVERREAD_KEY=" + Convert.ToHexString(diagnosticStackKey));
Console.WriteLine("M2ENGINE_DESUTILS_CANDIDATE_ENCRYPT=" + Convert.ToHexString(encrypted));
Console.WriteLine("M2ENGINE_DESUTILS_CANDIDATE_DECRYPT=" + Convert.ToHexString(decrypted));
Console.WriteLine("M2ENGINE_DESUTILS_ZERO20_ENCRYPT=" + Convert.ToHexString(zeroBlockEncrypted));
Console.WriteLine("M2ENGINE_DESUTILS_DCC32_BLOCK_MASK33333331=" + Convert.ToHexString(delphiMaskBlock));
Console.WriteLine("M2ENGINE_DESUTILS_DCC32_BLOCK_MASK33333333=" + Convert.ToHexString(standardMaskBlock));
Console.WriteLine("M2ENGINE_DESUTILS_DCC32_OVERREAD_ENCRYPT=" + Convert.ToHexString(observedDcc32Cipher));
Console.WriteLine("M2ENGINE_DESUTILS_KEY_BOUNDARY=KeyB[0..3]=in-bounds;KeyB[4..7]=adjacent-stack-overread");

delegate byte[] DeriveDesKeyDelegate(ReadOnlySpan<byte> key);
delegate ulong[] CreateRoundKeysDelegate(ReadOnlySpan<byte> key);
delegate void TransformDesBlockCoreDelegate(Span<byte> block, ulong[] roundKeys, bool decrypt, uint permutationMask);
