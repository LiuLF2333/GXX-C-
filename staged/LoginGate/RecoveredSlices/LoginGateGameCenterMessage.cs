using System.Text;

namespace GameOfGeeM2.CSharp.LoginGate.RecoveredSlices;

/// <summary>Encoded WM_COPYDATA data prepared by LoginGate/Misc.SendGameCenterMsg.</summary>
public readonly record struct LoginGateCopyDataMessage(int WParam, byte[] Data)
{
    public int ByteCount => Data.Length;
}

/// <summary>
/// Reproduces the LoginGate-to-GameCenter message envelope. The Delphi call
/// converts its Unicode string to the process ANSI code page, packs
/// MakeLong(Word(tLoginGate), wIdent), and copies a trailing zero byte.
/// </summary>
public static class LoginGateGameCenterMessage
{
    private const ushort LoginGateProgramType = 4;

    public static LoginGateCopyDataMessage Encode(ushort identifier, string message, Encoding ansiEncoding)
    {
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(ansiEncoding);

        byte[] encoded = ansiEncoding.GetBytes(message);
        byte[] data = new byte[checked(encoded.Length + 1)];
        encoded.CopyTo(data, 0);
        data[^1] = 0;

        int wParam = unchecked((int)((uint)LoginGateProgramType | ((uint)identifier << 16)));
        return new LoginGateCopyDataMessage(wParam, data);
    }
}
