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
string temp = Path.Combine(Path.GetTempPath(), $"ini-acp-{Guid.NewGuid():N}.ini");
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
    const string text = "[s]\nname=café\n";
    File.WriteAllBytes(temp, system.GetBytes(text));

    using (var memory = new TMemoryIniFile())
    {
        memory.LoadFromFile(temp);
        Check(memory.LegacyEncoding.CodePage == systemCodePage,
            "TMemoryIniFile default encoding follows process ACP");
        Check(memory.ReadString("s", "name", "") == "café",
            "TMemoryIniFile decodes ACP bytes");
    }

    using (var ini = new TMemIniFileEx(temp))
    {
        Check(ini.LegacyEncoding.CodePage == systemCodePage,
            "TMemIniFileEx default encoding follows process ACP");
        Check(ini.ReadString("s", "name", "") == "café",
            "TMemIniFileEx decodes ACP bytes");
    }
}
finally
{
    CultureInfo.CurrentCulture = old;
    if (File.Exists(temp)) File.Delete(temp);
}

Console.WriteLine("INI ACP checks passed.");

[DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();
