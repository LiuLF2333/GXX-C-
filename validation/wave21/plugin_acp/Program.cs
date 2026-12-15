using System.Globalization;
using System.Reflection;
using System.Text;
using GameOfGeeM2.CSharp.DBServer;

static void Check(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException("FAILED: " + message);
}

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
CultureInfo old = CultureInfo.CurrentCulture;
try
{
    int acp = OperatingSystem.IsWindows()
        ? checked((int)GetACP())
        : old.TextInfo.ANSICodePage;
    CultureInfo probe = CultureInfo.GetCultures(CultureTypes.AllCultures)
        .FirstOrDefault(c => c.TextInfo.ANSICodePage != acp)
        ?? CultureInfo.InvariantCulture;
    CultureInfo.CurrentCulture = probe;

    MethodInfo method = typeof(WindowsPluginLibraryHost).GetMethod(
        "GetWindowsAnsiEncoding", BindingFlags.NonPublic | BindingFlags.Static)
        ?? throw new InvalidOperationException("encoding helper missing");
    Encoding actual = (Encoding)(method.Invoke(null, null)
        ?? throw new InvalidOperationException("encoding helper returned null"));
    Check(actual.CodePage == acp,
        $"PlugList encoding uses process ACP {acp}, got {actual.CodePage} under culture {probe.Name}");
}
finally
{
    CultureInfo.CurrentCulture = old;
}

Console.WriteLine("Plugin ACP checks passed.");

[System.Runtime.InteropServices.DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
static extern uint GetACP();
