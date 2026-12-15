using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.Common;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException("FAILED: " + message);
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
CultureInfo old = CultureInfo.CurrentCulture;
try
{
    int systemCodePage = OperatingSystem.IsWindows()
        ? checked((int)GetACP())
        : old.TextInfo.ANSICodePage;
    Encoding system = Encoding.GetEncoding(systemCodePage,
        EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);

    // Use a culture whose ANSI code page differs from the process ACP when
    // available. The string overload must remain tied to GetACP, as Delphi's
    // AnsiString conversion is.
    CultureInfo probe = CultureInfo.GetCultures(CultureTypes.AllCultures)
        .FirstOrDefault(c => c.TextInfo.ANSICodePage != systemCodePage)
        ?? CultureInfo.InvariantCulture;
    CultureInfo.CurrentCulture = probe;

    const string value = "café 中";
    byte[] expected = UnitDes.EncryptDes(system.GetBytes(value), system.GetBytes(value));
    string opaque = UnitDes.EncryptStrDes(value, value);
    Check(Encoding.Latin1.GetBytes(opaque).AsSpan().SequenceEqual(expected),
        $"UnitDes string overload uses process ACP {systemCodePage}");

    var chain = new byte[20];
    var keyData = UnitDes.GetKeyData(value);
    Check(UnitDes.DecryptStrDes(opaque, value) == system.GetString(system.GetBytes(value)),
        "opaque decrypt returns ACP text");
}
finally
{
    CultureInfo.CurrentCulture = old;
}

Console.WriteLine("UnitDes ACP checks passed.");

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();
