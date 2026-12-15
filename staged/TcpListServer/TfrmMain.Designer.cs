#nullable enable

using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.TcpListServer;

public sealed partial class TfrmMain
{
    private IContainer? components = null;
    private Label Label1 = null!;
    private Label Label2 = null!;
    private Label Label3 = null!;
    private TextBox edtServerPort = null!;
    private TextBox edtMaxSilenceTime = null!;
    private Button btnRunStop = null!;
    private CheckBox chkShowLog = null!;
    private CheckBox chkAutoRun = null!;
    private TabControl PageControl = null!;
    private TabPage tsLog = null!;
    private RichTextBox mmoLog = null!;
    private TabPage tsListFiel = null!;
    private Label lblListDir = null!;
    private Label Label4 = null!;
    private Label Label5 = null!;
    private ListView lvServerList = null!;
    private ColumnHeader ColumnNumber = null!;
    private ColumnHeader ColumnFileName = null!;
    private ColumnHeader ColumnReadTime = null!;
    private ColumnHeader ColumnMd5 = null!;
    private TextBox edtListDir = null!;
    private Button btnReadList = null!;
    private CheckBox chkAutoRead = null!;
    private NumericUpDown seReadInterval = null!;
    private Button btnOpenDir = null!;
    private System.Windows.Forms.Timer tmrAutoRead = null!;

