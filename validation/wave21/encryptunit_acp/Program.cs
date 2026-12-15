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
    CultureInfo probe = CultureInfo.GetCultures(CultureTypes.AllCultures)
        .FirstOrDefault(c => c.TextInfo.ANSICodePage != systemCodePage)
        ?? CultureInfo.InvariantCulture;
    CultureInfo.CurrentCulture = probe;

    const string value = "café 中";
    string wrapped = EncryptUnit.EncryStringK(value, value);
    byte[] cipher = Base64.Decode(EDcode.DecodeString(Encoding.ASCII.GetBytes(wrapped)));
    byte[] expectedPlain = system.GetBytes(value);
    byte[] expectedKey = system.GetBytes(value);
    Check(UnitDes.DecryptDes(cipher, expectedKey).AsSpan().SequenceEqual(expectedPlain),
        $"EncryptUnit default LegacyEncoding uses process ACP {systemCodePage}");
    Check(EncryptUnit.DecryStringK(wrapped, value) == system.GetString(expectedPlain),
        "EncryptUnit decrypt decodes ACP text");
}
finally
{
    CultureInfo.CurrentCulture = old;
}

Console.WriteLine("EncryptUnit ACP checks passed.");

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();
