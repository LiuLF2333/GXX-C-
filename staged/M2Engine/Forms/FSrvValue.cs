using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Mutable values edited by the server performance settings dialog.</summary>
public sealed class ServerValueSettings
{
    public int HumLimit { get; set; } = 30;
    // M2Share initializes the live setting to 30. The dialog's explicit
    // RestoreDefaults command uses 10 for this field, matching Delphi's button.
    public int MonLimit { get; set; } = 30;
    public int ZenLimit { get; set; } = 5;
    public int SocLimit { get; set; } = 10;
    public int DecLimit { get; set; } = 20;
    public int NpcLimit { get; set; } = 5;
    public int SendBlock { get; set; } = 4000;
    public int CheckBlock { get; set; } = 10000;
    public int AvailableBlock { get; set; } = 8000;
    public int GateLoad { get; set; }
    public bool ViewHackMessage { get; set; }
    public bool ViewAdmissionFailure { get; set; }
    public int MonGenRate { get; set; } = 10;
    public int ProcessMonstersTime { get; set; } = 250;
    public int RegenMonstersTime { get; set; } = 200;
    public int ProcessMonsterInterval { get; set; } = 3;
    public bool SendCompressDataToRunGate { get; set; }
    public bool IsOldClient { get; set; } = true;

    public void RestoreDefaults()
    {
        HumLimit = 30;
        MonLimit = 10;
        ZenLimit = 5;
        SocLimit = 10;
        DecLimit = 20;
        NpcLimit = 5;
        SendBlock = 4000;
        CheckBlock = 10000;
        AvailableBlock = 8000;
        GateLoad = 0;
        ViewHackMessage = false;
        ViewAdmissionFailure = false;
        SendCompressDataToRunGate = false;
        IsOldClient = true;
        MonGenRate = 10;
        RegenMonstersTime = 200;
        ProcessMonstersTime = 250;
        ProcessMonsterInterval = 3;
    }
}

/// <summary>Adapter for the Delphi Config object and server-wide mutable settings.</summary>
public interface IServerValueSettingsHost
{
    ServerValueSettings Settings { get; }
    bool ConfirmRestoreDefaults();
    void WriteInteger(string section, string key, int value);
    void WriteString(string section, string key, string value);
    void WriteBool(string section, string key, bool value);
}

/// <summary>
/// C# port of FSrvValue.pas. Numeric and checkbox changes update the shared settings
/// immediately, while the OK button writes the same INI keys and values as Delphi.
/// </summary>
public sealed class TFrmServerValue : Form
{
    private readonly IServerValueSettingsHost host;
    private bool opened;
    private bool modified;
    private bool suppressCheckboxEvents;

    public NumericUpDown EHum { get; }
    public NumericUpDown EMon { get; }
    public NumericUpDown EZen { get; }
    public NumericUpDown ESoc { get; }
    public NumericUpDown EDec { get; }
    public NumericUpDown ENpc { get; }
    public NumericUpDown ESendBlock { get; }
    public NumericUpDown ECheckBlock { get; }
    public NumericUpDown EAvailableBlock { get; }
    public NumericUpDown EGateLoad { get; }
    public NumericUpDown EditZenMonRate { get; }
    public NumericUpDown EditZenMonTime { get; }
    public NumericUpDown EditProcessTime { get; }
    public NumericUpDown EditProcessMonsterInterval { get; }
    public CheckBox CbViewHack { get; }
    public CheckBox CkViewAdmfail { get; }
    public CheckBox CheckBoxSendCompressDataToRunGate { get; }
    public Button SaveButton { get; }

