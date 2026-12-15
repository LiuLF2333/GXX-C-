using System;
using System.Collections.Generic;
using System.Drawing;
using GameOfGeeM2.CSharp.ClientHge.DxComponent;
using GameOfGeeM2.CSharp.ClientHge.DxComponent.Label.Recovered;

namespace GameOfGeeM2.CSharp.ClientHge.DxComponent.Label;

/// <summary>Delphi TAlignment values used by the HGE caption renderer.</summary>
public enum DxLabelTextAlignment { Left, Right, Center }
public enum DxLabelButtonStyle { Button, Radio, CheckBox }
public enum DxLabelFontState { Up, Hot, Down, Checked, Disabled }

/// <summary>Value projection of a Delphi TDxFont, including its bold outline color.</summary>
public sealed record DxLabelFont(string Name, int Size, int Style, bool Bold, int Color, int BackgroundColor);

/// <summary>All five state fonts exposed by TDxCaptionColor/TDxBorderColor.</summary>
public sealed class DxLabelFontSet
{
    public DxLabelFont Up { get; set; } = new("Arial", 12, 0, false, unchecked((int)0xFFFFFFFF), unchecked((int)0xFF000000));
    public DxLabelFont Hot { get; set; } = new("Arial", 12, 0, false, unchecked((int)0xFFFFFFFF), unchecked((int)0xFF000000));
    public DxLabelFont Down { get; set; } = new("Arial", 12, 1, true, unchecked((int)0xFFFFFFFF), unchecked((int)0xFF000000));
    public DxLabelFont Checked { get; set; } = new("Arial", 12, 0, false, unchecked((int)0xFFFFFFFF), unchecked((int)0xFF000000));
    public DxLabelFont Disabled { get; set; } = new("Arial", 12, 0, false, unchecked((int)0xFF808080), unchecked((int)0xFF000000));

    public DxLabelFont For(DxLabelFontState state) => state switch
    {
        DxLabelFontState.Hot => Hot,
        DxLabelFontState.Down => Down,
        DxLabelFontState.Checked => Checked,
        DxLabelFontState.Disabled => Disabled,
        _ => Up
    };

    public void Assign(DxLabelFontSet source)
    {
        Up = source.Up with { };
        Hot = source.Hot with { };
        Down = source.Down with { };
        Checked = source.Checked with { };
        Disabled = source.Disabled with { };
    }
}

/// <summary>Glyph-line metrics returned by the original THGEFont.GetImageInfos call.</summary>
public readonly record struct DxLabelImageLine(int Width, int Height, object? GlyphData = null);

/// <summary>Adapter for TextureFonts.FindFont, THGEFont.GetImageInfos/TextHeight, and TextRect.</summary>
public interface IDxLabelFontRenderer
{
    /// <summary>Matches TextureFonts.FindFont returning nil when the requested face is unavailable.</summary>
    bool HasFont(DxLabelFont font) => true;
    IReadOnlyList<DxLabelImageLine> GetImageInfos(DxLabelFont font, string caption);
    int TextHeight(DxLabelFont font, string text);

    /// <summary>
    /// Draw the already-tokenized caption using the game's glyph renderer. The implementation
    /// must preserve the Delphi renderer's alignment, clipping, bold outline and line spacing.
    /// </summary>
    void DrawCaption(DxLabelFont font, IReadOnlyList<DxLabelImageLine> imageLines,
        Rectangle destination, Rectangle visibleRect, Rectangle virtualRect,
        int offsetX, int offsetY, int expandLineHeight, DxLabelTextAlignment alignment);
}

