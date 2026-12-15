using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.LogDataServer;
Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var old = CultureInfo.CurrentCulture;
try {
 CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
 int expected = OperatingSystem.IsWindows() ? GetACP() : Encoding.Default.CodePage;
 var e = SearchLogEncoding.CreateLegacyEncoding();
 if (e.CodePage != expected) throw new InvalidOperationException($"Search log ACP mismatch: {e.CodePage} != {expected}");
 Console.WriteLine("FileSearchPool ACP checks passed");
} finally { CultureInfo.CurrentCulture = old; }
[DllImport("kernel32.dll", ExactSpelling=true)] static extern int GetACP();
