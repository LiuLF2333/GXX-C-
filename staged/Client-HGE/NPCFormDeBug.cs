using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.ClientHge;

public readonly record struct NpcRgb(byte Red, byte Green, byte Blue)
{
    public static NpcRgb FromDelphiColor(int color) => new((byte)color, (byte)(color >> 8), (byte)(color >> 16));
}

[Flags]
public enum NpcFontStyle { Regular = 0, Bold = 1 }

public sealed record NpcFontInfo(NpcRgb Color, string Name = "宋体", int Size = 9, NpcFontStyle Style = NpcFontStyle.Regular);
public sealed record NpcImageResource(string Name, object? NativeImage = null);

/// <summary>Common properties serialized from a runtime TDxControl.</summary>
public abstract class NpcDebugControl
{
    public int ControlId { get; init; }
    public string Caption { get; init; } = string.Empty;
    public string Hint { get; init; } = string.Empty;
    public int Left { get; init; }
    public int Top { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public string Command { get; init; } = string.Empty;
    public string ButtonCaption { get; init; } = string.Empty;
    public NpcFontInfo CaptionFont { get; init; } = new(NpcRgb.FromDelphiColor(unchecked((int)0x00FFFFFF)));
    public NpcFontInfo CaptionDownFont { get; init; } = new(NpcRgb.FromDelphiColor(unchecked((int)0x00FFFFFF)));
    public IReadOnlyList<NpcRgb> AutoColors { get; init; } = Array.Empty<NpcRgb>();
    public NpcImageResource? Image { get; init; }
    public int ImageUp { get; init; }
    public int ImageHot { get; init; }
    public int ImageDown { get; init; }
    public int BlendMode { get; init; }
    public string PostText { get; init; } = string.Empty;
    public IReadOnlyList<NpcDebugControl> Children { get; init; } = Array.Empty<NpcDebugControl>();
}

public sealed class NpcLabelDebugControl : NpcDebugControl { }
public sealed class NpcScrollBoxDebugControl : NpcDebugControl
{
    public IReadOnlyList<string> Items { get; init; } = Array.Empty<string>();
    public bool MouseHorizontal { get; init; }
}
public sealed class NpcItemDebugControl : NpcDebugControl
{
    public int FaceIndex { get; init; }
    public int Count { get; init; }
    public bool ShowBorder { get; init; }
    public int Light { get; init; }
}
public sealed class NpcInputEditDebugControl : NpcDebugControl
{
    public bool IsNumber { get; init; }
    public int Id { get; init; }
    public bool Transparent { get; init; }
    public NpcRgb BackgroundColor { get; init; }
    public bool DrawBorder { get; init; }
    public NpcRgb BorderColor { get; init; }
    public NpcRgb FontColor { get; init; }
    public int Minimum { get; init; }
    public int Maximum { get; init; }
    public string ValidityTips { get; init; } = string.Empty;
    public string HintText { get; init; } = string.Empty;
    public NpcRgb HintFontColor { get; init; }
}
public sealed class NpcItemBoxDebugControl : NpcDebugControl
{
    public int Index { get; init; }
    public string StandardModes { get; init; } = string.Empty;
}
public sealed class NpcProgressBoxDebugControl : NpcDebugControl
{
    public int BackgroundIndex { get; init; }
    public int ProgressStartIndex { get; init; }
    public int ProgressCount { get; init; }
    public int ProgressRefreshTime { get; init; }
    public int ProgressOffsetX { get; init; }
    public int ProgressOffsetY { get; init; }
    public int ProgressMinimum { get; init; }
    public int ProgressMaximum { get; init; }
    public int ProgressValue { get; init; }
    public int ProgressDistance { get; init; }
    public NpcRgb ProgressTextColor { get; init; }
    public int ProgressTextOffsetX { get; init; }
    public int ProgressTextOffsetY { get; init; }
    public string ProgressText { get; init; } = string.Empty;
}
public sealed class NpcUserItemDebugControl : NpcDebugControl
{
    public int Index { get; init; }
    public bool ShowBorder { get; init; }
    public int Light { get; init; }
}
public sealed class NpcCountdownLabelDebugControl : NpcDebugControl
{
    public int OldCountdownValue { get; init; }
    public int LoopCount { get; init; }
}
public sealed class NpcImageCountdownDebugControl : NpcDebugControl
{
    public int OldCountdownValue { get; init; }
    public int LoopCount { get; init; }
    public int ImageStartIndex { get; init; }
    public int ImageSpace { get; init; }
}
public sealed class NpcButtonDebugControl : NpcDebugControl
{
    public int StartImageIndex { get; init; }
    public int StopImageCount { get; init; }
    public int PlayImageTime { get; init; }
    public int AddData1 { get; init; }
    public bool ShowBackground { get; init; }
}

/// <summary>Host surface for live effect images, merchant preview, and active NPC controls.</summary>
public interface INpcFormDebugHost
{
    IReadOnlyList<NpcImageResource> EffectImages { get; }
    IReadOnlyList<NpcRgb> DefaultColorTable { get; }
    bool OpenMerchantBigDialog { get; }
    IReadOnlyList<NpcDebugControl> MerchantControls { get; }
    void ShowMerchantDialog(int dialogId, string title, string message, bool compactMode, bool modal);
    /// <summary>Must update all five image states within BeginUpdate/EndUpdate semantics.</summary>
    void ApplyMerchantImage(NpcImageResource image, int frameIndex);
}

/// <summary>WinForms port of Client-HGE/NPCFormDeBug.pas.</summary>
public sealed class TFrmNPCDeBug : Form
{
    private readonly INpcFormDebugHost _host;
    private readonly TextBox _memo1 = new() { Multiline = true, AcceptsReturn = true };
    private readonly TextBox _memo2 = new() { Multiline = true, AcceptsReturn = true, ReadOnly = false };
    private readonly ComboBox _comboBox1 = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown _spinEdit1 = new() { Minimum = 0, Maximum = int.MaxValue, Value = 0 };
    private readonly Button _button1 = new() { Text = "应用(&A)" };
    private readonly Button _button2 = new() { Text = "保存(&S)" };
    private readonly List<NpcImageResource> _selectedImages = new();
    private readonly List<string> _exportLines = new();