/// <summary>
/// State shared with the parent DxImageButton/DxControl adapter. Fields here mirror values
/// copied by TDxLabel.Assign; rendering and VCL/DirectX ownership stay with the host.
/// </summary>
public sealed class DxLabelControlState
{
    public Rectangle VirtualRect { get; set; } = new(0, 0, 32, 16);
    public Rectangle VisibleRect { get; set; } = new(0, 0, 32, 16);
    public string Name { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public bool Visible { get; set; } = true;
    public bool Transparent { get; set; } = true;
    public bool EnableFocus { get; set; }
    public bool Floating { get; set; }
    public bool OwnerMove { get; set; }
    public object? MouseEvents { get; set; }
    public int ReferenceX { get; set; }
    public bool AdjustYByHeight { get; set; }
    public bool TopAlignment { get; set; }
    public bool Center { get; set; }
    public int Align { get; set; }
    public bool AutoSize { get; set; } = true;
    public int BackgroundColor { get; set; } = unchecked((int)0xFFFFFFFF);
    public int BlendMode { get; set; }
    public int MouseDownBlendMode { get; set; }
    public int MouseMoveBlendMode { get; set; }
    /// <summary>The inherited TDxControl image-index state copied by TDxLabel.Assign.</summary>
    public Wave9_028_DxLabelImageIndexState ImageIndex { get; } = new();
    public int ButtonDownOffsetX { get; set; }
    public int ButtonDownOffsetY { get; set; }
    public int CaptionDownOffsetX { get; set; }
    public int CaptionDownOffsetY { get; set; }
    public string Caption { get; set; } = string.Empty;
    public DxLabelTextAlignment Alignment { get; set; } = DxLabelTextAlignment.Left;
    public DxLabelButtonStyle Style { get; set; } = DxLabelButtonStyle.Button;
    public bool Checked { get; set; }
    public int ClickCount { get; set; }
    public bool DrawBorder { get; set; }
    public string Hint { get; set; } = string.Empty;
    public object? ModalControl { get; set; }
    public DxLabelFontSet CaptionColor { get; } = new();
    public DxLabelFontSet BorderColor { get; } = new();

    public int Left { get => VirtualRect.Left; set => VirtualRect = new Rectangle(value, VirtualRect.Top, VirtualRect.Width, VirtualRect.Height); }
    public int Top { get => VirtualRect.Top; set => VirtualRect = new Rectangle(VirtualRect.Left, value, VirtualRect.Width, VirtualRect.Height); }
    public int Width { get => VirtualRect.Width; set => VirtualRect = new Rectangle(VirtualRect.Left, VirtualRect.Top, value, VirtualRect.Height); }
    public int Height { get => VirtualRect.Height; set => VirtualRect = new Rectangle(VirtualRect.Left, VirtualRect.Top, VirtualRect.Width, value); }

    internal void Assign(DxLabelControlState source)
    {
        VirtualRect = source.VirtualRect; VisibleRect = source.VisibleRect;
        Enabled = source.Enabled; Visible = source.Visible; Transparent = source.Transparent;
        EnableFocus = source.EnableFocus; Floating = source.Floating; OwnerMove = source.OwnerMove;
        MouseEvents = source.MouseEvents; ReferenceX = source.ReferenceX; AdjustYByHeight = source.AdjustYByHeight;
        TopAlignment = source.TopAlignment; Center = source.Center; Align = source.Align; AutoSize = source.AutoSize;
        BackgroundColor = source.BackgroundColor; BlendMode = source.BlendMode;
        ImageIndex.AssignFrom(source.ImageIndex);
        MouseDownBlendMode = source.MouseDownBlendMode; MouseMoveBlendMode = source.MouseMoveBlendMode;
        ButtonDownOffsetX = source.ButtonDownOffsetX; ButtonDownOffsetY = source.ButtonDownOffsetY;
        CaptionDownOffsetX = source.CaptionDownOffsetX; CaptionDownOffsetY = source.CaptionDownOffsetY;
        Caption = source.Caption; Alignment = source.Alignment; Style = source.Style; Checked = source.Checked;
        ClickCount = source.ClickCount; DrawBorder = source.DrawBorder; Hint = source.Hint;
        ModalControl = source.ModalControl; CaptionColor.Assign(source.CaptionColor); BorderColor.Assign(source.BorderColor);
    }
}

/// <summary>Host bridge for inherited TDxControl/TDxImageButton calls and state.</summary>
public interface IDxLabelHost
{
    DxLabelControlState State { get; }
    IGameCanvas Canvas { get; }
    IDxLabelFontRenderer Fonts { get; }
    bool MouseDowned { get; }
    bool MouseMoveed { get; }
    bool HasRealAreaHandler { get; }
    /// <summary>Apply inherited TDxControl.ImageIndexChange (including image autosizing).</summary>
    void ImageIndexChanged();
    bool TestRealArea(int localX, int localY);
    void DoPaint();
    void RaisePaint();
    void Invalidate();
    void FillBackground(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color);
    void FrameBorder(Rectangle destination, Rectangle virtualRect, Rectangle visibleRect, int color);
}

/// <summary>
/// C# port of TDxLabel. It retains the custom multiline sizing, state-font selection, clipping,
/// pressed offsets, border rendering and hit-test flow. The VCL/HGE font cache and parent button
/// are supplied through IDxLabelHost so no fake renderer or VCL behavior is introduced.
/// </summary>
public sealed class TDxLabel
{
    private readonly IDxLabelHost _host;
    private int _rowSpacing;
    private int _expandLineHeight;

    public TDxLabel(IDxLabelHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        // TDxControl.Create binds TDxImageIndex.OnChange to ImageIndexChange.
        ImageIndex.OnChange = _ => _host.ImageIndexChanged();
        State.Transparent = true;
        State.AutoSize = true;
        State.Caption = State.Name;
        State.Width = 32;
        State.Height = 16;
        State.CaptionDownOffsetX = 0;
        State.CaptionDownOffsetY = 0;
        _rowSpacing = 0;
        _expandLineHeight = 0;
    }

