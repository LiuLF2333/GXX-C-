using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.DBServer;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
int acp = OperatingSystem.IsWindows() ? checked((int)GetACP()) : CultureInfo.CurrentCulture.TextInfo.ANSICodePage;
Encoding expected = Encoding.GetEncoding(acp, EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
CultureInfo original = CultureInfo.CurrentCulture;
CultureInfo probe = CultureInfo.GetCultures(CultureTypes.AllCultures)
    .FirstOrDefault(c => c.TextInfo.ANSICodePage != acp) ?? CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = probe;
try
{
    byte[]? sent = null;
    DBShare.GameCenterMessageSender = (_, payload) => sent = payload;
    DBShare.SendGameCenterMsg(7, "café 中");
    byte[] want = expected.GetBytes("café 中\0");
    if (sent is null || !sent.AsSpan().SequenceEqual(want))
        throw new InvalidOperationException("DBShare WM_COPYDATA payload did not use process ACP.");
}
finally
{
    DBShare.GameCenterMessageSender = null;
    CultureInfo.CurrentCulture = original;
}
Console.WriteLine("DBShare ACP checks passed.");

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();
