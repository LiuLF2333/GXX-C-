using System.Runtime.InteropServices;
using System.Text;

namespace GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

/// <summary>
/// Byte bridge for the AnsiString buffer carried by TSendMessage. Delphi stores
/// exactly Length(sMsg) bytes in Buff and does not append a NUL terminator; the
/// receiver therefore must use BuffLen rather than scan for a terminator.
/// </summary>
public sealed class M2AnsiPayloadCodec
{
    public M2AnsiPayloadCodec(Encoding? encoding = null) => Encoding = encoding ?? CreateWindowsAnsiEncoding();

    public Encoding Encoding { get; }

    public byte[] Encode(string? value) => string.IsNullOrEmpty(value) ? Array.Empty<byte>() : Encoding.GetBytes(value);

    public string Decode(ReadOnlySpan<byte> payload) => payload.Length == 0 ? string.Empty : Encoding.GetString(payload);

    private static Encoding CreateWindowsAnsiEncoding()
    {
        if (!OperatingSystem.IsWindows()) return Encoding.Default;
        System.Text.Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        try { return System.Text.Encoding.GetEncoding(checked((int)GetACP())); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException) { return Encoding.Default; }
    }

    [DllImport("kernel32.dll", EntryPoint = "GetACP", ExactSpelling = true)]
    private static extern uint GetACP();
}