    public DxLabelControlState State => _host.State;
    public Wave9_028_DxLabelImageIndexState ImageIndex => State.ImageIndex;
    public int RowSpacing
    {
        get => _rowSpacing;
        set { if (_rowSpacing == value) return; _rowSpacing = value; DoCaptionChange(); }
    }
    public int ExpandLineHeight { get => _expandLineHeight; set => _expandLineHeight = value; }

    public bool InRange(int x, int y)
    {
        Rectangle visible = State.VisibleRect;
        // DxComponents.PointInRect uses inclusive Left/Top/Right/Bottom comparisons.
        if (x < visible.Left || x > visible.Right || y < visible.Top || y > visible.Bottom) return false;
        if (!_host.HasRealAreaHandler) return true;
        Rectangle virtualRect = State.VirtualRect;
        return _host.TestRealArea(x - virtualRect.Left, y - virtualRect.Top);
    }

    public void Assign(TDxLabel? source)
    {
        if (source is null) return;
        State.Assign(source.State);
        RowSpacing = source.RowSpacing;
        ExpandLineHeight = source.ExpandLineHeight;
    }

    /// <summary>Matches the label override called by the inherited caption setter.</summary>
    public void DoCaptionChange()
    {
        if (!State.AutoSize) return;
        if (!_host.Fonts.HasFont(State.CaptionColor.Up)) return;
        IReadOnlyList<DxLabelImageLine> lines = _host.Fonts.GetImageInfos(State.CaptionColor.Up, State.Caption);

        int width = 0;
        int height = 0;
        int lineHeight = _host.Fonts.TextHeight(State.CaptionColor.Up, "0") + _rowSpacing;
        foreach (DxLabelImageLine line in lines)
        {
            width = Math.Max(width, line.Width);
            height += lineHeight;
        }

        if (State.CaptionColor.Up.Bold) { width += 2; height += 2; }
        State.Width = width;
        State.Height = height;
        _host.Invalidate();
    }

    public void Paint()
    {
        Rectangle visible = State.VisibleRect;
        if (visible.Bottom <= visible.Top || visible.Right <= visible.Left) return;
        Rectangle virtualRect = State.VirtualRect;
        _host.DoPaint();
        _host.RaisePaint();

        if (!State.Transparent)
            _host.FillBackground(virtualRect, virtualRect, visible, State.BackgroundColor);

        int offsetX = 0;
        int offsetY = 0;
        DxLabelFont font;
        if (!State.Enabled)
            font = State.CaptionColor.Disabled;
        else if (_host.MouseDowned || State.Checked)
        {
            font = State.CaptionColor.Down;
            offsetX = State.CaptionDownOffsetX;
            offsetY = State.CaptionDownOffsetY;
        }
        else if (_host.MouseMoveed)
            font = State.CaptionColor.Hot;
        else
            font = State.CaptionColor.Up;

        // Delphi keeps pressed text offsets only for bsButton; non-push styles reset them.
        if (State.Style != DxLabelButtonStyle.Button) { offsetX = 0; offsetY = 0; }

        if (State.Caption.Length != 0)
        {
            if (_host.Fonts.HasFont(font))
            {
                IReadOnlyList<DxLabelImageLine> lines = _host.Fonts.GetImageInfos(font, State.Caption);
                int width = 0;
                int height = 0;
                foreach (DxLabelImageLine line in lines)
                {
                    width = Math.Max(width, line.Width);
                    height += (line.Height <= 0 ? _host.Fonts.TextHeight(font, "0") : line.Height) + _expandLineHeight;
                }
                if (font.Bold) { width += 2; height += 2; }
                var destination = new Rectangle(virtualRect.Left, virtualRect.Top, width, height);
                _host.Fonts.DrawCaption(font, lines, destination, visible, virtualRect,
                    offsetX, offsetY, _expandLineHeight, State.Alignment);
            }
        }

        if (State.DrawBorder)
        {
            DxLabelFont border = !State.Enabled
                ? State.BorderColor.Disabled
                : _host.MouseDowned || State.Checked
                    ? State.BorderColor.Down
                    : _host.MouseMoveed ? State.BorderColor.Hot : State.BorderColor.Up;
            _host.FrameBorder(virtualRect, virtualRect, visible, border.Color);
            if (border.Bold && (_host.MouseDowned || State.Checked))
            {
                Rectangle inner = Rectangle.Inflate(virtualRect, -1, -1);
                _host.FrameBorder(inner, inner, visible, border.Color);
            }
        }
    }
}
