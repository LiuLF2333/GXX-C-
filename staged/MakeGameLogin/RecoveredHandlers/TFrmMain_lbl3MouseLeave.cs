using System;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

[Flags]
public enum LabelFontStyle
{
    Regular = 0,
    Bold = 1,
    Italic = 2,
    Underline = 4,
    Strikeout = 8
}

/// <summary>Host adapter for the recovered TLabel.Font.Style property.</summary>
public interface ILabelFontStyleTarget
{
    LabelFontStyle FontStyle { get; set; }
}

/// <summary>
/// Recovered TFrmMain.lbl3MouseLeave handler: clear only fsUnderline from Sender's font
/// style. Other style bits are preserved, and the setter is invoked even when underline
/// was already absent, matching the original read/modify/write sequence.
/// </summary>
public sealed class TFrmMainLbl3MouseLeave
{
    public void Handle(object sender)
    {
        if (sender is not ILabelFontStyleTarget label)
            throw new InvalidCastException("lbl3MouseLeave expects its TLabel sender adapter.");

        label.FontStyle = label.FontStyle & ~LabelFontStyle.Underline;
    }
}
