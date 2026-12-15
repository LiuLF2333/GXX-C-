using System.Text;
using GameOfGeeM2.CSharp.RunGateNewIocp2;

static void Check(bool value, string message)
{
    if (!value) throw new InvalidOperationException(message);
}

string gateShare = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GateShare.pas"));
string gmain = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GMain.pas"));
Check(gateShare.Contains("nParam := MakeLong(Word(tRunGate), wIdent)", StringComparison.Ordinal), "Delphi GateShare packs tRunGate into low word");
Check(gateShare.Contains("sSendMsgAnsi := AnsiString(sSendMsg)", StringComparison.Ordinal), "Delphi GateShare converts Unicode string to AnsiString");
Check(gateShare.Contains("SendData.cbData := Length(sSendMsgAnsi) + 1", StringComparison.Ordinal), "Delphi GateShare includes NUL terminator");
Check(gmain.Contains("wIdent := HiWord(MsgData.From)", StringComparison.Ordinal) && gmain.Contains("wRecog := LoWord(MsgData.From)", StringComparison.Ordinal), "GameCenter decodes high/low words");

var encoding = Encoding.ASCII;
var payload = GateShareCopyDataAdapter.EncodePayload("A\0B", encoding);
Check(payload.SequenceEqual(new byte[] { (byte)'A', 0, (byte)'B', 0 }), "payload preserves embedded NUL and appends terminator");
Check(GateShareCopyDataAdapter.MakeWParam(0x1234) == 0x12340008u, "MakeLong(tRunGate, ident) packing");

nint target = (nint)0x55;
nint sentTarget = 0;
uint sentMessage = 0;
uint sentWParam = 0;
byte[] sentPayload = Array.Empty<byte>();
GateShareCopyDataAdapter.Send(target, 0x1234, "Hi", encoding,
    (window, message, wParam, data) =>
    {
        sentTarget = window;
        sentMessage = message;
        sentWParam = wParam;
        sentPayload = data.ToArray();
    });
Check(sentTarget == target, "target handle forwarded");
Check(sentMessage == GateShareCopyDataAdapter.WmCopyData, "WM_COPYDATA id forwarded");
Check(sentWParam == 0x12340008u, "packed wParam forwarded");
Check(sentPayload.SequenceEqual(new byte[] { (byte)'H', (byte)'i', 0 }), "NUL-terminated payload forwarded");

Console.WriteLine("GShare WM_COPYDATA checks passed.");
