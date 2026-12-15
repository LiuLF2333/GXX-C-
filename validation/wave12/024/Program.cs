using System.Text;
using GameOfGeeM2.CSharp.LoginGate;

var host = new FakeGameCenterRuntime();
Misc.SendGameCenterMsg(host, 0x1234, "ABC");

Require(host.TargetHandle == (nint)0x5678, "production call targets the GameCenter handle");
Require(host.WParam == unchecked((int)0x12340004), "LoginGate tLoginGate=4 is LOWORD and identifier is HIWORD");
Require(host.Payload.SequenceEqual(new byte[] { 0x41, 0x42, 0x43, 0x00 }), "production call sends ANSI bytes with a trailing NUL");

Misc.SendGameCenterMsg(host, 0xFFFF, string.Empty);
Require(host.WParam == unchecked((int)0xFFFF0004), "production call preserves the high identifier word");
Require(host.Payload.SequenceEqual(new byte[] { 0x00 }), "empty message sends one NUL byte");

Console.WriteLine("LoginGate Misc.SendGameCenterMsg production checks passed.");

Require(Misc.ReverseIP(0x01020304) == 0x04030201, "ReverseIP swaps each IPv4 address byte");
int digitCount = -1;
Require(Misc.AnsiStrToVal("123x"u8, ref digitCount) == 123 && digitCount == 3,
    "AnsiStrToVal returns the leading number and consumed byte count");
Require(Misc.AnsiStrToVal("x123"u8, ref digitCount) == 0 && digitCount == 0,
    "AnsiStrToVal consumes no bytes when the first byte is not decimal");
Require(Misc.AnsiStrToVal(new byte[] { (byte)'1', (byte)'2', 0, (byte)'3' }, ref digitCount) == 12 && digitCount == 2,
    "AnsiStrToVal stops at the PAnsiChar NUL terminator");
Require(Misc.CheckAccountName("user123") && Misc.CheckAccountName("\u00B0\u00A1") &&
        !Misc.CheckAccountName("\u00B0x") && !Misc.CheckAccountName(string.Empty),
    "CheckAccountName accepts ASCII and valid legacy two-byte pairs only");

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeGameCenterRuntime : ILoginGateGameCenterRuntime
{
    public Encoding LegacyEncoding => Encoding.ASCII;
    public nint GameCenterHandle => (nint)0x5678;
    public nint TargetHandle { get; private set; }
    public int WParam { get; private set; }
    public byte[] Payload { get; private set; } = [];

    public void SendCopyDataMessage(nint targetHandle, int wParam, ReadOnlyMemory<byte> payload)
    {
        TargetHandle = targetHandle;
        WParam = wParam;
        Payload = payload.ToArray();
    }
}
