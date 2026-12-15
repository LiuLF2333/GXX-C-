using System;
using System.Drawing;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent;

/// <summary>Port of Delphi TLineStyle; declaration order is retained.</summary>
public enum DxLineStyle
{
    None,
    Horizontal,
    Vertical,
    Circle,
    Triangle
}

/// <summary>State-specific line colors corresponding to TDxBorderColor's TDxFont.Color.</summary>
public sealed class DxLineColorFont
{
    // Delphi clGray is a COLORREF/TColor value without a forced alpha byte.
    public int Color { get; set; } = 0x00808080;
}

public sealed class DxLineColorSet
{
    public DxLineColorFont Up { get; } = new();
    public DxLineColorFont Hot { get; } = new();
    public DxLineColorFont Down { get; } = new();
    public DxLineColorFont Disabled { get; } = new();
}

/// <summary>
/// Extension implemented by the host HGE canvas for the primitives used by TDxLine.
/// Kept separate from IGameCanvas because the other controls do not require these operations.
/// </summary>
public interface IDxLineCanvas : IGameCanvas
{
    void Line(Point start, Point end, int color);
    void Circle(int centerX, int centerY, int radius, int color);
    void FrameRect(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color);
}

/// <summary>
/// Managed behavior port of Client-HGE/DxComponent/DxLine.pas. It uses the shared
/// DxControl geometry/lifecycle and requires an IDxLineCanvas adapter to draw primitives.
/// </summary>
public sealed class TDxLine : DxControl
{
    private DxLineStyle _style;

    public TDxLine()
    {
        AutoSize = false;
        Floating = false;
        DrawBorder = false;
        Width = 200;
        Height = 12;
        _style = DxLineStyle.None;
    }

    public bool DrawBorder { get; set; }
    public bool MouseDowned { get; set; }
    public bool MouseMoveed { get; set; }
    public DxLineColorSet LineColor { get; } = new();
    /// <summary>Delphi TDxControl.BorderColor; used only for the designer frame.</summary>
    public DxLineColorSet BorderColor { get; } = CreateDefaultBorderColor();
    public Func<TDxLine, int, int, bool>? OnInRealArea { get; set; }

    private static DxLineColorSet CreateDefaultBorderColor()
    {
        var colors = new DxLineColorSet();
        colors.Up.Color = 0x00608490;
        colors.Hot.Color = 0x005894B8;
        colors.Down.Color = 0x005894B8;
        colors.Disabled.Color = unchecked((int)0x8000000F); // Delphi clBtnFace
        return colors;
    }

    public DxLineStyle Style
    {
        get => _style;
        set => _style = value;
    }

    public override bool InRange(int x, int y)
    {
        Rectangle visible = VisibleRect;
        // The source calls DxComponents.PointInRect, whose Right and Bottom
        // edges are inclusive (unlike System.Drawing.Rectangle.Contains).
        if (x < visible.Left || x > visible.Right || y < visible.Top || y > visible.Bottom)
            return false;
        return OnInRealArea?.Invoke(this, x - VirtualRect.Left, y - VirtualRect.Top) ?? true;
    }

    public override void Paint()
    {
        Rectangle visible = VisibleRect;
        if (visible.Bottom <= visible.Top || visible.Right <= visible.Left) return;

        Rectangle virtualRect = VirtualRect;
        DoPaint();

        if (Designing && Canvas is IDxLineCanvas designCanvas)
            designCanvas.FrameRect(virtualRect, virtualRect, visible, BorderColor.Up.Color);

        IDxLineCanvas? canvas = Canvas as IDxLineCanvas;
        if (canvas is null) return;

        DxLineColorFont color = !Enabled
            ? LineColor.Disabled
            : MouseDowned
                ? LineColor.Down
                : MouseMoveed ? LineColor.Hot : LineColor.Up;

        int width = Width;
        int height = Height;
        switch (Style)
        {
            case DxLineStyle.Horizontal:
                canvas.Line(new Point(virtualRect.Left, virtualRect.Top + (height - 1) / 2),
                    new Point(virtualRect.Right, virtualRect.Top + (height - 1) / 2), color.Color);
                break;

            case DxLineStyle.Vertical:
                canvas.Line(new Point(virtualRect.Left + (width - 1) / 2, virtualRect.Top),
                    new Point(virtualRect.Left + (width - 1) / 2, virtualRect.Bottom), color.Color);
                break;

            case DxLineStyle.Circle:
                canvas.Circle(virtualRect.Left + width / 2, virtualRect.Top + height / 2,
                    Math.Max(width / 2, height / 2), color.Color);
                break;

            case DxLineStyle.Triangle:
                Point first = new(virtualRect.Left + (width - 1) / 2, virtualRect.Top);
                Point second = new(virtualRect.Left, virtualRect.Bottom);
                Point third = new(virtualRect.Right, virtualRect.Bottom);
                canvas.Line(first, second, color.Color);
                canvas.Line(first, third, color.Color);
                canvas.Line(second, third, color.Color);
                break;
        }
    }
}
