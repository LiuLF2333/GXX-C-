#nullable enable

using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LogDataServer;

public sealed partial class LogManageForm
{
    private IContainer? components = null;
    private Panel _filterPanel = null!;
    private Panel _clientPanel = null!;
    private Panel _actionPanel = null!;
    private Splitter _leftSplitter = null!;
    private StatusStrip _status = null!;
    private ToolStripMenuItem _copyCell = null!;
    private ToolStripMenuItem _copyRows = null!;
    private ToolStripMenuItem _exportRows = null!;
    private ToolStripMenuItem _exportAll = null!;

    private void InitializeComponent()
    {
        this.components = new Container();
        this._filterPanel = new Panel();
        var beginLabel = new Label();
        var endLabel = new Label();
        this._begin = new DateTimePicker();
        this._end = new DateTimePicker();
        this._filterObject = new CheckBox();
        this._objectName = new TextBox();
        this._filterType = new CheckBox();
        this._objectType = new ComboBox();
        this._filterActionObject = new CheckBox();
        this._actionObjectName = new TextBox();
        this._filterItem = new CheckBox();
        this._itemName = new TextBox();
        this._filterItemId = new CheckBox();
        this._itemId = new TextBox();
        this._start = new Button();
        this._clientPanel = new Panel();
        this._actionPanel = new Panel();
        this._actions = new CheckedListBox();
        this._leftSplitter = new Splitter();
        this._grid = new DataGridView();
        this._status = new StatusStrip();
        this._fileStatus = new ToolStripStatusLabel();
        this._resultStatus = new ToolStripStatusLabel();
        this._taskStatus = new ToolStripStatusLabel();
        this._menu = new ContextMenuStrip(this.components);
        this._copyCell = new ToolStripMenuItem();
        this._copyRows = new ToolStripMenuItem();
        var separator = new ToolStripSeparator();
        this._exportRows = new ToolStripMenuItem();
        this._exportAll = new ToolStripMenuItem();
        ((ISupportInitialize)this._grid).BeginInit();
        this._filterPanel.SuspendLayout();
        this._clientPanel.SuspendLayout();
        this._actionPanel.SuspendLayout();
        this.SuspendLayout();

        this._filterPanel.Controls.AddRange(new Control[]
        {
            beginLabel, this._begin, endLabel, this._end,
            this._filterObject, this._objectName, this._filterType, this._objectType,
            this._filterActionObject, this._actionObjectName, this._filterItem, this._itemName,
            this._filterItemId, this._itemId, this._start
        });
        this._filterPanel.Dock = DockStyle.Top;
        this._filterPanel.Location = new Point(0, 0);
        this._filterPanel.Name = "Panel";
        this._filterPanel.Size = new Size(1330, 36);
        this._filterPanel.TabIndex = 0;
        this._filterPanel.BackColor = SystemColors.Control;

        beginLabel.Location = new Point(8, 12);
        beginLabel.Name = "Label1";
        beginLabel.Size = new Size(54, 12);
        beginLabel.TabIndex = 0;
        beginLabel.Text = "开始日期:";
        this._begin.Format = DateTimePickerFormat.Short;
        this._begin.Location = new Point(61, 8);
        this._begin.Name = "DateTimeEditBegin";
        this._begin.Size = new Size(92, 20);
        this._begin.TabIndex = 0;
        endLabel.Location = new Point(167, 12);
        endLabel.Name = "Label2";
        endLabel.Size = new Size(54, 12);
        endLabel.TabIndex = 1;
        endLabel.Text = "结束日期:";
        this._end.Format = DateTimePickerFormat.Short;
        this._end.Location = new Point(220, 8);
        this._end.Name = "DateTimeEditEnd";
        this._end.Size = new Size(92, 20);
        this._end.TabIndex = 1;

        this._filterObject.Location = new Point(332, 9);
        this._filterObject.Name = "chkObjName";
        this._filterObject.Size = new Size(70, 17);
        this._filterObject.TabIndex = 2;
        this._filterObject.Text = "角色名称";
        this._objectName.Location = new Point(400, 8);
        this._objectName.Name = "edtObjName";
        this._objectName.Size = new Size(99, 20);
        this._objectName.TabIndex = 3;
        this._filterType.Location = new Point(524, 9);
        this._filterType.Name = "chkObjType";
        this._filterType.Size = new Size(70, 17);
        this._filterType.TabIndex = 4;
        this._filterType.Text = "角色类型";
        this._objectType.DropDownStyle = ComboBoxStyle.DropDownList;
        this._objectType.Location = new Point(594, 8);
        this._objectType.Name = "cbbActionType";
        this._objectType.Size = new Size(75, 20);
        this._objectType.TabIndex = 5;
        this._filterActionObject.Location = new Point(692, 9);
        this._filterActionObject.Name = "chkActObjName";
        this._filterActionObject.Size = new Size(70, 17);
        this._filterActionObject.TabIndex = 6;
        this._filterActionObject.Text = "目标对象";
        this._actionObjectName.Location = new Point(760, 8);
        this._actionObjectName.Name = "edtActObjName";
        this._actionObjectName.Size = new Size(99, 20);
        this._actionObjectName.TabIndex = 7;
        this._filterItem.Location = new Point(880, 9);
        this._filterItem.Name = "chkItemName";
        this._filterItem.Size = new Size(59, 17);
        this._filterItem.TabIndex = 8;
        this._filterItem.Text = "物品名";
        this._itemName.Location = new Point(938, 8);
        this._itemName.Name = "edtItemName";
        this._itemName.Size = new Size(99, 20);
        this._itemName.TabIndex = 9;
        this._filterItemId.Location = new Point(1058, 9);
        this._filterItemId.Name = "chkItemID";
        this._filterItemId.Size = new Size(59, 17);
        this._filterItemId.TabIndex = 10;
        this._filterItemId.Text = "物品ID";
        this._itemId.Location = new Point(1116, 8);
        this._itemId.Name = "edtItemID";
        this._itemId.Size = new Size(99, 20);
        this._itemId.TabIndex = 11;
        this._start.Location = new Point(1224, 5);
        this._start.Name = "btnStart";
        this._start.Size = new Size(75, 25);
        this._start.TabIndex = 12;
        this._start.Text = "开始查询";
        this._start.UseVisualStyleBackColor = true;

        this._clientPanel.Controls.Add(this._grid);
        this._clientPanel.Controls.Add(this._leftSplitter);
        this._clientPanel.Controls.Add(this._actionPanel);
        this._clientPanel.Dock = DockStyle.Fill;
        this._clientPanel.Location = new Point(0, 36);
        this._clientPanel.Name = "pnlClient";
        this._clientPanel.Size = new Size(1330, 794);
        this._clientPanel.TabIndex = 2;
        this._actionPanel.Controls.Add(this._actions);
        this._actionPanel.Dock = DockStyle.Left;
        this._actionPanel.Location = new Point(0, 0);
        this._actionPanel.Name = "vstLogTypePanel";
        this._actionPanel.Padding = new Padding(4);
        this._actionPanel.Size = new Size(137, 794);
        this._actionPanel.TabIndex = 1;
        this._actions.CheckOnClick = true;
        this._actions.Dock = DockStyle.Fill;
        this._actions.IntegralHeight = false;
        this._actions.Name = "vstLogType";
        this._actions.Size = new Size(129, 786);
        this._actions.TabIndex = 0;
        this._leftSplitter.Location = new Point(137, 0);
        this._leftSplitter.MinExtra = 120;
        this._leftSplitter.MinSize = 100;
        this._leftSplitter.Name = "splLeft";
        this._leftSplitter.Size = new Size(4, 794);
        this._leftSplitter.TabIndex = 0;
        this._leftSplitter.TabStop = false;

        this._grid.AllowUserToAddRows = false;
        this._grid.AllowUserToDeleteRows = false;
        this._grid.AllowUserToResizeRows = false;
        this._grid.AutoGenerateColumns = false;
        this._grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
        this._grid.ClipboardCopyMode = DataGridViewClipboardCopyMode.Disable;
        this._grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        this._grid.Columns.AddRange(new DataGridViewColumn[]
        {
            MakeColumn(nameof(LogEntry.Index), "序号", 60), MakeColumn(nameof(LogEntry.Action), "动作", 90),
            MakeColumn(nameof(LogEntry.MapName), "地图", 100), MakeColumn(nameof(LogEntry.X), "坐标X", 60),
            MakeColumn(nameof(LogEntry.Y), "坐标Y", 60), MakeColumn(nameof(LogEntry.ObjectName), "角色名称", 100),
            MakeColumn(nameof(LogEntry.ObjectType), "角色类型", 80), MakeColumn(nameof(LogEntry.ItemName), "物品名称", 110),
            MakeColumn(nameof(LogEntry.ItemIndex), "物品ID", 80), MakeColumn(nameof(LogEntry.ActionObjectName), "目标对象", 120),
            MakeColumn(nameof(LogEntry.Data1), "新数据", 80), MakeColumn(nameof(LogEntry.Data2), "参考数据", 80),
            MakeColumn(nameof(LogEntry.Description), "描述", 220), MakeColumn(nameof(LogEntry.Timestamp), "时间", 145)
        });
        this._grid.Dock = DockStyle.Fill;
        this._grid.Location = new Point(141, 0);
        this._grid.MultiSelect = true;
        this._grid.Name = "vstLog";
        this._grid.ReadOnly = true;
        this._grid.RowHeadersVisible = false;
        this._grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        this._grid.Size = new Size(1189, 794);
        this._grid.TabIndex = 0;
        this._grid.ContextMenuStrip = this._menu;

        this._status.Dock = DockStyle.Bottom;
        this._status.Items.AddRange(new ToolStripItem[] { this._fileStatus, this._resultStatus, this._taskStatus });
        this._status.Name = "StatusBar";
        this._status.ShowItemToolTips = false;
        this._status.Size = new Size(1330, 19);
        this._fileStatus.Name = "FileStatus";
        this._fileStatus.Spring = true;
        this._fileStatus.TextAlign = ContentAlignment.MiddleLeft;
        this._resultStatus.Name = "ResultStatus";
        this._taskStatus.Name = "TaskStatus";

        this._menu.Items.AddRange(new ToolStripItem[] { this._copyCell, this._copyRows, separator, this._exportRows, this._exportAll });
        this._copyCell.Name = "pmiCopy";
        this._copyCell.Text = "复制";
        this._copyRows.Name = "pmiCopyLine";
        this._copyRows.Text = "复制选中行";
        this._exportRows.Name = "pmiExportLine";
        this._exportRows.Text = "导出选中行";
        this._exportAll.Name = "pmiExportAll";
        this._exportAll.Text = "导出所有";

        this.Controls.Add(this._clientPanel);
        this.Controls.Add(this._status);
        this.Controls.Add(this._filterPanel);
        this.AutoScaleDimensions = new SizeF(6F, 13F);
        this.AutoScaleMode = AutoScaleMode.Font;
        this.ClientSize = new Size(1330, 849);
        this.Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);
        this.Name = "FrmLogManage";
        this.StartPosition = FormStartPosition.CenterParent;
        this.Text = "日志查询";
        ((ISupportInitialize)this._grid).EndInit();
        this._actionPanel.ResumeLayout(false);
        this._clientPanel.ResumeLayout(false);
        this._filterPanel.ResumeLayout(false);
        this.ResumeLayout(false);
        this.PerformLayout();
    }

    private static DataGridViewTextBoxColumn MakeColumn(string property, string title, int width) => new()
    {
        Name = property,
        HeaderText = title,
        DataPropertyName = property,
        Width = width,
        SortMode = DataGridViewColumnSortMode.Programmatic
    };
}
