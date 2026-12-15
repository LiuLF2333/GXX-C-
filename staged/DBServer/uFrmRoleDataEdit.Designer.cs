#nullable enable

using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

public sealed partial class RoleDataEditForm
{
    private void InitializeComponent()
    {
        _pages = new TabControl();
        _saveButton = new Button();
        _exportButton = new Button();
        _importButton = new Button();
        _warningLabel = new Label();
        _attributesGroup = new GroupBox();
        _basePage = new TabPage("普通") { Name = "tsBase" };
        _infoPage = new TabPage("信息") { Name = "tsInfo" };
        _magicPage = new TabPage("技能") { Name = "tsMagic", Padding = new Padding(6) };
        _equipmentPage = new TabPage("装备") { Name = "tsUserItem", Padding = new Padding(6) };
        _titlePage = new TabPage("称号") { Name = "tsFenghao", Padding = new Padding(6) };
        _storagePage = new TabPage("仓库") { Name = "tsSorage", Padding = new Padding(6) };
        _uPage = new TabPage("U变量") { Name = "tsVarU", Padding = new Padding(6) };
        _tPage = new TabPage("T变量") { Name = "tsVarT", Padding = new Padding(6) };

        SuspendLayout();

        _pages.Name = "PageControl";
        _pages.Location = new Point(9, 8);
        _pages.Size = new Size(504, 328);
        _pages.TabIndex = 0;
        _pages.SelectedIndex = 0;
        _pages.TabPages.AddRange(new[] { _basePage, _infoPage, _magicPage, _equipmentPage, _titlePage, _storagePage, _uPage, _tPage });

        _attributesGroup.Name = "GroupBox6";
        _attributesGroup.Text = "属性点";
        _attributesGroup.Location = new Point(162, 4);
        _attributesGroup.Size = new Size(195, 163);
        _attributesGroup.TabIndex = 8;
        _infoPage.Controls.Add(_attributesGroup);

        _saveButton.Name = "ButtonSaveData";
        _saveButton.Text = "保存修改(&S)";
        _saveButton.Location = new Point(8, 346);
        _saveButton.Size = new Size(81, 25);
        _saveButton.TabIndex = 1;
        _saveButton.Click += SaveClicked;

        _exportButton.Name = "ButtonExportData";
        _exportButton.Text = "导出数据(&E)";
        _exportButton.Location = new Point(95, 346);
        _exportButton.Size = new Size(81, 25);
        _exportButton.TabIndex = 2;
        _exportButton.Click += ExportClicked;

        _importButton.Name = "ButtonImportData";
        _importButton.Text = "导入数据(&I)";
        _importButton.Location = new Point(182, 346);
        _importButton.Size = new Size(81, 25);
        _importButton.TabIndex = 3;
        _importButton.Click += ImportClicked;

        _warningLabel.Name = "lbl11111";
        _warningLabel.Text = "修改时角色不能在线，否则数据回档或出错！";
        _warningLabel.ForeColor = Color.Red;
        _warningLabel.AutoSize = false;
        _warningLabel.Location = new Point(275, 353);
        _warningLabel.Size = new Size(240, 12);
        _warningLabel.TabIndex = 4;

        Controls.Add(_pages);
        Controls.Add(_saveButton);
        Controls.Add(_exportButton);
        Controls.Add(_importButton);
        Controls.Add(_warningLabel);
        Name = "FrmRoleDataEdit";
        Text = "编辑人物数据";
        ClientSize = new Size(522, 380);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoScaleMode = AutoScaleMode.Font;
        ResumeLayout(false);
    }
}
