using System;

namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>Integer rectangle matching the Win32 TRect edge convention.</summary>
public readonly record struct PakGridRect(int Left, int Top, int Right, int Bottom)
{
    /// <summary>Win32 InflateRect semantics; a negative delta moves edges inward.</summary>
    public PakGridRect Inflate(int dx, int dy) =>
        new(Left - dx, Top - dy, Right + dx, Bottom + dy);
}

/// <summary>Canvas properties and drawing calls touched by the Pak grid draw handler.</summary>
public interface IPakGridCanvas
{
    int BrushStyle { get; set; }
    int BrushColor { get; set; }
    int FontColor { get; set; }
    void FillRect(PakGridRect rect);
    void TextRect(PakGridRect rect, string text, int textFormatFlags);
}

/// <summary>StringGridPak control state used by the recovered event body.</summary>
public interface IStringGridPakDrawHost
{
    int Color { get; }
    IPakGridCanvas Canvas { get; }
    string GetCell(int column, int row);
}

/// <summary>
/// Port of TFrmFilesDlg.StringGridPakDrawCell (VA 0x005E1810).
/// Sender and draw-state are unused in the recovered implementation. Delphi TColor
/// constants are kept as their raw values because they use Win32 BGR encoding.
/// </summary>
public static class TFrmFilesDlg_StringGridPakDrawCell
{
    public const int BrushStyleClear = 0;
    public const int TextFormatDefault = 0;
    public const int ColorPasswordCorrect = 0x00FF0000;
    public const int ColorPasswordWrong = 0x000000FF;
    public const int ColorFileMissing = 0x00808080;

    public static void Execute(IStringGridPakDrawHost host, int column, int row, PakGridRect rect)
    {
        // The fixed heading row is left to the grid. In particular, don't read cells
        // or retrieve the canvas for this early-exit path.
        if (row <= 0) return;

        ArgumentNullException.ThrowIfNull(host);

        IPakGridCanvas canvas = host.Canvas;
        PakGridRect drawRect = rect;

        int savedBrushStyle = canvas.BrushStyle;
        int savedBrushColor = canvas.BrushColor;
        int savedFontColor = canvas.FontColor;

        canvas.BrushStyle = BrushStyleClear;
        canvas.BrushColor = host.Color;
        canvas.FillRect(drawRect);

        string status = host.GetCell(3, row);
        string cellText = host.GetCell(column, row);

        if (status.Contains("密码正确", StringComparison.Ordinal))
            canvas.FontColor = ColorPasswordCorrect;
        else if (status.Contains("密码错误", StringComparison.Ordinal))
            canvas.FontColor = ColorPasswordWrong;
        else if (status.Contains("文件不存在", StringComparison.Ordinal))
            canvas.FontColor = ColorFileMissing;
        else
            canvas.FontColor = 0;

        drawRect = drawRect.Inflate(-2, -2);
        canvas.TextRect(drawRect, cellText, TextFormatDefault);

        // Source has straight-line restoration rather than try/finally: a canvas or
        // cell exception leaves the intermediate GDI state in place. Keep that quirk.
        canvas.BrushStyle = savedBrushStyle;
        canvas.BrushColor = savedBrushColor;
        canvas.FontColor = savedFontColor;
    }
}
