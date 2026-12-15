using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void CheckHex(string name, string expectedHex, byte[] actual)
{
    var actualHex = Convert.ToHexString(actual);
    if (!string.Equals(actualHex, expectedHex, StringComparison.Ordinal))
        throw new Exception($"{name}: expected {expectedHex}, got {actualHex}");
}

var input = Convert.FromHexString(
    "000102030405060708090A0B0C0D0E0F101112131415161718191A1B1C1D1E1F2021222324252627");
var new2Cipher = input;
var new2Plain = new byte[new2Cipher.Length];
DesNew2.DecryptDesNew2(new2Cipher, new2Plain, "KnownAnswerKey");
CheckHex("DesNew2 decrypt",
    "9830BB8AB165F5B787868584838281809F9E9D9C8071EB371C52A794141414142C2C2C2C34343434",
    new2Plain);

var cipher = new byte[input.Length];
DesUtils.EncryptDesNew(input, cipher, "K");
CheckHex("DesUtils encrypt",
    "3C3C8B9EFF5533FA87868584838281809F9E9D9CA6E5740E374A741F9B9B9B9BA3A3A3A3BBBBBBBB",
    cipher);

var plain = new byte[input.Length];
DesUtils.DecryptDesNew(input, plain, "K");
CheckHex("DesUtils decrypt",
    "5625F461B782BA8187868584838281809F9E9D9CEB20CAC6DE321D58141414142C2C2C2C34343434",
    plain);

Console.WriteLine("RunGate DES known-answer validation passed");