    private void InitializeComponent()
    {
        this.components = new Container();
        this.Label1 = new Label();
        this.Label2 = new Label();
        this.Label3 = new Label();
        this.edtServerPort = new TextBox();
        this.edtMaxSilenceTime = new TextBox();
        this.btnRunStop = new Button();
        this.chkShowLog = new CheckBox();
        this.chkAutoRun = new CheckBox();
        this.PageControl = new TabControl();
        this.tsLog = new TabPage();
        this.mmoLog = new RichTextBox();
        this.tsListFiel = new TabPage();
        this.lblListDir = new Label();
        this.Label4 = new Label();
        this.Label5 = new Label();
        this.lvServerList = new ListView();
        this.ColumnNumber = new ColumnHeader();
        this.ColumnFileName = new ColumnHeader();
        this.ColumnReadTime = new ColumnHeader();
        this.ColumnMd5 = new ColumnHeader();
        this.edtListDir = new TextBox();
        this.btnReadList = new Button();
        this.chkAutoRead = new CheckBox();
        this.seReadInterval = new NumericUpDown();
        this.btnOpenDir = new Button();
        this.tmrAutoRead = new System.Windows.Forms.Timer(this.components);
        this.PageControl.SuspendLayout();
        this.tsLog.SuspendLayout();
        this.tsListFiel.SuspendLayout();
        ((ISupportInitialize)this.seReadInterval).BeginInit();
        this.SuspendLayout();
        // 
        // Label1
        // 
        this.Label1.AutoSize = false;
        this.Label1.Location = new Point(16, 16);
        this.Label1.Name = "Label1";
        this.Label1.Size = new Size(65, 15);
        this.Label1.TabIndex = 0;
        this.Label1.Text = "服务器端口";
        // 
        // Label2
        // 
        this.Label2.AutoSize = false;
        this.Label2.Location = new Point(144, 15);
        this.Label2.Name = "Label2";
        this.Label2.Size = new Size(65, 15);
        this.Label2.TabIndex = 0;
        this.Label2.Text = "空连接超时";
        // 
        // Label3
        // 
        this.Label3.AutoSize = false;
        this.Label3.Location = new Point(247, 14);
        this.Label3.Name = "Label3";
        this.Label3.Size = new Size(13, 15);
        this.Label3.TabIndex = 0;
        this.Label3.Text = "秒";
        // 
        // edtServerPort
        // 
        this.edtServerPort.Location = new Point(87, 12);
        this.edtServerPort.Name = "edtServerPort";
        this.edtServerPort.Size = new Size(42, 23);
        this.edtServerPort.TabIndex = 0;
        this.edtServerPort.Text = "1923";
        // 
        // edtMaxSilenceTime
        // 
        this.edtMaxSilenceTime.Location = new Point(215, 11);
        this.edtMaxSilenceTime.Name = "edtMaxSilenceTime";
        this.edtMaxSilenceTime.Size = new Size(26, 23);
        this.edtMaxSilenceTime.TabIndex = 1;
        this.edtMaxSilenceTime.Text = "5";
        // 
        // btnRunStop
        // 
        this.btnRunStop.Location = new Point(266, 8);
        this.btnRunStop.Name = "btnRunStop";
        this.btnRunStop.Size = new Size(75, 25);
        this.btnRunStop.TabIndex = 2;
        this.btnRunStop.Text = "运行";
        this.btnRunStop.UseVisualStyleBackColor = true;
        // 
        // chkShowLog
        // 
        this.chkShowLog.Location = new Point(378, 12);
        this.chkShowLog.Name = "chkShowLog";
        this.chkShowLog.Size = new Size(81, 17);
        this.chkShowLog.TabIndex = 3;
        this.chkShowLog.Text = "显示日志";
        this.chkShowLog.UseVisualStyleBackColor = true;
        // 
        // chkAutoRun
        // 
        this.chkAutoRun.Location = new Point(465, 12);
        this.chkAutoRun.Name = "chkAutoRun";
        this.chkAutoRun.Size = new Size(106, 17);
        this.chkAutoRun.TabIndex = 4;
        this.chkAutoRun.Text = "开机自动运行";
        this.chkAutoRun.UseVisualStyleBackColor = true;
        // 
        // PageControl
        // 
        this.PageControl.Controls.Add(this.tsLog);
        this.PageControl.Controls.Add(this.tsListFiel);
        this.PageControl.Location = new Point(8, 48);
        this.PageControl.Name = "PageControl";
        this.PageControl.SelectedIndex = 1;
        this.PageControl.Size = new Size(561, 403);
        this.PageControl.TabIndex = 5;
        // 
        // tsLog
        // 
        this.tsLog.Controls.Add(this.mmoLog);
        this.tsLog.Location = new Point(4, 24);
        this.tsLog.Name = "tsLog";
        this.tsLog.Padding = new Padding(3);
        this.tsLog.Size = new Size(553, 375);
        this.tsLog.TabIndex = 0;
        this.tsLog.Text = "日志显示";
        this.tsLog.UseVisualStyleBackColor = true;
        // 
        // mmoLog
        // 
        this.mmoLog.Location = new Point(3, 3);
        this.mmoLog.Name = "mmoLog";
        this.mmoLog.Size = new Size(547, 366);
        this.mmoLog.TabIndex = 0;
        this.mmoLog.Text = "";
        // 
        // tsListFiel
        // 
        this.tsListFiel.Controls.Add(this.lblListDir);
        this.tsListFiel.Controls.Add(this.Label4);
        this.tsListFiel.Controls.Add(this.Label5);
        this.tsListFiel.Controls.Add(this.lvServerList);
        this.tsListFiel.Controls.Add(this.edtListDir);
        this.tsListFiel.Controls.Add(this.btnReadList);
        this.tsListFiel.Controls.Add(this.chkAutoRead);
        this.tsListFiel.Controls.Add(this.seReadInterval);
        this.tsListFiel.Controls.Add(this.btnOpenDir);
        this.tsListFiel.Location = new Point(4, 24);
        this.tsListFiel.Name = "tsListFiel";
        this.tsListFiel.Padding = new Padding(3);
        this.tsListFiel.Size = new Size(553, 375);
        this.tsListFiel.TabIndex = 1;
        this.tsListFiel.Text = "列表文件";
        this.tsListFiel.UseVisualStyleBackColor = true;
        // 
        // lblListDir
        // 
        this.lblListDir.AutoSize = false;
        this.lblListDir.Location = new Point(8, 8);
        this.lblListDir.Name = "lblListDir";
        this.lblListDir.Size = new Size(52, 15);
        this.lblListDir.TabIndex = 0;
        this.lblListDir.Text = "列表目录";
        // 
        // Label4
        // 
        this.Label4.AutoSize = false;
        this.Label4.Location = new Point(444, 8);
        this.Label4.Name = "Label4";
        this.Label4.Size = new Size(26, 15);
        this.Label4.TabIndex = 0;
        this.Label4.Text = "间隔";
        // 
        // Label5
        // 
        this.Label5.AutoSize = false;
        this.Label5.Location = new Point(537, 8);
        this.Label5.Name = "Label5";
        this.Label5.Size = new Size(13, 15);
        this.Label5.TabIndex = 0;
        this.Label5.Text = "秒";
        // 
        // lvServerList
        // 
        this.lvServerList.Columns.AddRange(new ColumnHeader[] {
            this.ColumnNumber,
            this.ColumnFileName,
            this.ColumnReadTime,
            this.ColumnMd5});
        this.lvServerList.FullRowSelect = true;
        this.lvServerList.HideSelection = false;
        this.lvServerList.Location = new Point(3, 40);
        this.lvServerList.Name = "lvServerList";
        this.lvServerList.OwnerDraw = false;
        this.lvServerList.LabelEdit = false;
        this.lvServerList.Size = new Size(547, 330);
        this.lvServerList.TabIndex = 0;
        this.lvServerList.UseCompatibleStateImageBehavior = false;
        this.lvServerList.View = View.Details;
        this.lvServerList.VirtualMode = true;
        // 
        // ColumnNumber
        // 
        this.ColumnNumber.Text = "#";
        this.ColumnNumber.Width = 50;
        // 
        // ColumnFileName
        // 
        this.ColumnFileName.Text = "列表文件";
        this.ColumnFileName.Width = 140;
        // 
        // ColumnReadTime
        // 
        this.ColumnReadTime.Text = "读取时间";
        this.ColumnReadTime.Width = 120;
        // 
        // ColumnMd5
        // 
        this.ColumnMd5.Text = "MD5";
        this.ColumnMd5.Width = 220;
        // 
        // edtListDir
        // 
        this.edtListDir.Enabled = false;
        this.edtListDir.Location = new Point(66, 3);
        this.edtListDir.Name = "edtListDir";
        this.edtListDir.ReadOnly = true;
        this.edtListDir.Size = new Size(95, 23);
        this.edtListDir.TabIndex = 1;
        this.edtListDir.Text = "列表目录";
        // 
        // btnReadList
        // 
        this.btnReadList.Location = new Point(167, 2);
        this.btnReadList.Name = "btnReadList";
        this.btnReadList.Size = new Size(75, 25);
        this.btnReadList.TabIndex = 2;
        this.btnReadList.Text = "读取列表";
        this.btnReadList.UseVisualStyleBackColor = true;
        // 
        // chkAutoRead
        // 
        this.chkAutoRead.Location = new Point(365, 7);
        this.chkAutoRead.Name = "chkAutoRead";
        this.chkAutoRead.Size = new Size(73, 17);
        this.chkAutoRead.TabIndex = 3;
        this.chkAutoRead.Text = "自动读取";
        this.chkAutoRead.UseVisualStyleBackColor = true;
        // 
        // seReadInterval
        // 
        this.seReadInterval.Location = new Point(476, 4);
        this.seReadInterval.Maximum = 600;
        this.seReadInterval.Minimum = 15;
        this.seReadInterval.Name = "seReadInterval";
        this.seReadInterval.Size = new Size(58, 24);
        this.seReadInterval.TabIndex = 4;
        this.seReadInterval.Value = 15;
        // 
        // btnOpenDir
        // 
        this.btnOpenDir.Location = new Point(248, 2);
        this.btnOpenDir.Name = "btnOpenDir";
        this.btnOpenDir.Size = new Size(75, 25);
        this.btnOpenDir.TabIndex = 5;
        this.btnOpenDir.Text = "打开目录";
        this.btnOpenDir.UseVisualStyleBackColor = true;
        // 
        // tmrAutoRead
        // 
        this.tmrAutoRead.Interval = 15000;
        // 
        // TfrmMain
        // 
        this.AutoScaleMode = AutoScaleMode.None;
        this.BackColor = SystemColors.Control;
        this.ClientSize = new Size(581, 459);
        this.Controls.Add(this.Label1);
        this.Controls.Add(this.Label2);
        this.Controls.Add(this.Label3);
        this.Controls.Add(this.edtServerPort);
        this.Controls.Add(this.edtMaxSilenceTime);
        this.Controls.Add(this.btnRunStop);
        this.Controls.Add(this.chkShowLog);
        this.Controls.Add(this.chkAutoRun);
        this.Controls.Add(this.PageControl);
        this.Font = new Font("Segoe UI", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this.FormBorderStyle = FormBorderStyle.FixedSingle;
        this.MaximizeBox = false;
        this.MinimizeBox = true;
        this.Name = "frmMain";
        this.StartPosition = FormStartPosition.WindowsDefaultLocation;
        this.Text = "GxxM2配置列表服务器";
        this.PageControl.ResumeLayout(false);
        this.tsLog.ResumeLayout(false);
        this.tsListFiel.ResumeLayout(false);
        ((ISupportInitialize)this.seReadInterval).EndInit();
        this.ResumeLayout(false);
        this.PerformLayout();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) components?.Dispose();
        base.Dispose(disposing);
    }
}
