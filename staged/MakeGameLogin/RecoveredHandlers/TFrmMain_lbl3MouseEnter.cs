namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>
/// Adapter for the Delphi TLabel.Font.Style property. The host should expose the current
/// one-byte TFontStyles set and write the updated set to the corresponding TLabel.
/// </summary>
public interface IRecoveredTLabelFont
{
    byte Style { get; set; }
}

/// <summary>Delphi VCL TFontStyles bit values used by the recovered handler.</summary>
[Flags]
public enum RecoveredFontStyles : byte
{
    Bold = 0x01,
    Italic = 0x02,
    Underline = 0x04,
    StrikeOut = 0x08
}

/// <summary>
/// Port of TFrmMain.lbl3MouseEnter. It adds fsUnderline to Sender as TLabel.Font.Style;
/// existing font style flags are preserved. Repeating the event is idempotent.
/// </summary>
public static class TFrmMainLbl3MouseEnter
{
    public static void Execute(IRecoveredTLabelFont labelFont)
    {
        ArgumentNullException.ThrowIfNull(labelFont);
        labelFont.Style = (byte)(labelFont.Style | (byte)RecoveredFontStyles.Underline);
    }
}
