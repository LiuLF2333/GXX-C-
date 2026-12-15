#nullable enable

using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LoginSrv;

[System.ComponentModel.DesignerCategory("Form")]
public sealed partial class FrmFindUserIdForm
{
    private DataGridView _idGrid = null!;
    private Panel Panel1 = null!;
    private Label Label1 = null!;
    private TextBox _accountSearch = null!;
    private Button _findButton = null!;
    private Button _serverAddressButton = null!;
    private Button _editButton = null!;
    private Button _addButton = null!;

    private void InitializeComponent()
    {
        this._idGrid = new DataGridView();
        this.Panel1 = new Panel();
        this.Label1 = new Label();
        this._accountSearch = new TextBox();
        this._findButton = new Button();
        this._serverAddressButton = new Button();
        this._editButton = new Button();
        this._addButton = new Button();
        ((System.ComponentModel.ISupportInitialize)this._idGrid).BeginInit();
        this.Panel1.SuspendLayout();
        this.SuspendLayout();

        this._idGrid.AllowUserToAddRows = false;
        this._idGrid.AllowUserToDeleteRows = false;
        this._idGrid.AllowUserToResizeRows = false;
        this._idGrid.AllowUserToResizeColumns = true;
        this._idGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        this._idGrid.BackgroundColor = SystemColors.Window;
        this._idGrid.BorderStyle = BorderStyle.Fixed3D;
        this._idGrid.CellBorderStyle = DataGridViewCellBorderStyle.Single;
        this._idGrid.ColumnHeadersHeight = 20;
        this._idGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        this._idGrid.Columns.AddRange(new DataGridViewColumn[]
        {
            MakeColumn("AccountName", "帐号", 88),
            MakeColumn("Password", "密码", 88),
            MakeColumn("UserName", "用户名称", 71),
            MakeColumn("IDCard", "身份证号", 91),
            MakeColumn("BirthDay", "生日", 89),
            MakeColumn("Questions1", "问题一", 240),
            MakeColumn("Answers1", "答案一", 240),
            MakeColumn("Questions2", "问题二", 240),
            MakeColumn("Answers2", "答案二", 240),
            MakeColumn("Phone", "电话", 83),
            MakeColumn("MobilePhone", "移动电话", 90),
            MakeColumn("Memo", "备注信息", 72),
            MakeColumn("CreateDate", "创建时间", 76),
            MakeColumn("LoginDate", "最后登录时间", 240),
            MakeColumn("Mail", "电子邮箱", 240)
        });
        this._idGrid.DefaultCellStyle.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this._idGrid.Dock = DockStyle.Fill;
        this._idGrid.MultiSelect = false;
        this._idGrid.Name = "_idGrid";
        this._idGrid.ReadOnly = true;
        this._idGrid.RowHeadersVisible = false;
        this._idGrid.RowHeadersWidth = 18;
        this._idGrid.RowTemplate.Height = 20;
        this._idGrid.ScrollBars = ScrollBars.Both;
        this._idGrid.SelectionMode = DataGridViewSelectionMode.CellSelect;
        this._idGrid.Rows.Add();
        this._idGrid.Size = new Size(756, 217);
        this._idGrid.TabIndex = 0;

        this.Panel1.Controls.Add(this.Label1);
        this.Panel1.Controls.Add(this._accountSearch);
        this.Panel1.Controls.Add(this._findButton);
        this.Panel1.Controls.Add(this._serverAddressButton);
        this.Panel1.Controls.Add(this._editButton);
        this.Panel1.Controls.Add(this._addButton);
        this.Panel1.Dock = DockStyle.Bottom;
        this.Panel1.Location = new Point(0, 217);
        this.Panel1.Name = "Panel1";
        this.Panel1.Size = new Size(756, 38);
        this.Panel1.TabIndex = 1;

        this.Label1.AutoSize = false;
        this.Label1.Location = new Point(16, 12);
        this.Label1.Name = "Label1";
        this.Label1.Size = new Size(30, 12);
        this.Label1.TabIndex = 0;
        this.Label1.Text = "帐号:";
        this.Label1.TextAlign = ContentAlignment.MiddleLeft;

        this._accountSearch.Location = new Point(56, 8);
        this._accountSearch.Name = "_accountSearch";
        this._accountSearch.Size = new Size(121, 20);
        this._accountSearch.TabIndex = 0;

        this._findButton.Location = new Point(313, 8);
        this._findButton.Name = "_findButton";
        this._findButton.Size = new Size(57, 21);
        this._findButton.TabIndex = 1;
        this._findButton.Text = "搜索(&S)";
        this._findButton.UseVisualStyleBackColor = true;

        this._serverAddressButton.Location = new Point(576, 8);
        this._serverAddressButton.Name = "_serverAddressButton";
        this._serverAddressButton.Size = new Size(163, 21);
        this._serverAddressButton.TabIndex = 4;
        this._serverAddressButton.Text = "服务器地址";
        this._serverAddressButton.UseVisualStyleBackColor = true;

        this._editButton.Location = new Point(288, 8);
        this._editButton.Name = "_editButton";
        this._editButton.Size = new Size(75, 21);
        this._editButton.TabIndex = 2;
        this._editButton.Text = "编辑(&E)";
        this._editButton.UseVisualStyleBackColor = true;

        this._addButton.Location = new Point(376, 8);
        this._addButton.Name = "_addButton";
        this._addButton.Size = new Size(75, 21);
        this._addButton.TabIndex = 3;
        this._addButton.Text = "新建(&N)";
        this._addButton.UseVisualStyleBackColor = true;

        this.AutoScaleMode = AutoScaleMode.None;
        this.ClientSize = new Size(756, 255);
        this.Controls.Add(this._idGrid);
        this.Controls.Add(this.Panel1);
        this.FormBorderStyle = FormBorderStyle.FixedSingle;
        this.MaximizeBox = false;
        this.MinimizeBox = true;
        this.Name = "FrmFindUserId";
        this.StartPosition = FormStartPosition.CenterScreen;
        this.Text = "查找帐号";
        ((System.ComponentModel.ISupportInitialize)this._idGrid).EndInit();
        this.Panel1.ResumeLayout(false);
        this.Panel1.PerformLayout();
        this.ResumeLayout(false);
    }

    private static DataGridViewTextBoxColumn MakeColumn(string name, string caption, int width) => new()
    {
        Name = name,
        HeaderText = caption,
        Width = width,
        SortMode = DataGridViewColumnSortMode.NotSortable
    };
}
