using System.Security.Cryptography;
using GameOfGeeM2.CSharp.Common;

string root = FindGameRoot();
CheckPascalSource(root);
CheckTransformBehavior();
Console.WriteLine("Wave14 Common/AESUtils strict Release checks passed.");

static string FindGameRoot()
{
    for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "Common", "AESUtils.pas")) &&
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
    string source = File.ReadAllText(Path.Combine(root, "Common", "AESUtils.pas"));
    string init = MethodBody(source, "procedure AESContextInit(");
    string transform = MethodBody(source, "procedure DoAESEncrypt(");
    string encrypt = MethodBody(source, "procedure AESEncrypt(");
    string decrypt = MethodBody(source, "procedure AESDecrypt(");

    Check(init.Contains("FillChar(Context, SizeOf(Context), 0)", StringComparison.Ordinal) &&
          init.Contains("KeySize := KeySizeLen[KeySizeType]", StringComparison.Ordinal) &&
          init.Contains("Context.Rounds := KeySize div 32 + 6", StringComparison.Ordinal) &&
          init.Contains("MinKeyLen := KeySize div 8", StringComparison.Ordinal) &&
          init.Contains("if KeyBufLen < MinKeyLen then", StringComparison.Ordinal) &&
          init.Contains("Move(KeyBuf^, Context.KeyArr, MinKeyLen)", StringComparison.Ordinal),
        "Delphi source zero-initializes the schedule and copies only the available selected-key bytes");

    Check(transform.Contains("FillChar(Block, SizeOf(Block), 0)", StringComparison.Ordinal) &&
          transform.Contains("for I := 1 to Count shr 4 do", StringComparison.Ordinal) &&
          transform.Contains("Offset := 7", StringComparison.Ordinal) &&
          transform.Contains("Inc(Block[Offset])", StringComparison.Ordinal) &&
          transform.Contains("Dec(Offset)", StringComparison.Ordinal) &&
          transform.Contains("XorBlock16(InBuf, OutBuf, Pointer(@Temp))", StringComparison.Ordinal) &&
          transform.Contains("Count := Count and 15", StringComparison.Ordinal) &&
          transform.Contains("XorMemory(OutBuf, InBuf, @Temp, Count)", StringComparison.Ordinal),
        "Delphi source uses a zero counter, increments bytes 7 down to 0 for full blocks, and XORs a partial tail");

    Check(encrypt.Contains("DoAESEncrypt(Context, InBuf, OutBuf, BufLen)", StringComparison.Ordinal) &&
          decrypt.Contains("DoAESEncrypt(Context, InBuf, OutBuf, BufLen)", StringComparison.Ordinal),
        "Delphi encrypt and decrypt APIs dispatch to the same CTR XOR transform");
}

static string MethodBody(string source, string signature)
{
    int start = source.LastIndexOf(signature, StringComparison.Ordinal);
    if (start < 0) throw new InvalidOperationException("FAILED: Delphi method not found: " + signature);
    int end = source.IndexOf("\nend;", start, StringComparison.Ordinal);
    if (end < 0) throw new InvalidOperationException("FAILED: Delphi method end not found: " + signature);
    return source[start..end];
}

static void CheckTransformBehavior()
{
    (TAESKeySizeType Size, int Bytes)[] keySizes =
    [
        (TAESKeySizeType.ks_128bit, 16),
        (TAESKeySizeType.ks_192bit, 24),
        (TAESKeySizeType.ks_256bit, 32),
    ];
    int[] lengths = [0, 1, 15, 16, 17, 31, 32, 47];

    foreach ((TAESKeySizeType keySize, int selectedKeyLength) in keySizes)
    {
        foreach (int availableKeyLength in new[] { 5, selectedKeyLength, selectedKeyLength + 7 })
        {
            byte[] key = Enumerable.Range(0, availableKeyLength + 4)
                .Select(index => (byte)(index * 29 + 7)).ToArray();
            int declaredKeyLength = availableKeyLength;
            foreach (int length in lengths)
            {
                byte[] input = Enumerable.Range(0, length).Select(index => (byte)(index * 17 + 3)).ToArray();
                byte[] expected = ReferenceTransform(key, declaredKeyLength, input, keySize);
                byte[] encrypted = new byte[length];
                AESUtils.AESEncrypt(key, declaredKeyLength, input, encrypted, length, keySize);
                Check(encrypted.SequenceEqual(expected),
                    $"{keySize} encrypt matches source CTR behavior for key length {declaredKeyLength} and data length {length}");

                byte[] decrypted = new byte[length];
                AESUtils.AESDecrypt(key, declaredKeyLength, encrypted, decrypted, length, keySize);
                Check(decrypted.SequenceEqual(input), $"{keySize} decrypt reverses data length {length}");

                byte[] inPlace = input.ToArray();
                AESUtils.AESEncrypt(key, declaredKeyLength, inPlace, inPlace, length, keySize);
                Check(inPlace.SequenceEqual(expected), $"{keySize} supports identical input and output buffers");
            }
        }
    }
}

static byte[] ReferenceTransform(byte[] keyBuffer, int keyBufferLength, byte[] input, TAESKeySizeType keySize)
{
    int selectedKeyLength = keySize switch
    {
        TAESKeySizeType.ks_128bit => 16,
        TAESKeySizeType.ks_192bit => 24,
        TAESKeySizeType.ks_256bit => 32,
        _ => throw new ArgumentOutOfRangeException(nameof(keySize)),
    };

    byte[] key = new byte[selectedKeyLength];
    Array.Copy(keyBuffer, key, Math.Min(keyBufferLength, selectedKeyLength));
    using Aes aes = Aes.Create();
    aes.Mode = CipherMode.ECB;
    aes.Padding = PaddingMode.None;
    aes.Key = key;

    byte[] result = new byte[input.Length];
    byte[] counter = new byte[16];
    byte[] keyStream = new byte[16];
    for (int offset = 0; offset < input.Length;)
    {
        aes.EncryptEcb(counter, keyStream, PaddingMode.None);
        int blockLength = Math.Min(16, input.Length - offset);
        for (int index = 0; index < blockLength; index++)
            result[offset + index] = (byte)(input[offset + index] ^ keyStream[index]);

        offset += blockLength;
        if (blockLength == 16)
            for (int index = 7; index >= 0; index--)
            {
                counter[index]++;
                if (counter[index] != 0) break;
            }
    }
    return result;
}
