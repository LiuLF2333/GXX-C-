using System.Text;
using GameOfGeeM2.CSharp.Client;

Check(MShareUtilities.ActorXYToMapXY(7, -4) == (10, -4), "actor-to-map integer conversion");
Check(MShareUtilities.MapXYToActorXY(10, -4) == (6, -4), "map-to-actor truncating conversion");
Check(MShareUtilities.ActorXYToMapXY(-7, 4).X == -10, "negative conversion truncates toward zero");
Check(MShareUtilities.MapToScreen(4, 10, 1) == 2, "rounds 2.5 to even");
Check(MShareUtilities.MapToScreen(4, 10, 3) == 8, "rounds 7.5 to even");
Check(MShareUtilities.ScreenToMap(10, 4, 1) == 2, "inverse screen scaling rounds to even");
Check(MShareUtilities.TickDiff(100, 145) == 45, "normal DWORD tick difference");
Check(MShareUtilities.TickDiff(uint.MaxValue - 2, 1) == 3, "wraparound keeps Delphi missing-one behavior");
Check(MShareUtilities.MakeCode(123456, false) == 123456 && MShareUtilities.Cutecode(123456, false) == 123456, "disabled obfuscation is identity");
for (int salt = 1; salt <= 8; salt++)
{
    int encoded = MShareUtilities.MakeCode(1234, true, () => salt);
    Check(MShareUtilities.Cutecode(encoded, true) == 1234, $"obfuscation round-trip salt {salt}");
}

var sink = new Sink();
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
MShareUtilities.SendGameCenterMessage(0x1234, "中文A", 0xABCDEF12, Encoding.GetEncoding(936), sink);
Check(sink.Destination == 0xABCDEF12 && sink.DwData == sink.Destination, "WM_COPYDATA handle fields");
Check(sink.WParam == 0x12340000, "MAKEWPARAM placement");
Check(sink.Payload.SequenceEqual(new byte[] { 0xD6, 0xD0, 0xCE, 0xC4, 0x41, 0 }), "ACP payload and trailing NUL");
Console.WriteLine("MShare utility behavior checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
}

sealed class Sink : IGameCenterCopyDataHost
{
    public ulong Destination { get; private set; }
    public ulong DwData { get; private set; }
    public uint WParam { get; private set; }
    public byte[] Payload { get; private set; } = [];
    public void SendCopyData(ulong destinationHandle, uint wParam, ulong dwData, ReadOnlyMemory<byte> ansiPayloadWithTerminator)
    {
        Destination = destinationHandle;
        WParam = wParam;
        DwData = dwData;
        Payload = ansiPayloadWithTerminator.ToArray();
    }
}
