using System.Reflection;
using System.Security.Cryptography;

static void Bytes(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException(
            $"FAILED: {message}: expected {Convert.ToHexString(expected)}, got {Convert.ToHexString(actual)}");
}

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException("FAILED: " + message);
}

var m2Type = typeof(GameOfGeeM2.CSharp.M2Engine.DesUtils);
var createRoundKeys = (m2Type.GetMethod("CreateRoundKeys", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new MissingMethodException("DesUtils.CreateRoundKeys")).CreateDelegate<CreateRoundKeysDelegate>();
var transformBlock = (m2Type.GetMethod("TransformDesBlockCore", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new MissingMethodException("DesUtils.TransformDesBlockCore")).CreateDelegate<TransformDesBlockCoreDelegate>();
var transformDefault = (m2Type.GetMethod("TransformDesBlock", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new MissingMethodException("DesUtils.TransformDesBlock")).CreateDelegate<TransformDesBlockDelegate>();

var referenceType = typeof(GameOfGeeM2.CSharp.RunGateNewIocp2.DesUtils);
var referenceCreate = (referenceType.GetMethod("CreateKeyData", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new MissingMethodException("RunGate DesUtils.CreateKeyData")).CreateDelegate<ReferenceCreateKeyDataDelegate>();
var referenceBlock = (referenceType.GetMethod("DesBlock", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new MissingMethodException("RunGate DesUtils.DesBlock")).CreateDelegate<ReferenceDesBlockDelegate>();

const uint standardMask = 0x33333333u;
const uint delphiMask = 0x33333331u;
byte[] fpsPlaintext = Convert.FromHexString("0123456789ABCDEF");
byte[] fpsKey = Convert.FromHexString("133457799BBCDFF1");
Bytes(Convert.FromHexString("85E813540F0AB405"),
    Transform(fpsPlaintext, fpsKey, decrypt: false, standardMask),
    "standard-mask DES FIPS known-answer vector");
Bytes(fpsPlaintext,
    Transform(Convert.FromHexString("85E813540F0AB405"), fpsKey, decrypt: true, standardMask),
    "standard-mask FIPS known-answer decryption");

byte[] rawDelphiKey = Convert.FromHexString("DBF2D6280F0184D6");
byte[] rawDelphiCiphertext = Transform(fpsPlaintext, rawDelphiKey, decrypt: false, delphiMask);
Bytes(Convert.FromHexString("4D981C497F824695"), rawDelphiCiphertext,
    "Delphi 0x33333331 block oracle");
Bytes(Convert.FromHexString("A5D1927A221771B9"),
    Transform(fpsPlaintext, rawDelphiKey, decrypt: false, standardMask),
    "standard 0x33333333 block oracle");
Bytes(fpsPlaintext, Transform(rawDelphiCiphertext, rawDelphiKey, decrypt: true, delphiMask),
    "Delphi 0x33333331 block decryption");

byte[] productionDefault = fpsPlaintext.ToArray();
transformDefault(productionDefault, createRoundKeys(rawDelphiKey), decrypt: false);
Bytes(rawDelphiCiphertext, productionDefault,
    "production TransformDesBlock uses Delphi 0x33333331 mask");

using DES oracle = DES.Create();
oracle.Mode = CipherMode.ECB;
oracle.Padding = PaddingMode.None;
var random = new Random(0x38_007);
for (int sample = 0; sample < 256; sample++)
{
    byte[] key = new byte[8];
    byte[] plaintext = new byte[8];
    random.NextBytes(key);
    random.NextBytes(plaintext);

    oracle.Key = key;
    byte[] bclCiphertext = oracle.EncryptEcb(plaintext, PaddingMode.None);
    Bytes(bclCiphertext, Transform(plaintext, key, decrypt: false, standardMask),
        $"standard-mask BCL encryption sample {sample}");
    Bytes(plaintext, Transform(bclCiphertext, key, decrypt: true, standardMask),
        $"standard-mask BCL decryption sample {sample}");

    uint[] referenceKeys = referenceCreate(key);
    byte[] tableCiphertext = plaintext.ToArray();
    referenceBlock(tableCiphertext, referenceKeys, decrypt: false, delphiMask);
    Bytes(tableCiphertext, Transform(plaintext, key, decrypt: false, delphiMask),
        $"Delphi-mask table implementation encryption sample {sample}");
    Bytes(plaintext, Transform(tableCiphertext, key, decrypt: true, delphiMask),
        $"Delphi-mask table implementation decryption sample {sample}");

    byte[] tableDecrypted = tableCiphertext.ToArray();
    referenceBlock(tableDecrypted, referenceKeys, decrypt: true, delphiMask);
    Bytes(plaintext, tableDecrypted, $"independent table implementation decryption sample {sample}");
}

byte[] zero20 = new byte[20];
byte[] encryptedZero20 = new byte[20];
byte[] decryptedZero20 = new byte[20];
GameOfGeeM2.CSharp.M2Engine.DesUtils.EncryptDesNew(
    zero20, encryptedZero20, encryptedZero20.Length, "KnownAnswerKey");
Bytes(Convert.FromHexString("17F8DF940719FC7E8F8F8F8F8F8F8F8F8F8F8F8F"), encryptedZero20,
    "20-byte zero chain with intended KeyA||KeyB and Delphi block mask");
GameOfGeeM2.CSharp.M2Engine.DesUtils.DecryptDesNew(
    encryptedZero20, decryptedZero20, decryptedZero20.Length, "KnownAnswerKey");
Bytes(zero20, decryptedZero20, "20-byte chain decryption");

byte[] input48 = Convert.FromHexString(
    "000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F202122232425262728292A2B2C2D2E2F");
byte[] encrypted48 = new byte[input48.Length];
byte[] decrypted48 = new byte[input48.Length];
GameOfGeeM2.CSharp.M2Engine.DesUtils.EncryptDesNew(input48, encrypted48, encrypted48.Length, "KnownAnswerKey");
Bytes(Convert.FromHexString(
    "DF7405CDB877025187868584838281809F9E9D9CFD0DECAF8E0CE6BA9B9B9B9BA3A3A3A3BBBBBBBB7DD2E4A95018054F"),
    encrypted48, "two full chain blocks plus tail with Delphi masks");
GameOfGeeM2.CSharp.M2Engine.DesUtils.DecryptDesNew(
    encrypted48, decrypted48, decrypted48.Length, "KnownAnswerKey");
Bytes(input48, decrypted48, "48-byte chain decryption");

byte[] tailPlaintext = new byte[7];
byte[] encryptedTail = new byte[7];
byte[] decryptedTail = new byte[7];
GameOfGeeM2.CSharp.M2Engine.DesUtils.EncryptDesNew(
    tailPlaintext, encryptedTail, encryptedTail.Length, "KnownAnswerKey");
Check(encryptedTail.Length == 7, "tail vector length");
byte[] chainTailReference = Enumerable.Repeat((byte)0x8F, 20).ToArray();
uint[] knownReferenceKeys = referenceCreate(Convert.FromHexString("0F0184D6DBF2D628"));
referenceBlock(chainTailReference.AsSpan(0, 8), knownReferenceKeys, decrypt: false, standardMask);
referenceBlock(chainTailReference.AsSpan(0, 8), knownReferenceKeys, decrypt: false, delphiMask);
Bytes(chainTailReference.AsSpan(0, 7), encryptedTail,
    "tail block uses chain initialization + Delphi mask");
GameOfGeeM2.CSharp.M2Engine.DesUtils.DecryptDesNew(
    encryptedTail, decryptedTail, decryptedTail.Length, "KnownAnswerKey");
Bytes(tailPlaintext, decryptedTail, "tail decryption");

Console.WriteLine(
    "Wave38/007 DES core matched BCL standard vectors and the independent Delphi-mask table oracle.");

byte[] Transform(byte[] input, byte[] key, bool decrypt, uint permutationMask)
{
    ulong[] schedule = createRoundKeys(key);
    byte[] block = input.ToArray();
    transformBlock(block, schedule, decrypt, permutationMask);
    return block;
}

delegate ulong[] CreateRoundKeysDelegate(ReadOnlySpan<byte> key);
delegate void TransformDesBlockCoreDelegate(
    Span<byte> block, ulong[] roundKeys, bool decrypt, uint permutationMask);
delegate void TransformDesBlockDelegate(Span<byte> block, ulong[] roundKeys, bool decrypt);
delegate uint[] ReferenceCreateKeyDataDelegate(ReadOnlySpan<byte> key);
delegate void ReferenceDesBlockDelegate(
    Span<byte> block, ReadOnlySpan<uint> keyData, bool decrypt, uint permutationMask);
