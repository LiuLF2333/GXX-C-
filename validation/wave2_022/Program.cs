using System.Text;
using GameOfGeeM2.CSharp.Common;

AssertHex("d41d8cd98f00b204e9800998ecf8427e", MD5Util.MD5String("", Encoding.ASCII));
AssertHex("0cc175b9c0f1b6a831c399e269772661", MD5Util.MD5String("a", Encoding.ASCII));
AssertHex("900150983cd24fb0d6963f7d28e17f72", MD5Util.MD5String("abc", Encoding.ASCII));
AssertHex("f96b697d7cb7938d525a2f31aaf161d0", MD5Util.MD5String("message digest", Encoding.ASCII));
AssertHex("c3fcd3d76192e4007dfb496cca67e13b", MD5Util.MD5String("abcdefghijklmnopqrstuvwxyz", Encoding.ASCII));
AssertHex("014842d480b571495a4a0363793f7367", MD5Util.MD5Memory(Encoding.ASCII.GetBytes(new string('a', 64))));

// Unicode Delphi MD5String passes UTF-16 PChar bytes but uses character Length as
// the byte count. Null and empty strings both therefore hash zero bytes.
AssertHex("d41d8cd98f00b204e9800998ecf8427e", MD5Util.MD5String(null));
AssertHex("d41d8cd98f00b204e9800998ecf8427e", MD5Util.MD5File(null));
string unicodeText = "传奇密码";
byte[] unicodePrefix = Encoding.Unicode.GetBytes(unicodeText)[..unicodeText.Length];
AssertHex(Convert.ToHexStringLower(System.Security.Cryptography.MD5.HashData(unicodePrefix)), MD5Util.MD5String(unicodeText));

Encoding gbk = MD5Util.GetAnsiEncoding(936);
byte[] chinese = gbk.GetBytes("传奇密码");
AssertHex(Convert.ToHexStringLower(System.Security.Cryptography.MD5.HashData(chinese)), MD5Util.MD5String("传奇密码", gbk));
if (MD5Util.MD5Print(MD5Util.MD5String("abc", Encoding.ASCII)) != "900150983cd24fb0d6963f7d28e17f72") throw new Exception("MD5Print");
if (MD5Util.RivestStr("abc", Encoding.ASCII) != "900150983CD24FB0D6963F7D28E17F72") throw new Exception("RivestStr casing");
byte[] parsed = [];
if (!MD5Util.StrToMD5Digest("900150983CD24FB0D6963F7D28E17F72", ref parsed) || parsed.Length != 16) throw new Exception("digest parse");
byte[] untouched = [1, 2, 3];
if (MD5Util.StrToMD5Digest("bad", ref untouched) || !untouched.SequenceEqual(new byte[] { 1, 2, 3 })) throw new Exception("parse failure mutated destination");
if (!MD5Util.MD5Match(MD5Util.MD5String("abc", Encoding.ASCII), MD5Util.MD5String("abc", Encoding.ASCII))) throw new Exception("digest match");
if (MD5Util.MD5Match(new byte[15], new byte[15])) throw new Exception("digest size validation");
Console.WriteLine("MD5 fixed-vector checks passed.");

static void AssertHex(string expected, byte[] actual)
{
    string got = Convert.ToHexStringLower(actual);
    if (got != expected) throw new Exception($"MD5 mismatch: expected {expected}, got {got}");
}
