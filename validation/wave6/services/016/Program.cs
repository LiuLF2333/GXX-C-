using System.Text;
using GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Bytes(byte[] expected, byte[] actual, string message)
{
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: expected {Convert.ToHexString(expected)}, got {Convert.ToHexString(actual)}");
}

var ascii = LoginGateGameCenterMessage.Encode(0x1234, "ABC", Encoding.ASCII);
Check(ascii.WParam == unchecked((int)0x12340004), "MakeLong packs program type in low word and identifier in high word");
Check(ascii.ByteCount == 4, "cbData includes the trailing zero byte");
Bytes([0x41, 0x42, 0x43, 0x00], ascii.Data, "ASCII data and terminator");

var empty = LoginGateGameCenterMessage.Encode(0xFFFF, string.Empty, Encoding.ASCII);
Check(empty.WParam == unchecked((int)0xFFFF0004), "high identifier word preserves signed LongInt bit pattern");
Check(empty.ByteCount == 1, "empty message still allocates one terminator byte");
Bytes([0x00], empty.Data, "empty string terminator");

var multibyte = LoginGateGameCenterMessage.Encode(7, "中A", Encoding.UTF8);
Check(multibyte.ByteCount == 5, "encoded byte length, not UTF-16 character count, determines cbData");
Bytes([0xE4, 0xB8, 0xAD, 0x41, 0x00], multibyte.Data, "caller-specified encoding");

var embeddedNull = LoginGateGameCenterMessage.Encode(9, "A\0B", Encoding.ASCII);
Bytes([0x41, 0x00, 0x42, 0x00], embeddedNull.Data, "embedded NUL is copied and an additional terminator is appended");

bool nullMessage = false;
try { LoginGateGameCenterMessage.Encode(1, null!, Encoding.ASCII); }
catch (ArgumentNullException ex) { nullMessage = ex.ParamName == "message"; }
Check(nullMessage, "null host input is explicit");

Console.WriteLine("LoginGateGameCenterMessage checks passed.");