    public TFrmNPCDeBug(INpcFormDebugHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "NPC界面调试";
        ClientSize = new Size(822, 400);
        StartPosition = FormStartPosition.Manual;
        Location = new Point(-118, 182);
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

        _memo1.Location = new Point(0, 0);
        _memo1.Size = new Size(561, 305);
        _memo1.Font = new Font("宋体", 9f, FontStyle.Regular, GraphicsUnit.Point);
        _memo2.Location = new Point(576, 0);
        _memo2.Size = new Size(241, 305);
        _memo2.Font = new Font("宋体", 9f, FontStyle.Regular, GraphicsUnit.Point);

        var group = new GroupBox { Text = "NPC对话框背景设置", Location = new Point(3, 312), Size = new Size(814, 73) };
        group.Controls.Add(new Label { Text = "图片资源:", Location = new Point(16, 24), AutoSize = true });
        group.Controls.Add(new Label { Text = "图片序号:", Location = new Point(228, 24), AutoSize = true });
        _comboBox1.Location = new Point(76, 23);
        _comboBox1.Size = new Size(145, 22);
        _spinEdit1.Location = new Point(288, 23);
        _spinEdit1.Size = new Size(73, 22);
        _button1.Location = new Point(480, 24);
        _button1.Size = new Size(75, 25);
        _button2.Location = new Point(576, 24);
        _button2.Size = new Size(75, 25);
        _button1.Click += Button1Click;
        _button2.Click += Button2Click;
        group.Controls.AddRange(new Control[] { _comboBox1, _spinEdit1, _button1, _button2 });
        Controls.AddRange(new Control[] { _memo1, _memo2, group });
    }

