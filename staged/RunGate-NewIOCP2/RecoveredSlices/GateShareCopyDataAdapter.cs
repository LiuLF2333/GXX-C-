using System.Text;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>
/// Builds the RunGate-to-GameCenter WM_COPYDATA envelope used by
/// <c>GateShare.SendGameCenterMsg</c>. Delphi packs <c>MakeLong(8, ident)</c>
/// into wParam and sends a NUL-terminated Windows ANSI string. Keeping the
/// target handle and transport callback explicit lets the managed host provide
/// the native SendMessage boundary without relying on process-wide globals.
/// </summary>
public static class GateShareCopyDataAdapter
{
    public const uint WmCopyData = 0x004A;
    public const ushort RunGateWindowType = 8;

    /// <summary>Returns the unsigned 32-bit representation of Delphi MakeLong(8, ident).</summary>
    public static uint MakeWParam(ushort ident) =>
        ((uint)ident << 16) | RunGateWindowType;

    /// <summary>Encodes Delphi's AnsiString payload including the terminating NUL.</summary>
    public static byte[] EncodePayload(string message, Encoding ansiEncoding)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(ansiEncoding);
        var bytes = ansiEncoding.GetBytes(message);
        var payload = new byte[bytes.Length + 1];
        bytes.CopyTo(payload, 0);
        return payload;
    }

    /// <summary>
    /// Sends the envelope through an injected native transport. The transport
    /// receives the target window, WM_COPYDATA message id, packed wParam and
    /// NUL-terminated bytes; it is responsible for constructing COPYDATASTRUCT
    /// with dwData=0 (the Delphi GateShare sender leaves it at its zero value).
    /// </summary>
    public static void Send(
        nint targetWindow,
        ushort ident,
        string message,
        Encoding ansiEncoding,
        Action<nint, uint, uint, ReadOnlyMemory<byte>> transport)
    {
        ArgumentNullException.ThrowIfNull(transport);
        var payload = EncodePayload(message, ansiEncoding);
        transport(targetWindow, WmCopyData, MakeWParam(ident), payload);
    }
}
