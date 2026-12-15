using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.RunGateNewIocp2;

/// <summary>Configuration edited by the automatic anti-plug update dialog.</summary>
public sealed record AntiPlugUpdateSettings(bool AutoUpdateCheck, int CheckIntervalMinutes, string ConfigUrl);

/// <summary>
/// Adapter for GateShare globals and the Config.ini writes performed by the original form.
/// ApplyRuntimeSettings is called before persistence, matching the Delphi event order.
/// </summary>
public interface IAntiPlugUpdateSettingsHost
{
    AntiPlugUpdateSettings GetRuntimeSettings();
    void ApplyRuntimeSettings(AntiPlugUpdateSettings settings);
    void WriteIniBoolean(string section, string key, bool value);
    void WriteIniInteger(string section, string key, int value);
    void WriteIniString(string section, string key, string value);
}

/// <summary>WinForms port of RunGate-NewIOCP2/uFrmAntiPlugUpdateSetting.pas.</summary>
public sealed class AntiPlugUpdateSettingForm : Form
{
    public const string IniSection = "GameGate";
    public const int MinimumCheckInterval = 1;
    public const int MaximumCheckInterval = 120;

    private readonly IAntiPlugUpdateSettingsHost _host;

    public CheckBox AutoUpdateCheckBox { get; } = new();
    public TextBox ConfigUrlTextBox { get; } = new();
    public NumericUpDown CheckIntervalControl { get; } = new();
    public Button OkButton { get; } = new();

    public AntiPlugUpdateSettingForm(IAntiPlugUpdateSettingsHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));

        Text = "网关插件自动更新设置";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(432, 145);
        Font = new Font("SimSun", 9f, FontStyle.Regular, GraphicsUnit.Point);

        BuildLayout();
        LoadSettings();
    }

    public static DialogResult ShowFor(Form? owner, IAntiPlugUpdateSettingsHost host)
    {
        using var form = new AntiPlugUpdateSettingForm(host);
        return owner is null ? form.ShowDialog() : form.ShowDialog(owner);
    }

    /// <summary>Loads the current values held by GateShare.</summary>
    public void LoadSettings()
    {
        AntiPlugUpdateSettings settings = _host.GetRuntimeSettings();
        AutoUpdateCheckBox.Checked = settings.AutoUpdateCheck;
        CheckIntervalControl.Value = Math.Clamp(
            (decimal)settings.CheckIntervalMinutes,
            CheckIntervalControl.Minimum,
            CheckIntervalControl.Maximum);
        ConfigUrlTextBox.Text = settings.ConfigUrl ?? string.Empty;
    }

    /// <summary>
    /// Copies UI values into the live settings and then writes the three INI entries
    /// in Delphi source order. A failed INI write leaves already-applied runtime
    /// settings and any earlier writes in place, as in the original handler.
    /// </summary>
    public void SaveSettings()
    {
        var settings = new AntiPlugUpdateSettings(
            AutoUpdateCheckBox.Checked,
            decimal.ToInt32(CheckIntervalControl.Value),
            ConfigUrlTextBox.Text);

        _host.ApplyRuntimeSettings(settings);
        _host.WriteIniBoolean(IniSection, "AntiPlugAutoUpdateCheck", settings.AutoUpdateCheck);
        _host.WriteIniInteger(IniSection, "AntiPlugUpdateCheckInterval", settings.CheckIntervalMinutes);
        _host.WriteIniString(IniSection, "AntiPlugUpdateConfigUrl5", settings.ConfigUrl);
        DialogResult = DialogResult.OK;
    }

    private void BuildLayout()
    {
        var group = new GroupBox
        {
            Location = new Point(8, 8),
            Size = new Size(417, 99),
            Text = "自动更新设置"
        };

        group.Controls.Add(new Label
        {
            Location = new Point(19, 74),
            Size = new Size(108, 16),
            Text = "更新配置文件地址："
        });
        group.Controls.Add(new Label
        {
            Location = new Point(19, 48),
            Size = new Size(108, 16),
            Text = "自动更新检测间隔："
        });
        group.Controls.Add(new Label
        {
            Location = new Point(195, 48),
            Size = new Size(36, 16),
            Text = "分钟"
        });

        AutoUpdateCheckBox.Location = new Point(8, 22);
        AutoUpdateCheckBox.Size = new Size(160, 20);
        AutoUpdateCheckBox.Text = "自动检测插件更新";
        group.Controls.Add(AutoUpdateCheckBox);

        ConfigUrlTextBox.Location = new Point(125, 70);
        ConfigUrlTextBox.Size = new Size(285, 20);
        group.Controls.Add(ConfigUrlTextBox);

        CheckIntervalControl.Location = new Point(125, 43);
        CheckIntervalControl.Size = new Size(68, 21);
        CheckIntervalControl.Minimum = MinimumCheckInterval;
        CheckIntervalControl.Maximum = MaximumCheckInterval;
        CheckIntervalControl.Value = MinimumCheckInterval;
        group.Controls.Add(CheckIntervalControl);
        Controls.Add(group);

        OkButton.Location = new Point(350, 112);
        OkButton.Size = new Size(75, 25);
        OkButton.Text = "确定";
        OkButton.Click += (_, _) => SaveSettings();
        Controls.Add(OkButton);
        AcceptButton = OkButton;
    }
}
