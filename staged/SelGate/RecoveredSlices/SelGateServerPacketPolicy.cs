namespace GameOfGeeM2.CSharp.SelGate.RecoveredSlices;

/// <summary>
/// Delphi-compatible parser for the small <c>%...$</c> control stream sent by
/// SelGate's upstream game servers.  The legacy parser deliberately accepts
/// only ASCII digits at the beginning of a socket id; it does not trim or
/// accept a sign.  Keeping this as a bounded policy lets hosts compose the
/// parser without duplicating the pointer arithmetic in <c>CltOnRead</c>.
/// </summary>
public delegate void SelGateServerFrameHandler(ReadOnlySpan<byte> payload);

public static class SelGateServerPacketPolicy
{
    /// <summary>Exact <c>Misc.AnsiStrToVal</c> behavior from SelGate/Misc.pas.</summary>
    public static int ParseLegacyInteger(ReadOnlySpan<byte> bytes, out int consumed)
    {
        consumed = 0;
        int total = 0;
        while (consumed < bytes.Length && bytes[consumed] is >= (byte)'0' and <= (byte)'9')
        {
            unchecked { total = total * 10 + bytes[consumed] - (byte)'0'; }
            consumed++;
        }

        return total;
    }

    /// <summary>
    /// Replays the Delphi <c>CltOnRead</c> scan and returns the exact prefix
    /// passed to <c>ReaderDone</c>.  A trailing <c>%$</c> is intentionally left
    /// pending because the source checks for at least three bytes after '%'.
    /// </summary>
    public static int DispatchFrames(ReadOnlySpan<byte> buffer, SelGateServerFrameHandler? onFrame = null)
    {
        int position = 0;
        while (position < buffer.Length)
        {
            if (buffer[position] != (byte)'%')
            {
                position++;
                continue;
            }

            if (buffer.Length - position <= 2)
                break;

            int end = position + 1;
            while (end < buffer.Length && buffer[end] != (byte)'$')
                end++;
            if (end >= buffer.Length)
                break;

            int payloadStart = position + 1;
            int payloadLength = end - payloadStart;
            if (payloadLength >= 2)
                onFrame?.Invoke(buffer.Slice(payloadStart, payloadLength));

            position = end + 1;
        }

        return position;
    }
}
