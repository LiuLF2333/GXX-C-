#nullable enable

using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

public sealed partial class DbServerSettingForm
{
    private TabControl _pageControl = null!;
    private TabPage _basicTab = null!;
    private GroupBox _basicGroup = null!;
    private GroupBox _otherGroup = null!;
    private Label _createNameLabel = null!;
    private Label _deleteLevelLabel = null!;
    private Label _newNameFilterLabel = null!;
    private Label _rankingFilterLabel = null!;
    private Button _buttonOk = null!;
    private Button _buttonCancel = null!;

    private void InitializeComponent()
    {
        this._pageControl = new TabControl();
        this._basicTab = new TabPage();
        this._basicGroup = new GroupBox();
        this._otherGroup = new GroupBox();
        this._denyChrName = new CheckBox();
        this._canCreateHuman = new CheckBox();
        this._canDeleteHuman = new CheckBox();
        this._canGetBackDeleteHuman = new CheckBox();
        this._forbidNumberName = new CheckBox();
        this._forbidLetterName = new CheckBox();
        this._canRanking = new CheckBox();
        this._useActiveRunGage = new CheckBox();
        this._showBlockIpLog = new CheckBox();
        this._createNameCount = new NumericUpDown();
        this._deleteLevel = new NumericUpDown();
        this._newHumanFilters = new TextBox();
        this._rankingFilters = new TextBox();
        this._createNameLabel = new Label();
        this._deleteLevelLabel = new Label();
        this._newNameFilterLabel = new Label();
        this._rankingFilterLabel = new Label();
        this._buttonOk = new Button();
        this._buttonCancel = new Button();
        ((System.ComponentModel.ISupportInitialize)this._createNameCount).BeginInit();
        ((System.ComponentModel.ISupportInitialize)this._deleteLevel).BeginInit();
        this._pageControl.SuspendLayout();
        this._basicTab.SuspendLayout();
        this._basicGroup.SuspendLayout();
        this._otherGroup.SuspendLayout();
        this.SuspendLayout();

        this._pageControl.Location = new Point(8, 8);
        this._pageControl.Name = "PageControl1";
        this._pageControl.Size = new Size(721, 441);
        this._pageControl.TabIndex = 1;
        this._pageControl.Controls.Add(this._basicTab);

        this._basicTab.Name = "TabSheet1";
        this._basicTab.Text = "基本设置";
        this._basicTab.UseVisualStyleBackColor = true;
        this._basicTab.Controls.Add(this._basicGroup);
        this._basicTab.Controls.Add(this._otherGroup);

        this._basicGroup.Location = new Point(8, 5);
        this._basicGroup.Name = "GroupBox1";
        this._basicGroup.Size = new Size(345, 404);
        this._basicGroup.TabIndex = 0;
        this._basicGroup.TabStop = false;
        this._basicGroup.Text = "基本设置";
        this._basicGroup.Controls.Add(this._createNameLabel);
        this._basicGroup.Controls.Add(this._deleteLevelLabel);
        this._basicGroup.Controls.Add(this._newNameFilterLabel);
        this._basicGroup.Controls.Add(this._denyChrName);
        this._basicGroup.Controls.Add(this._canDeleteHuman);
        this._basicGroup.Controls.Add(this._createNameCount);
        this._basicGroup.Controls.Add(this._canCreateHuman);
        this._basicGroup.Controls.Add(this._canGetBackDeleteHuman);
        this._basicGroup.Controls.Add(this._deleteLevel);
        this._basicGroup.Controls.Add(this._forbidNumberName);
        this._basicGroup.Controls.Add(this._forbidLetterName);
        this._basicGroup.Controls.Add(this._newHumanFilters);

        ConfigureLabel(this._createNameLabel, "Label1", "允许创建角色数", 12, 136, 84, 12);
        ConfigureLabel(this._deleteLevelLabel, "Label2", "以上级别不允许被删除", 192, 38, 120, 12);
        ConfigureLabel(this._newNameFilterLabel, "Label3", "禁止建立包含以下字符的人物名(一行一个)", 12, 160, 240, 12);

        ConfigureCheckBox(this._denyChrName, "CheckBoxDenyChrName", "允许特殊字符创建人物", 12, 76, 145, 17, 0);
        ConfigureCheckBox(this._canDeleteHuman, "CheckBoxCanDeleteHuman", "允许删除人物", 12, 36, 92, 17, 1);
        ConfigureCheckBox(this._canCreateHuman, "CheckBoxCanCreateHuman", "允许建立新人物", 12, 16, 108, 17, 3);
        ConfigureCheckBox(this._canGetBackDeleteHuman, "CheckBoxCanGetBackDeleteHuman", "允许找回删除人物", 12, 56, 116, 17, 4);
        ConfigureCheckBox(this._forbidNumberName, "CheckBoxForbidNumberName", "禁止建立包含数字的人物名", 12, 96, 173, 17, 6);
        ConfigureCheckBox(this._forbidLetterName, "CheckBoxForbidLetterName", "禁止建立全英文人物名", 12, 116, 141, 17, 7);

        ConfigureSpin(this._createNameCount, "EditCreateChrNameCount", 104, 134, 57, 21, 1, 20, 2, 2);
        ConfigureSpin(this._deleteLevel, "EditCanDeleteHumanLowLevel", 136, 32, 49, 21,
            int.MinValue, int.MaxValue, 0, 5);

        this._newHumanFilters.Name = "MemoFilterNewHumanName";
        this._newHumanFilters.Location = new Point(16, 176);
        this._newHumanFilters.Size = new Size(233, 218);
        this._newHumanFilters.Multiline = true;
        this._newHumanFilters.ScrollBars = ScrollBars.Both;
        this._newHumanFilters.AcceptsReturn = true;
        this._newHumanFilters.AcceptsTab = false;
        this._newHumanFilters.WordWrap = true;
        this._newHumanFilters.TabIndex = 8;

        this._otherGroup.Location = new Point(360, 5);
        this._otherGroup.Name = "GroupBox2";
        this._otherGroup.Size = new Size(345, 403);
        this._otherGroup.TabIndex = 1;
        this._otherGroup.TabStop = false;
        this._otherGroup.Text = "其他设置";
        this._otherGroup.Controls.Add(this._rankingFilterLabel);
        this._otherGroup.Controls.Add(this._canRanking);
        this._otherGroup.Controls.Add(this._rankingFilters);
        this._otherGroup.Controls.Add(this._useActiveRunGage);
        this._otherGroup.Controls.Add(this._showBlockIpLog);

        ConfigureLabel(this._rankingFilterLabel, "Label4", "禁止包含以下字符的人物名进入排行榜(一行一个)", 12, 157, 276, 12);
        ConfigureCheckBox(this._canRanking, "CheckBoxRanking", "开启排行榜", 12, 136, 81, 17, 0);
        ConfigureCheckBox(this._useActiveRunGage, "chkUseActiveRunGage", "只分配可连接的游戏网关给客户端", 8, 16, 209, 17, 2);
        ConfigureCheckBox(this._showBlockIpLog, "chkShowBlockIPLog", "显示非法请求内部端口日志", 8, 34, 169, 17, 3);
        this._rankingFilters.Name = "MemoFilterRankingName";
        this._rankingFilters.Location = new Point(8, 176);
        this._rankingFilters.Size = new Size(233, 218);
        this._rankingFilters.Multiline = true;
        this._rankingFilters.ScrollBars = ScrollBars.Both;
        this._rankingFilters.AcceptsReturn = true;
        this._rankingFilters.AcceptsTab = false;
        this._rankingFilters.WordWrap = true;
        this._rankingFilters.TabIndex = 1;

        this._buttonOk.Name = "ButtonOK";
        this._buttonOk.Text = "确定(&O)";
        this._buttonOk.Location = new Point(558, 456);
        this._buttonOk.Size = new Size(75, 25);
        this._buttonOk.TabIndex = 0;
        this._buttonOk.DialogResult = DialogResult.OK;
        this._buttonOk.UseVisualStyleBackColor = true;

        this._buttonCancel.Name = "Button1";
        this._buttonCancel.Text = "取消(&C)";
        this._buttonCancel.Location = new Point(654, 456);
        this._buttonCancel.Size = new Size(75, 25);
        this._buttonCancel.TabIndex = 2;
        this._buttonCancel.DialogResult = DialogResult.Cancel;
        this._buttonCancel.UseVisualStyleBackColor = true;

        this.AutoScaleMode = AutoScaleMode.None;
        this.BackColor = SystemColors.Control;
        this.ClientSize = new Size(737, 490);
        this.Controls.Add(this._pageControl);
        this.Controls.Add(this._buttonOk);
        this.Controls.Add(this._buttonCancel);
        this.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this.FormBorderStyle = FormBorderStyle.FixedDialog;
        this.MaximizeBox = false;
        this.MinimizeBox = false;
        this.Name = "FrmSetting";
        this.StartPosition = FormStartPosition.CenterParent;
        this.Text = "基本设置";
        ((System.ComponentModel.ISupportInitialize)this._createNameCount).EndInit();
        ((System.ComponentModel.ISupportInitialize)this._deleteLevel).EndInit();
        this._otherGroup.ResumeLayout(false);
        this._otherGroup.PerformLayout();
        this._basicGroup.ResumeLayout(false);
        this._basicGroup.PerformLayout();
        this._basicTab.ResumeLayout(false);
        this._pageControl.ResumeLayout(false);
        this.ResumeLayout(false);
    }

    private static void ConfigureLabel(Label label, string name, string text, int left, int top, int width, int height)
    {
        label.Name = name;
        label.Text = text;
        label.Location = new Point(left, top);
        label.Size = new Size(width, height);
        label.TabIndex = 0;
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.AutoSize = false;
    }

    private static void ConfigureCheckBox(CheckBox check, string name, string text,
        int left, int top, int width, int height, int tabIndex)
    {
        check.Name = name;
        check.Text = text;
        check.Location = new Point(left, top);
        check.Size = new Size(width, height);
        check.TabIndex = tabIndex;
        check.UseVisualStyleBackColor = true;
    }

    private static void ConfigureSpin(NumericUpDown spin, string name, int left, int top,
        int width, int height, decimal minimum, decimal maximum, decimal value, int tabIndex)
    {
        spin.Name = name;
        spin.Location = new Point(left, top);
        spin.Size = new Size(width, height);
        spin.Minimum = minimum;
        spin.Maximum = maximum;
        spin.DecimalPlaces = 0;
        spin.Value = Math.Clamp(value, minimum, maximum);
        spin.TabIndex = tabIndex;
    }
}
