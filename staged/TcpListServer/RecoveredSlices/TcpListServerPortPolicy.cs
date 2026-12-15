using System.Globalization;

namespace GameOfGeeM2.CSharp.TcpListServer.RecoveredSlices;

/// <summary>Port field projection used by the Delphi edtServerPortChange handler.</summary>
public static class TcpListServerPortPolicy
{
    /// <summary>
    /// Trims the edit text, applies Delphi StrToIntDef(text, 1923), then narrows the
    /// result to the Word field used by the listener. The narrowing is intentional:
    /// the original writes AX and later reads the field with movzx.
    /// </summary>
    public static ushort ParseServerPort(string? text)
    {
        string value = (text ?? string.Empty).Trim();
        if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            parsed = 1923;
        return unchecked((ushort)parsed);
    }
}
