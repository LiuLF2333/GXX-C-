using System.Text;
using GameOfGeeM2.CSharp.Client;

Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
Encoding ansi = Encoding.GetEncoding(936);
Check(MShareCopyDataPolicy.DecodeAnsiText(ansi.GetBytes("中文\0尾"), ansi) == "中文", "stops at first NUL");
Check(MShareCopyDataPolicy.DecodeAnsiText(ansi.GetBytes("中文"), ansi) == "中文", "decodes payload without terminator");
Check(MShareCopyDataPolicy.DecodeAnsiText(ReadOnlySpan<byte>.Empty, ansi) == string.Empty, "empty payload");
Console.WriteLine("MShare WM_COPYDATA checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException($"Failed: {name}");
}