    public TextBox Memo1 => _memo1;
    public TextBox Memo2 => _memo2;
    public ComboBox ComboBox1 => _comboBox1;
    public NumericUpDown SpinEdit1 => _spinEdit1;
    public Button Button1 => _button1;
    public Button Button2 => _button2;

    public void Open()
    {
        Show();
        _comboBox1.Items.Clear();
        _selectedImages.Clear();
        foreach (NpcImageResource resource in _host.EffectImages)
        {
            _comboBox1.Items.Add(resource.Name);
            _selectedImages.Add(resource);
        }
        if (_comboBox1.Items.Count > 0) _comboBox1.SelectedIndex = 0;
    }

    public void Button1Click(object? sender, EventArgs e)
    {
        string message = _memo1.Text.Replace("\r", string.Empty, StringComparison.Ordinal)
            .Replace("\n", string.Empty, StringComparison.Ordinal);
        _host.ShowMerchantDialog(0, "???", message, compactMode: !_host.OpenMerchantBigDialog, modal: true);

        int selectedIndex = _comboBox1.SelectedIndex;
        if ((uint)selectedIndex >= (uint)_selectedImages.Count)
            throw new ArgumentOutOfRangeException(nameof(ComboBox1), "Select an effect image before applying the preview.");
        _host.ApplyMerchantImage(_selectedImages[selectedIndex], checked((int)_spinEdit1.Value));
    }

    public void Button2Click(object? sender, EventArgs e)
    {
        _exportLines.Clear();
        foreach (NpcDebugControl control in _host.MerchantControls.Reverse())
            AppendControlTree(control);
        _memo2.Lines = _exportLines.ToArray();
    }

    private void AppendControlTree(NpcDebugControl control)
    {
        _exportLines.Add(SerializeControl(control));
        foreach (NpcDebugControl child in control.Children.Reverse()) AppendControlTree(child);
    }