    public TFrmServerValue(IServerValueSettingsHost host)
    {
        this.host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "性能参数配置";
        ClientSize = new Size(467, 222);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;

        var schedule = new GroupBox { Text = "处理时间分配(毫秒)", Location = new Point(8, 8), Size = new Size(137, 179) };
        EHum = AddNumber(schedule, "人物处理:", 16, 16, 76, 13, int.MinValue, int.MaxValue);
        EMon = AddNumber(schedule, "怪物处理:", 16, 40, 76, 37, int.MinValue, int.MaxValue);
        EZen = AddNumber(schedule, "怪物刷新:", 16, 64, 76, 61, int.MinValue, int.MaxValue);
        ESoc = AddNumber(schedule, "数据传输:", 16, 88, 76, 85, int.MinValue, int.MaxValue);
        EDec = AddNumber(schedule, "保留处理:", 16, 112, 76, 109, int.MinValue, int.MaxValue);
        EDec.Enabled = false;
        ENpc = AddNumber(schedule, "NPC处理:", 16, 136, 76, 133, int.MinValue, int.MaxValue);
        Controls.Add(schedule);

        var gate = new GroupBox { Text = "网关数据传输", Location = new Point(152, 8), Size = new Size(169, 145) };
        ESendBlock = AddNumber(gate, "数据块大小:", 11, 16, 78, 13, 0, 4_194_304);
        ECheckBlock = AddNumber(gate, "自检数据块:", 9, 40, 78, 36, int.MinValue, int.MaxValue);
        EAvailableBlock = AddNumber(gate, "保留数据块:", 7, 64, 78, 60, int.MinValue, int.MaxValue);
        EAvailableBlock.Enabled = false;
        EGateLoad = AddNumber(gate, "负载测试:", 7, 88, 78, 84, int.MinValue, int.MaxValue);
        CheckBoxSendCompressDataToRunGate = new CheckBox { Text = "数据压缩后发送到网关", Location = new Point(8, 119), Size = new Size(145, 17) };
        gate.Controls.Add(CheckBoxSendCompressDataToRunGate);
        Controls.Add(gate);

        var monster = new GroupBox { Text = "怪物处理控制", Location = new Point(328, 8), Size = new Size(129, 145) };
        EditZenMonRate = AddNumber(monster, "刷怪倍率:", 8, 16, 68, 13, 0, 1000);
        EditZenMonTime = AddNumber(monster, "刷怪间隔:", 8, 40, 68, 37, 0, 1000);
        EditZenMonTime.Increment = 10;
        EditProcessTime = AddNumber(monster, "处理间隔:", 8, 64, 68, 61, 50, 1000);
        EditProcessTime.Increment = 10;
        EditProcessMonsterInterval = AddNumber(monster, "怪物运行:", 8, 88, 68, 85, 0, 10);
        Controls.Add(monster);

        CbViewHack = new CheckBox { Text = "显示游戏速度异常信息", Location = new Point(152, 154), AutoSize = true, Checked = true };
        CkViewAdmfail = new CheckBox { Text = "显示非法登录信息", Location = new Point(152, 171), AutoSize = true };
        Controls.Add(CbViewHack);
        Controls.Add(CkViewAdmfail);
        Controls.Add(new Label
        {
            Text = "调整的参数立即生效，在线时请确认此参数的作用再调整，\r\n乱调整将导致游戏混乱",
            ForeColor = Color.Red,
            Location = new Point(8, 191),
            Size = new Size(312, 24)
        });
        var defaults = new Button { Text = "默认设置", Location = new Point(368, 158), Size = new Size(89, 25) };
        defaults.Click += (_, _) => ButtonDefaultClick();
        Controls.Add(defaults);
        SaveButton = new Button { Text = "确定(&O)", Location = new Point(366, 190), Size = new Size(91, 25), Enabled = false, DialogResult = DialogResult.OK };
        SaveButton.Click += (_, _) => SaveSettings();
        Controls.Add(SaveButton);
        AcceptButton = SaveButton;

        ESendBlock.ValueChanged += (_, _) => ESendBlockChange();
        ECheckBlock.ValueChanged += (_, _) => ECheckBlockChange();
        EGateLoad.ValueChanged += (_, _) => EGateLoadChange();
        EHum.ValueChanged += (_, _) => EHumChange();
        EMon.ValueChanged += (_, _) => EMonChange();
        EZen.ValueChanged += (_, _) => EZenChange();
        ESoc.ValueChanged += (_, _) => ESocChange();
        ENpc.ValueChanged += (_, _) => ENpcChange();
        EAvailableBlock.ValueChanged += (_, _) => EAvailableBlockChange();
        EditZenMonRate.ValueChanged += (_, _) => EditZenMonRateChange();
        EditZenMonTime.ValueChanged += (_, _) => EditZenMonTimeChange();
        EditProcessTime.ValueChanged += (_, _) => EditProcessTimeChange();
        EditProcessMonsterInterval.ValueChanged += (_, _) => EditProcessMonsterIntervalChange();
        CbViewHack.CheckedChanged += (_, _) => CbViewHackClick();
        CkViewAdmfail.CheckedChanged += (_, _) => CkViewAdmfailClick();
        CheckBoxSendCompressDataToRunGate.CheckedChanged += (_, _) => CheckBoxSendCompressDataToRunGateClick();
    }

