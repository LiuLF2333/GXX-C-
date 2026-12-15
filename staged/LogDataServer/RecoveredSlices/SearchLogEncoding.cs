using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.LogDataServer;

/// <summary>Delphi AnsiString encoding for binary log records.</summary>
public static class SearchLogEncoding
{
    public static Encoding CreateLegacyEncoding()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage = OperatingSystem.IsWindows() ? checked((int)GetACP()) : Encoding.Default.CodePage;
        try
        {
            return Encoding.GetEncoding(codePage, EncoderFallback.ReplacementFallback,
                DecoderFallback.ReplacementFallback);
        }
        catch (ArgumentException)
        {
            return Encoding.Default;
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}