    public string SerializeControl(NpcDebugControl control)
    {
        ArgumentNullException.ThrowIfNull(control);
        int id = control.ControlId == 0 ? 99999 : control.ControlId;
        int x = control.Left;
        int y = control.Top;
        string cmd = control.Command.Length == 0 ? string.Empty : "/" + control.Command;

        if (control is NpcLabelDebugControl label)
        {
            string text = $"<{id}&TEXT:{label.Caption}";
            if (label.Hint.Length != 0) text += "|" + label.Hint;
            text += $":{x}:{y}";
            string font = GetFontString(label);
            if (font.Length != 0) text += "{" + font + "}";
            return text + cmd + ">";
        }
        if (control is NpcScrollBoxDebugControl scroll)
        {
            string text = $"<{id}&SCROLLBOX";
            if (scroll.Items.Count > 0) text += ":" + DelimitedText(scroll.Items);
            return text + $":{GetWilId(scroll.Image)}:{scroll.ImageUp}:{x}:{y}:{scroll.Width}:{scroll.Height}:{(scroll.MouseHorizontal ? 1 : 0)}" + ">";
        }
        if (control is NpcItemDebugControl item)
            return $"<{id}&ITEMSHOW:{item.FaceIndex}:{item.Count}:{x}:{y}:{(item.ShowBorder ? 1 : 0)}:{item.Light}{cmd}>";
        if (control is NpcInputEditDebugControl edit)
        {
            string text = $"<{id}&{(edit.IsNumber ? "INPUTNUM" : "INPUTTEXT")}:{edit.Id}:{x}:{y}:{edit.Width}:{edit.Height}";
            text += edit.Transparent ? ":-1" : ":" + ColorTo256(edit.BackgroundColor).ToString(CultureInfo.InvariantCulture);
            text += !edit.DrawBorder ? ":-1" : ":" + ColorTo256(edit.BorderColor).ToString(CultureInfo.InvariantCulture);
            return text + $":{ColorTo256(edit.FontColor)}:{edit.Minimum}:{edit.Maximum}:{edit.ValidityTips}:{edit.HintText}:{ColorTo256(edit.HintFontColor)}" + ">";
        }
        if (control is NpcItemBoxDebugControl itemBox)
            return $"<{id}&ITEMBOX:{itemBox.Index}:{GetWilId(itemBox.Image)}:{itemBox.ImageUp}:{x}:{y}:{itemBox.Width}:{itemBox.Height}:{itemBox.StandardModes}>";
        if (control is NpcProgressBoxDebugControl progress)
        {
            string text = $"<{id}&PROGRESSBAR:{x}:{y}:{GetWilId(progress.Image)}:{progress.BackgroundIndex}:{progress.ProgressStartIndex}:{progress.ProgressCount}:{progress.ProgressRefreshTime}:{progress.ProgressOffsetX}:{progress.ProgressOffsetY}:{progress.ProgressMinimum}:{progress.ProgressMaximum}:{progress.ProgressValue}:{progress.ProgressDistance}:{ColorTo256(progress.ProgressTextColor)}:{progress.ProgressTextOffsetX}:{progress.ProgressTextOffsetY}:{progress.ProgressText}";
            string font = GetFontString(progress);
            if (font.Length != 0) text += "{" + font + "}";
            return text + cmd + ">";
        }
        if (control is NpcUserItemDebugControl userItem)
            return $"<{id}&PROGRESSBAR:{userItem.Index}:{x}:{y}:{(userItem.ShowBorder ? 1 : 0)}:{userItem.Light}{cmd}>";
        if (control is NpcCountdownLabelDebugControl countdown)
        {
            string text = $"<{id}&COUNTDOWN:{countdown.OldCountdownValue}:{countdown.LoopCount}:{ColorTo256(countdown.CaptionFont.Color)}:{x}:{y}";
            string font = GetFontString(countdown);
            if (font.Length != 0) text += "{" + font + "}";
            return text + cmd + ">";
        }
        if (control is NpcImageCountdownDebugControl imageCountdown)
        {
            string text = $"<{id}&IMGCOUNTDOWN:{imageCountdown.OldCountdownValue}:{imageCountdown.LoopCount}:{imageCountdown.ImageStartIndex}:{imageCountdown.ImageSpace}:{x}:{y}";
            string font = GetFontString(imageCountdown);
            if (font.Length != 0) text += "{" + font + "}";
            return text + cmd + ">";
        }
        if (control is NpcButtonDebugControl button)
            return SerializeButton(button, id, x, y, cmd);
        return string.Empty;
    }

    private string SerializeButton(NpcButtonDebugControl button, int id, int x, int y, string command)
    {
        string text = $"<{id}&{button.ButtonCaption}";
        string postText = button.PostText.Length == 0 ? string.Empty : ":" + button.PostText;
        string hint = button.Hint.Length == 0 ? string.Empty : ":" + button.Hint;
        switch (button.ButtonCaption)
        {
            case "IMG":
                text += $":{button.ImageUp}:{GetWilId(button.Image)}:{x}:{y}{postText}";
                break;
            case "PLAYIMG":
                text += $":{GetWilId(button.Image)}:{button.StartImageIndex}:{button.StopImageCount - button.StartImageIndex + 1}:{button.PlayImageTime}:{x}:{y}:{(button.BlendMode != 2 ? 1 : 0)}{hint}{postText}";
                break;
            case "IMGEX":
                text += $":{GetWilId(button.Image)}:{button.ImageUp}:{button.ImageHot}:{button.ImageDown}:{x}:{y}{postText}";
                break;
            case "IMGNUM":
                text += $":{button.ImageUp}:{button.ImageHot}:{button.ImageDown}:{x}:{y}";
                break;
            case "IMGPAY":
                text += ":请重新输入:请重新输入:请重新输入" + $":{x}:{y}:请重新输入";
                break;
            case "PLAYIMGEX":
                text += $":{GetWilId(button.Image)}:{button.StartImageIndex}:{button.StopImageCount - button.StartImageIndex + 1}:{button.PlayImageTime}:{button.AddData1}:{x}:{y}:{(button.BlendMode != 2 ? 1 : 0)}{hint}{postText}";
                break;
            case "LOOKS":
            case "DNITEMS":
            case "STATEITEM":
                text += $":{button.ImageUp}:{x}:{y}:{(button.ShowBackground ? 1 : 0)}{postText}";
                break;
            case "NEWOPUI":
                text += $":{button.ImageUp}:{x}:{y}{postText}";
                break;
        }
        string font = GetFontString(button);
        if (font.Length != 0) text += "{" + font + "}";
        return text + command + ">";
    }