    public bool AdjuestServerConfig()
    {
        BeginEditSession();
        ShowDialog();
        return true;
    }

    public void BeginEditSession()
    {
        opened = false;
        RefShow();
        UnmodifyValue();
        opened = true;
    }

    public void RefShow()
    {
        var s = host.Settings;
        bool oldOpened = opened;
        opened = false;
        Set(EHum, s.HumLimit); Set(EMon, s.MonLimit); Set(EZen, s.ZenLimit); Set(ESoc, s.SocLimit);
        Set(EDec, s.DecLimit); Set(ENpc, s.NpcLimit); Set(ESendBlock, s.SendBlock); Set(ECheckBlock, s.CheckBlock);
        Set(EAvailableBlock, s.AvailableBlock); Set(EGateLoad, s.GateLoad); Set(EditZenMonRate, s.MonGenRate);
        Set(EditZenMonTime, s.RegenMonstersTime); Set(EditProcessTime, s.ProcessMonstersTime);
        Set(EditProcessMonsterInterval, s.ProcessMonsterInterval);
        suppressCheckboxEvents = true;
        CbViewHack.Checked = s.ViewHackMessage;
        CkViewAdmfail.Checked = s.ViewAdmissionFailure;
        CheckBoxSendCompressDataToRunGate.Checked = s.SendCompressDataToRunGate;
        suppressCheckboxEvents = false;
        opened = oldOpened;
    }

    public void SaveSettings()
    {
        var s = host.Settings;
        host.WriteInteger("Server", "HumLimit", s.HumLimit);
        host.WriteInteger("Server", "MonLimit", s.MonLimit);
        host.WriteInteger("Server", "ZenLimit", s.ZenLimit);
        host.WriteInteger("Server", "SocLimit", s.SocLimit);
        host.WriteInteger("Server", "DecLimit", s.DecLimit);
        host.WriteInteger("Server", "NpcLimit", s.NpcLimit);
        host.WriteInteger("Server", "SendBlock", s.SendBlock);
        host.WriteInteger("Server", "CheckBlock", s.CheckBlock);
        host.WriteInteger("Server", "GateLoad", s.GateLoad);
        host.WriteString("Server", "ViewHackMessage", s.ViewHackMessage ? "TRUE" : "FLASE");
        host.WriteString("Server", "ViewAdmissionFailure", s.ViewAdmissionFailure ? "TRUE" : "FLASE");
        host.WriteInteger("Setup", "GenMonRate", s.MonGenRate);
        host.WriteInteger("Server", "ProcessMonstersTime", s.ProcessMonstersTime);
        host.WriteInteger("Server", "RegenMonstersTime", s.RegenMonstersTime);
        host.WriteInteger("Setup", "ProcessMonsterInterval", s.ProcessMonsterInterval);
        host.WriteBool("Setup", "SendCompressDataToRunGate2", s.SendCompressDataToRunGate);
        UnmodifyValue();
    }

    public void ButtonDefaultClick()
    {
        if (!host.ConfirmRestoreDefaults()) return;
        host.Settings.RestoreDefaults();
        // Delphi writes the defaults to checkbox-backed settings directly. RefShow
        // does not route programmatic checkbox state changes through OnClick.
        RefShowWithDelphiEvents();
    }

