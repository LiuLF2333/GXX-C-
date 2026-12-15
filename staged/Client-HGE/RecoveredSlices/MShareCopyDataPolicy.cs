using System.Text;

namespace GameOfGeeM2.CSharp.Client;

/// <summary>
/// Decodes the text side of the Client-HGE WM_COPYDATA handler.  The Delphi
/// receiver casts lpData to PAnsiChar, so decoding stops at the first NUL even
/// when cbData contains additional bytes.
/// </summary>
public static class MShareCopyDataPolicy
{
    public static string DecodeAnsiText(ReadOnlySpan<byte> payload, Encoding ansiEncoding)
    {
        ArgumentNullException.ThrowIfNull(ansiEncoding);
        int length = payload.IndexOf((byte)0);
        if (length < 0) length = payload.Length;
        return ansiEncoding.GetString(payload[..length]);
    }
}