    private string GetFontString(NpcDebugControl control)
    {
        if (control.Caption.Length == 0) return string.Empty;

        var builder = new StringBuilder();
        if (control is NpcLabelDebugControl && control.AutoColors.Count > 0)
        {
            builder.Append("AUTOCOLOR=");
            foreach (NpcRgb color in control.AutoColors) builder.Append(ColorTo256(color).ToString(CultureInfo.InvariantCulture)).Append(',');
            builder.Append(':');
        }
        else if (control.CaptionDownFont.Color != NpcRgb.FromDelphiColor(unchecked((int)0x00FFFFFF)))
            builder.Append("FCOLOR=").Append(ColorTo256(control.CaptionFont.Color).ToString(CultureInfo.InvariantCulture)).Append(':');
        if ((control.CaptionFont.Style & NpcFontStyle.Bold) != 0) builder.Append("FBOLD:");
        if (control.CaptionFont.Size != 9) builder.Append("FSIZE=").Append(control.CaptionFont.Size.ToString(CultureInfo.InvariantCulture)).Append(':');
        if (control.CaptionFont.Name != "宋体") builder.Append("FNAME=").Append(control.CaptionFont.Name).Append(':');
        return builder.ToString();
    }

    private byte ColorTo256(NpcRgb color)
    {
        IReadOnlyList<NpcRgb> table = _host.DefaultColorTable;
        for (int i = 0; i < Math.Min(table.Count, 256); i++)
            if (table[i] == color) return (byte)i;

        if (table.Count == 0) return 0;
        int minDistance = ColorDistance(color, table[0]);
        int result = 0;
        // Keep the Delphi implementation's quirk: minDistance is initialized once and
        // never changed, so the last palette entry closer than entry zero wins.
        for (int i = 1; i < Math.Min(table.Count, 256); i++)
            if (ColorDistance(color, table[i]) < minDistance) result = i;
        return (byte)result;
    }

    private static int ColorDistance(NpcRgb first, NpcRgb second)
    {
        int red = second.Red - first.Red;
        int green = second.Green - first.Green;
        int blue = second.Blue - first.Blue;
        return (int)Math.Truncate(Math.Sqrt((red * red) + (green * green) + (blue * blue) + 0.5));
    }

    private int GetWilId(NpcImageResource? image)
    {
        if (image is null) return -1;
        for (int i = 0; i < _host.EffectImages.Count; i++)
            if (ReferenceEquals(_host.EffectImages[i], image)) return i;
        return -1;
    }

    private static string DelimitedText(IReadOnlyList<string> items)
    {
        return string.Join(',', items.Select(item =>
        {
            bool quote = item.Contains(',') || item.Contains('"') || item.Contains(' ') || item.Contains('\t') || item.Contains('\r') || item.Contains('\n');
            string escaped = item.Replace("\"", "\"\"", StringComparison.Ordinal);
            return quote ? "\"" + escaped + "\"" : escaped;
        }));
    }
}
