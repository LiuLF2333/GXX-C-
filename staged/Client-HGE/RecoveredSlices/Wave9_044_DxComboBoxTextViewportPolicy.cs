using System.Drawing;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent.RecoveredSlices;

/// <summary>
/// Computes the Delphi TDxComboBox.Paint text viewport. The source offsets the
/// left edge by four pixels and the right edge by fourteen pixels with the
/// button shown (four without it).
/// </summary>
public static class Wave9_044_DxComboBoxTextViewportPolicy
{
    public static Rectangle Get(Rectangle virtualRect, bool showButton)
    {
        int rightInset = showButton ? 14 : 4;
        int left = virtualRect.Left + 4;
        int right = virtualRect.Right - rightInset;
        return Rectangle.FromLTRB(left, virtualRect.Top, right, virtualRect.Bottom);
    }
}
