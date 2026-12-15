using GameOfGeeM2.CSharp.M2Engine;

var input = Convert.FromHexString(
    "000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F202122232425262728292A2B2C2D2E2F");
const string key = "KnownAnswerKey";

var encrypted = new byte[input.Length];
DesUtils.EncryptDesNew(input, encrypted, input.Length, key);

var decrypted = new byte[input.Length];
DesUtils.DecryptDesNew(encrypted, decrypted, encrypted.Length, key);

Console.WriteLine("M2ENGINE_DESUTILS_CANDIDATE_ENCRYPT=" + Convert.ToHexString(encrypted));
Console.WriteLine("M2ENGINE_DESUTILS_CANDIDATE_DECRYPT=" + Convert.ToHexString(decrypted));
