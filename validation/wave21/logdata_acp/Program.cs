using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.LogDataServer;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var original = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
    var expected = GetACP();
    Assert(LDShare.DefaultAnsiEncoding.CodePage == expected, $"LDShare ACP mismatch: expected {expected}, got {LDShare.DefaultAnsiEncoding.CodePage}");
    var options = LogDataServerOptions.LoadFromIni(Path.GetTempFileName(), ansiEncoding: LDShare.DefaultAnsiEncoding);
    Assert(options.AnsiEncoding.CodePage == expected, "LogDataServer options must retain ACP encoding");
    Console.WriteLine("LogDataServer ACP checks passed");
}
finally { CultureInfo.CurrentCulture = original; }
static void Assert(bool ok, string message) { if (!ok) throw new InvalidOperationException(message); }
[DllImport("kernel32.dll")] static extern int GetACP();
