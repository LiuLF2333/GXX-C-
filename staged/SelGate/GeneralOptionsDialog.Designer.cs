#nullable enable

using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.SelGate;

internal sealed partial class GeneralOptionsDialog
{
    private IContainer? components = null;
    private GroupBox _gatewayGroup = null!;
    private Label _indexLabel = null!;
    private Label _serverAddressLabel = null!;
    private Label _serverPortLabel = null!;
    private Label _gatePortLabel = null!;
    private Label _titleLabel = null!;
    private Label _logLevelLabel = null!;
    private NumericUpDown _count = null!;
    private NumericUpDown _index = null!;
    private TextBox _address = null!;
    private TextBox _serverPort = null!;
    private TextBox _gatePort = null!;
    private TextBox _title = null!;
    private TrackBar _logLevel = null!;
    private Button _save = null!;
    private ToolTip _toolTip = null!;

    private void InitializeComponent()
    {
        components = new Container();
        _gatewayGroup = new GroupBox();
        _indexLabel = new Label();
        _serverAddressLabel = new Label();
        _serverPortLabel = new Label();
        _gatePortLabel = new Label();
        _titleLabel = new Label();
        _logLevelLabel = new Label();
        _count = new NumericUpDown();
        _index = new NumericUpDown();
        _address = new TextBox();
        _serverPort = new TextBox();
        _gatePort = new TextBox();
        _title = new TextBox();
        _logLevel = new TrackBar();
        _save = new Button();
        _toolTip = new ToolTip(components);
        ((ISupportInitialize)_count).BeginInit();
        ((ISupportInitialize)_index).BeginInit();
        ((ISupportInitialize)_logLevel).BeginInit();
        _gatewayGroup.SuspendLayout();
        SuspendLayout();

        _gatewayGroup.Name = "GroupBox1";
        _gatewayGroup.Text = "网关数量:         ";
        _gatewayGroup.Location = new Point(8, 8);
        _gatewayGroup.Size = new Size(205, 129);
        _gatewayGroup.TabIndex = 3;
        _gatewayGroup.TabStop = false;

        _indexLabel.Name = "Label2";
        _indexLabel.Text = "选择编号:          编辑网关设置";
        _indexLabel.Location = new Point(8, 26);
        _indexLabel.Size = new Size(186, 12);
        _indexLabel.TabIndex = 0;

        _serverAddressLabel.Name = "LabelServerIPaddr";
        _serverAddressLabel.Text = "服务器地址:";
        _serverAddressLabel.Location = new Point(7, 52);
        _serverAddressLabel.Size = new Size(66, 12);
        _serverAddressLabel.TabIndex = 1;

        _serverPortLabel.Name = "LabelServerPort";
        _serverPortLabel.Text = "服务器端口:";
        _serverPortLabel.Location = new Point(7, 76);
        _serverPortLabel.Size = new Size(66, 12);
        _serverPortLabel.TabIndex = 2;

        _gatePortLabel.Name = "LabelGatePort";
        _gatePortLabel.Text = "网关端口:";
        _gatePortLabel.Location = new Point(8, 100);
        _gatePortLabel.Size = new Size(54, 12);
        _gatePortLabel.TabIndex = 3;

        _index.Name = "speGateIdx";
        _index.Location = new Point(72, 22);
        _index.Size = new Size(41, 21);
        _index.Minimum = 1;
        _index.Maximum = 8;
        _index.Value = 1;
        _index.ReadOnly = true;
        _index.TabIndex = 3;

        _address.Name = "EditServerIPaddr";
        _address.Text = "127.0.0.1";
        _address.Location = new Point(72, 48);
        _address.Size = new Size(121, 20);
        _address.MaxLength = 15;
        _address.AutoSize = false;
        _address.TabIndex = 0;

        _serverPort.Name = "EditServerPort";
        _serverPort.Text = "5000";
        _serverPort.Location = new Point(72, 72);
        _serverPort.Size = new Size(33, 20);
        _serverPort.MaxLength = 5;
        _serverPort.AutoSize = false;
        _serverPort.TabIndex = 1;

        _gatePort.Name = "EditGatePort";
        _gatePort.Text = "7200";
        _gatePort.Location = new Point(72, 96);
        _gatePort.Size = new Size(33, 20);
        _gatePort.MaxLength = 5;
        _gatePort.AutoSize = false;
        _gatePort.TabIndex = 2;

        _titleLabel.Name = "Label1";
        _titleLabel.Text = "标题:";
        _titleLabel.Location = new Point(224, 14);
        _titleLabel.Size = new Size(30, 12);
        _titleLabel.TabIndex = 4;

        _title.Name = "EditTitle";
        _title.Text = "LegendGame";
        _title.Location = new Point(256, 10);
        _title.Size = new Size(113, 20);
        _title.MaxLength = 255;
        _title.AutoSize = false;
        _title.TabIndex = 1;

        _logLevelLabel.Name = "labShowLogLevel";
        _logLevelLabel.Text = "显示日志等级: 0";
        _logLevelLabel.Location = new Point(224, 42);
        _logLevelLabel.Size = new Size(90, 12);
        _logLevelLabel.TabIndex = 2;

        _logLevel.Name = "TrackBarLogLevel";
        _logLevel.Location = new Point(219, 56);
        _logLevel.Size = new Size(157, 25);
        _logLevel.Minimum = 0;
        _logLevel.Maximum = 10;
        _logLevel.TickFrequency = 1;
        _logLevel.TickStyle = TickStyle.None;
        _logLevel.AutoSize = false;
        _logLevel.Height = 25;
        _logLevel.TabIndex = 2;

        _count.Name = "speGateCount";
        _count.Location = new Point(80, 5);
        _count.Size = new Size(41, 21);
        _count.Minimum = 1;
        _count.Maximum = 8;
        _count.Value = 1;
        _count.ReadOnly = true;
        _count.TabIndex = 4;

        _save.Name = "btnSave";
        _save.Text = "确定(&O)";
        _save.Location = new Point(296, 112);
        _save.Size = new Size(74, 26);
        _save.TabIndex = 0;
        _save.DialogResult = DialogResult.OK;
        _save.UseVisualStyleBackColor = true;

        _toolTip.SetToolTip(_save, "保存当前设置，网络设置于下一次服务器时生效。");
        _toolTip.SetToolTip(_title, "程序标题上显示的名称，此名称只用于显示，暂时不做其它用途。");
        _toolTip.SetToolTip(_logLevel, "程序运行日志显示详细等级。");
        _toolTip.SetToolTip(_address, "IDS服务器的IP地址，如果是单机运行服务器端的，一般就用 127.0.0.1。");
        _toolTip.SetToolTip(_serverPort, "游戏服务器(M2)的端口，标准为 5000。");
        _toolTip.SetToolTip(_gatePort, "网关对外开放的端口号，标准为 7200。");

        _gatewayGroup.Controls.AddRange(new Control[]
        {
            _indexLabel, _serverAddressLabel, _serverPortLabel, _gatePortLabel,
            _index, _address, _serverPort, _gatePort
        });
        Controls.AddRange(new Control[] { _gatewayGroup, _count, _titleLabel, _title, _logLevelLabel, _logLevel, _save });
        AcceptButton = _save;
        Name = "frmGeneralConfig";
        Text = "基本参数 (网络设置需启动生效)";
        ClientSize = new Size(378, 146);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.Sizable;
        AutoScaleMode = AutoScaleMode.None;
        _gatewayGroup.ResumeLayout(false);
        _gatewayGroup.PerformLayout();
        ((ISupportInitialize)_count).EndInit();
        ((ISupportInitialize)_index).EndInit();
        ((ISupportInitialize)_logLevel).EndInit();
        ResumeLayout(false);
        PerformLayout();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) components?.Dispose();
        base.Dispose(disposing);
    }
}