    public void EditZenMonRateChange() { if (opened) { host.Settings.MonGenRate = Decimal.ToInt32(EditZenMonRate.Value); ModValue(); } }
    public void EditZenMonTimeChange() { if (opened) { host.Settings.RegenMonstersTime = Decimal.ToInt32(EditZenMonTime.Value); ModValue(); } }
    public void EditProcessTimeChange() { if (opened) { host.Settings.ProcessMonstersTime = Decimal.ToInt32(EditProcessTime.Value); ModValue(); } }
    public void ESendBlockChange() { if (opened) { host.Settings.SendBlock = Math.Max(10, Decimal.ToInt32(ESendBlock.Value)); ModValue(); } }
    public void ECheckBlockChange() { if (opened) { host.Settings.CheckBlock = Decimal.ToInt32(ECheckBlock.Value); ModValue(); } }
    public void EGateLoadChange() { if (opened) { host.Settings.GateLoad = Decimal.ToInt32(EGateLoad.Value); ModValue(); } }
    public void EHumChange() { if (opened) { host.Settings.HumLimit = AsUInt32Bits(Math.Min(150, Decimal.ToInt32(EHum.Value))); ModValue(); } }
    public void EMonChange() { if (opened) { host.Settings.MonLimit = AsUInt32Bits(Math.Min(150, Decimal.ToInt32(EMon.Value))); ModValue(); } }
    public void EZenChange() { if (opened) { host.Settings.ZenLimit = AsUInt32Bits(Math.Min(150, Decimal.ToInt32(EZen.Value))); ModValue(); } }
    public void ESocChange() { if (opened) { host.Settings.SocLimit = AsUInt32Bits(Math.Min(150, Decimal.ToInt32(ESoc.Value))); ModValue(); } }
    public void ENpcChange() { if (opened) { host.Settings.NpcLimit = AsUInt32Bits(Math.Min(150, Decimal.ToInt32(ENpc.Value))); ModValue(); } }
    public void EAvailableBlockChange() { if (opened) { host.Settings.AvailableBlock = Math.Max(10, Decimal.ToInt32(EAvailableBlock.Value)); ModValue(); } }
    public void CbViewHackClick() { if (opened && !suppressCheckboxEvents) { host.Settings.ViewHackMessage = CbViewHack.Checked; ModValue(); } }
    public void CkViewAdmfailClick() { if (opened && !suppressCheckboxEvents) { host.Settings.ViewAdmissionFailure = CkViewAdmfail.Checked; ModValue(); } }
    public void EditProcessMonsterIntervalChange() { if (opened) { host.Settings.ProcessMonsterInterval = Decimal.ToInt32(EditProcessMonsterInterval.Value); ModValue(); } }
    public void CheckBoxSendCompressDataToRunGateClick() { if (opened && !suppressCheckboxEvents) { host.Settings.SendCompressDataToRunGate = CheckBoxSendCompressDataToRunGate.Checked; ModValue(); } }

    private void RefShowWithDelphiEvents()
    {
        bool oldOpened = opened;
        opened = true;
        Set(EHum, host.Settings.HumLimit); Set(EMon, host.Settings.MonLimit); Set(EZen, host.Settings.ZenLimit);
        Set(ESoc, host.Settings.SocLimit); Set(EDec, host.Settings.DecLimit); Set(ENpc, host.Settings.NpcLimit);
        Set(ESendBlock, host.Settings.SendBlock); Set(ECheckBlock, host.Settings.CheckBlock); Set(EAvailableBlock, host.Settings.AvailableBlock);
        Set(EGateLoad, host.Settings.GateLoad); Set(EditZenMonRate, host.Settings.MonGenRate); Set(EditZenMonTime, host.Settings.RegenMonstersTime);
        Set(EditProcessTime, host.Settings.ProcessMonstersTime); Set(EditProcessMonsterInterval, host.Settings.ProcessMonsterInterval);
        suppressCheckboxEvents = true;
        CbViewHack.Checked = host.Settings.ViewHackMessage; CkViewAdmfail.Checked = host.Settings.ViewAdmissionFailure;
        CheckBoxSendCompressDataToRunGate.Checked = host.Settings.SendCompressDataToRunGate;
        suppressCheckboxEvents = false;
        opened = oldOpened;
    }

    private void ModValue() { modified = true; SaveButton.Enabled = true; }
    private void UnmodifyValue() { modified = false; SaveButton.Enabled = false; }
    public bool IsModified => modified;

    private static void Set(NumericUpDown control, int value)
    {
        decimal clamped = Math.Clamp((decimal)value, control.Minimum, control.Maximum);
        control.Value = clamped;
    }

    // Delphi assigns the signed Int32 result of Min to a LongWord global. Keep
    // the low 32 bits in this C# settings projection when the input is negative.
    private static int AsUInt32Bits(int value) => unchecked((int)(uint)value);

    private static NumericUpDown AddNumber(Control parent, string label, int lx, int ly, int nx, int ny, int min, int max)
    {
        parent.Controls.Add(new Label { Text = label, Location = new Point(lx, ly), AutoSize = true });
        var number = new NumericUpDown
        {
            Location = new Point(nx, ny),
            Size = new Size(55, 21),
            Minimum = min,
            Maximum = max,
            ThousandsSeparator = false
        };
        parent.Controls.Add(number);
        return number;
    }
}
