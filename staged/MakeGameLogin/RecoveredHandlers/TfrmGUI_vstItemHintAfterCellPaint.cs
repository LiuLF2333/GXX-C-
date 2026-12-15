using System.Buffers.Binary;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Integer rectangle matching Win32/Delphi TRect coordinates.</summary>
public readonly record struct HintPaintRect(int Left, int Top, int Right, int Bottom)
{
    /// <summary>Win32 InflateRect semantics: negative values deflate without normalizing edges.</summary>
    public HintPaintRect Inflate(int dx, int dy) => new(
        Left - dx, Top - dy, Right + dx, Bottom + dy);
}

public enum HintPenStyle
{
    Solid,
    Clear,
    Other
}

public enum HintBrushStyle
{
    Solid,
    Clear,
    BDiagonal,
    Other
}

/// <summary>Supplies the exact per-node 96-byte record maintained by TVirtualStringTree.</summary>
public interface IItemHintTreeData
{
    ReadOnlyMemory<byte> GetNodeData(object node);
}

/// <summary>Canvas operations and mutable GDI attributes touched by the original event.</summary>
public interface IItemHintCanvas
{
    HintPenStyle PenStyle { get; set; }
    int PenColor { get; set; }
    HintBrushStyle BrushStyle { get; set; }
    int BrushColor { get; set; }
    void Rectangle(HintPaintRect rect);
    void FillRect(HintPaintRect rect);
}

/// <summary>Adapter for the ilCheck image list; Draw's final flag is the VCL Enabled argument.</summary>
public interface IItemHintImageList
{
    int Width { get; }
    int Height { get; }
    void Draw(IItemHintCanvas canvas, int x, int y, int imageIndex, bool enabled);
}

/// <summary>
/// Port of TfrmGUI.vstItemHintAfterCellPaint. The source record offsets are the ones recovered
/// by the adjacent GetText handler: byte 4 is the check-image index and +8 is the little-endian
/// TColor. As in Delphi, GetNodeData is called before the column dispatch and the canvas state
/// is restored only after a normal color-cell paint.
/// </summary>
public static class TfrmGUI_vstItemHintAfterCellPaint
{
    public const int CheckImageColumn = 6;
    public const int ColorSwatchColumn = 4;
    public const int CheckImageIndexOffset = 4;
    public const int ColorOffset = 8;
    public const int ClNone = 0x1FFFFFFF;
    public const int SwatchBorderColor = 0x00C0C0C0;
    public const int NoColorPatternColor = unchecked((int)0xFF000010);

    public static void Execute(
        IItemHintTreeData tree,
        object node,
        IItemHintCanvas targetCanvas,
        IItemHintImageList checkImages,
        int column,
        HintPaintRect cellRect)
    {
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(targetCanvas);
        ArgumentNullException.ThrowIfNull(checkImages);

        ReadOnlySpan<byte> data = tree.GetNodeData(node).Span;

        if (column == CheckImageColumn)
        {
            int x = cellRect.Left + ((cellRect.Right - cellRect.Left - checkImages.Width) / 2);
            int y = cellRect.Top + ((cellRect.Bottom - cellRect.Top - checkImages.Height) / 2);
            checkImages.Draw(targetCanvas, x, y, data[CheckImageIndexOffset], enabled: true);
        }
        else if (column == ColorSwatchColumn)
        {
            HintPaintRect rect = cellRect.Inflate(-10, -3);
            HintPenStyle savedPenStyle = targetCanvas.PenStyle;
            int savedPenColor = targetCanvas.PenColor;
            HintBrushStyle savedBrushStyle = targetCanvas.BrushStyle;
            int savedBrushColor = targetCanvas.BrushColor;
            int color = unchecked((int)BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(ColorOffset, sizeof(uint))));

            if (color != ClNone)
            {
                targetCanvas.PenStyle = HintPenStyle.Solid;
                targetCanvas.PenColor = SwatchBorderColor;
                targetCanvas.BrushStyle = HintBrushStyle.Clear;
                targetCanvas.Rectangle(rect);
                rect = rect.Inflate(-2, -2);
                targetCanvas.PenStyle = HintPenStyle.Clear;
                targetCanvas.BrushColor = color;
                targetCanvas.BrushStyle = HintBrushStyle.Solid;
                targetCanvas.FillRect(rect);
            }
            else
            {
                targetCanvas.PenStyle = HintPenStyle.Solid;
                targetCanvas.PenColor = NoColorPatternColor;
                targetCanvas.BrushStyle = HintBrushStyle.Clear;
                targetCanvas.Rectangle(rect);
                rect = rect.Inflate(-2, -2);
                targetCanvas.PenColor = NoColorPatternColor;
                targetCanvas.BrushColor = NoColorPatternColor;
                targetCanvas.BrushStyle = HintBrushStyle.BDiagonal;
                targetCanvas.Rectangle(rect);
            }

            targetCanvas.PenStyle = savedPenStyle;
            targetCanvas.PenColor = savedPenColor;
            targetCanvas.BrushStyle = savedBrushStyle;
            targetCanvas.BrushColor = savedBrushColor;
        }
    }
}
