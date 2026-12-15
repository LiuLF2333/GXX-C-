using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine;

#pragma warning disable WFO1000 // Form exposes the Delphi dialog API for code callers, not designer serialization.
namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// WinForms replacement for uFrmCustomMagicCopySetting.pas. It lets the caller copy the
/// selected custom-magic client configuration from one enhancement band to another.
/// </summary>
public sealed class CustomMagicCopySettingForm : Form
{
    private readonly TextBox _source = new() { ReadOnly = true };
    private readonly ComboBox _destination = new() { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button _ok = new() { Text = "确定", AutoSize = true };
    private readonly Button _cancel = new() { Text = "取消", DialogResult = DialogResult.Cancel, AutoSize = true };

    public CustomMagicCopySettingForm(CustomMagicPlusLevel source)
    {
        Text = "复制配置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(237, 122);
        Font = new Font("Tahoma", 8.25F, FontStyle.Regular, GraphicsUnit.Point);

        var group = new GroupBox { Text = "选项", Bounds = new Rectangle(8, 8, 221, 75) };
        group.Controls.Add(new Label { Text = "复制源配置：", Left = 8, Top = 20, Width = 72, Height = 21, TextAlign = ContentAlignment.MiddleLeft });
        _source.SetBounds(78, 20, 132, 21);
        _source.Text = GetName(source);
        group.Controls.Add(_source);
        group.Controls.Add(new Label { Text = "复制配置到：", Left = 8, Top = 44, Width = 72, Height = 21, TextAlign = ContentAlignment.MiddleLeft });
        _destination.SetBounds(78, 44, 133, 21);
        foreach (var entry in GetDestinationChoices(source)) _destination.Items.Add(entry);
        // The DFM/source sets ItemIndex=0. Source enum always has four entries.
        _destination.SelectedIndex = _destination.Items.Count > 0 ? 0 : -1;
        group.Controls.Add(_destination);
        Controls.Add(group);

        _ok.SetBounds(64, 88, 75, 25);
        _ok.Click += ConfirmSelection;
        _cancel.SetBounds(152, 88, 75, 25);
        Controls.Add(_ok);
        Controls.Add(_cancel);
        AcceptButton = _ok;
        CancelButton = _cancel;
    }

    public CustomMagicPlusLevel? SelectedDestination =>
        _destination.SelectedItem is DestinationChoice item ? item.Level : null;

    public IReadOnlyList<DestinationChoice> Destinations => _destination.Items.Cast<DestinationChoice>().ToArray();

    public static bool ShowCustomMagicCopySetting(
        CustomMagicPlusLevel source,
        ref CustomMagicPlusLevel destination,
        IWin32Window? owner = null)
    {
        using var dialog = new CustomMagicCopySettingForm(source);
        DialogResult result = owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner);
        if (result != DialogResult.OK || dialog.SelectedDestination is not { } selected)
            return false;
        destination = selected;
        return true;
    }

    public static IReadOnlyList<DestinationChoice> GetDestinationChoices(CustomMagicPlusLevel source)
    {
        ValidateLevel(source);
        var choices = new List<DestinationChoice>(3);
        for (int ordinal = 0; ordinal < CustomMagicMetadata.MagicPlusLevelNames.Length; ordinal++)
        {
            var level = (CustomMagicPlusLevel)ordinal;
            if (level != source) choices.Add(new DestinationChoice(level, CustomMagicMetadata.MagicPlusLevelNames[ordinal]));
        }
        return choices;
    }

    public static string GetName(CustomMagicPlusLevel level)
    {
        ValidateLevel(level);
        return CustomMagicMetadata.MagicPlusLevelNames[(int)level];
    }

    private void ConfirmSelection(object? sender, EventArgs e)
    {
        if (SelectedDestination is null)
        {
            MessageBox.Show(this, "请先指定目标配置", "提示", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _destination.Focus();
            return;
        }
        DialogResult = DialogResult.OK;
    }

    private static void ValidateLevel(CustomMagicPlusLevel level)
    {
        if ((uint)level >= (uint)CustomMagicMetadata.MagicPlusLevelNames.Length)
            throw new ArgumentOutOfRangeException(nameof(level));
    }

    public sealed record DestinationChoice(CustomMagicPlusLevel Level, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }
}
