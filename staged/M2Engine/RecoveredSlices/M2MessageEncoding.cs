using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Codec used by TBaseObject's AnsiString process-message payloads. Delphi's
/// AnsiString is encoded with the Windows system ACP; Encoding.Default on
/// modern .NET is UTF-8 and therefore cannot be used as the implicit default.
/// </summary>
public static class M2MessageEncoding
{
    private static readonly Lazy<Encoding> DefaultEncodingHolder = new(CreateDefault, true);

    public static Encoding Default => DefaultEncodingHolder.Value;

    public static byte[] Encode(string? value) => string.IsNullOrEmpty(value) ? Array.Empty<byte>() : Default.GetBytes(value);

    public static string Decode(ReadOnlySpan<byte> value) => value.Length == 0 ? string.Empty : Default.GetString(value);

    public static byte[] EncodeNullTerminated(string? value)
    {
        byte[] payload = Encode(value);
        byte[] result = new byte[payload.Length + 1];
        payload.CopyTo(result, 0);
        return result;
    }

    private static Encoding CreateDefault()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        int codePage;
        if (OperatingSystem.IsWindows())
            codePage = checked((int)GetACP());
        else
            codePage = Encoding.Default.CodePage;
        // Delphi's implicit UnicodeString -> AnsiString conversion does not
        // throw when a character is unavailable in the active code page; the
        // Windows conversion replaces it with the code page's fallback byte.
        // Keep the same boundary behavior instead of leaking .NET's strict
        // exception fallback into the message queue.
        return Encoding.GetEncoding(codePage,
            EncoderFallback.ReplacementFallback,
            DecoderFallback.ReplacementFallback);
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}
