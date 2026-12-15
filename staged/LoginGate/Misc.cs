using System.Text;
using GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

namespace GameOfGeeM2.CSharp.LoginGate;

/// <summary>Host boundary for LoginGate's synchronous WM_COPYDATA call into GameCenter.</summary>
public interface ILoginGateGameCenterRuntime
{
    Encoding LegacyEncoding { get; }
    nint GameCenterHandle { get; }
    void SendCopyDataMessage(nint targetHandle, int wParam, ReadOnlyMemory<byte> payload);
}

/// <summary>LoginGate helpers recovered from LoginGate/Misc.pas.</summary>
public static class Misc
{
    /// <summary>Reverses the byte order of a DWORD IPv4 address, matching Delphi's LOBYTE/HIWORD operations.</summary>
    public static uint ReverseIP(uint ip) =>
        ((ip & 0x000000FFu) << 24) |
        ((ip & 0x0000FF00u) << 8) |
        ((ip & 0x00FF0000u) >> 8) |
        ((ip & 0xFF000000u) >> 24);

    /// <summary>
    /// Reads decimal digits from a PAnsiChar-style byte buffer. Position is the count of consumed
    /// digits, as in Delphi's var nPos parameter; an empty or non-digit prefix returns zero.
    /// </summary>
    public static int AnsiStrToVal(ReadOnlySpan<byte> text, ref int position)
    {
        position = 0;
        int total = 0;
        while (position < text.Length)
        {
            byte c = text[position];
            // Delphi receives a PAnsiChar and cannot observe bytes beyond its NUL terminator.
            if (c == 0 || c < (byte)'0' || c > (byte)'9') break;
            total = unchecked(total * 10 + (c - (byte)'0'));
            position++;
        }
        return total;
    }

    /// <summary>Matches LoginGate/Misc.CheckAccountName's legacy character and two-byte ranges.</summary>
    public static bool CheckAccountName(string? name)
    {
        if (string.IsNullOrEmpty(name)) return false;

        int i = 0;
        while (i < name.Length)
        {
            char c = name[i];
            if (c < '0' || c > 'z')
            {
                bool validPair = c is >= '\u00B0' and <= '\u00C8' &&
                                 i + 1 < name.Length && name[i + 1] is >= '\u00A1' and <= '\u00FE';
                if (!validPair) return false;
                i++; // consume the second code unit of the legacy pair
            }
            i++;
        }
        return true;
    }

    /// <summary>
    /// Builds and sends the LoginGate WM_COPYDATA envelope. Delphi's MakeLong packs
    /// tLoginGate (ordinal 4) in LOWORD and the identifier in HIWORD.
    /// </summary>
    public static void SendGameCenterMsg(ILoginGateGameCenterRuntime runtime, ushort wIdent, string sSendMsg)
    {
        ArgumentNullException.ThrowIfNull(runtime);
        LoginGateCopyDataMessage message = LoginGateGameCenterMessage.Encode(
            wIdent,
            sSendMsg,
            runtime.LegacyEncoding);
        runtime.SendCopyDataMessage(runtime.GameCenterHandle, message.WParam, message.Data);
    }
}
