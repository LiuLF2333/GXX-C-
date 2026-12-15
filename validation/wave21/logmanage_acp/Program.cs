using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using GameOfGeeM2.CSharp.LogDataServer;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
var original = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
    int acp = GetACP();
    Assert(LogManageForm.LegacyEncoding.CodePage == acp,
        $"legacy encoding must use GetACP ({acp}), got {LogManageForm.LegacyEncoding.CodePage}");

    // Delphi SysUtils.Trim only removes U+0000..U+0020; NBSP remains.
    Assert(DelphiTrim("\u00A0x\u00A0") == "\u00A0x\u00A0", "Delphi trim must preserve NBSP");
    Assert(DelphiTrim(" \tx\r\n") == "x", "Delphi trim should remove ASCII control/space");
    Console.WriteLine("LogManage ACP checks passed");
}
finally { CultureInfo.CurrentCulture = original; }

static string DelphiTrim(string value)
{
    int start = 0, end = value.Length - 1;
    while (start <= end && value[start] <= ' ') start++;
    while (end >= start && value[end] <= ' ') end--;
    return start > end ? string.Empty : value[start..(end + 1)];
}
static void Assert(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
[DllImport("kernel32.dll")]
static extern int GetACP();
