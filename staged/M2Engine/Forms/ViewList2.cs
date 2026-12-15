using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>One entry from M2Share.TCustomMoney.</summary>
public sealed class CustomMoneyEntry
{
    public string Name { get; set; } = string.Empty;
    public int Group { get; set; }
    public int Index { get; set; }
    public bool Log { get; set; }
    public bool CanMyShop { get; set; }
    public bool CanGameShop { get; set; }
    public bool CanAuction { get; set; }
    public bool CanSellPlayer { get; set; }
}

/// <summary>Bridges the form slice to g_CustomMoneyList and SaveCustomMoney.</summary>
public interface IViewList2CustomMoneyHost
{
    IList<CustomMoneyEntry> CustomMoney { get; }
    void SaveCustomMoney();
}

/// <summary>
/// First C# slice of the large Delphi ViewList2 form: custom-currency list table.
/// The source tree keeps insertion order (it does not install a sort comparator).
/// </summary>
public sealed class TFrmViewList2 : Form
{
    private readonly IViewList2CustomMoneyHost host;
    private readonly BindingList<CustomMoneyEntry> rows;
    private int selectedRowIndex = -1;
    public DataGridView CustomMoneyTable { get; }
    public Button SaveCustomMoneyButton { get; }
    public int SelectedRowIndex => selectedRowIndex;
    public int DisplayedEntryCount => rows.Count;
    public bool IsDirty { get; private set; }

    public TFrmViewList2(IViewList2CustomMoneyHost host)
    {
        this.host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "管理列表 - 自定义货币";
        ClientSize = new Size(792, 430);
        StartPosition = FormStartPosition.CenterParent;

        rows = new BindingList<CustomMoneyEntry>(host.CustomMoney.ToList());
        CustomMoneyTable = new DataGridView
        {
            Location = Point.Empty,
            Size = new Size(792, 345),
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToOrderColumns = true,
            AllowUserToResizeRows = false,
            AutoGenerateColumns = false,
            MultiSelect = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowHeadersVisible = false,
            EditMode = DataGridViewEditMode.EditOnEnter,
            DataSource = rows
        };
        AddTextColumn("货币名称", nameof(CustomMoneyEntry.Name), 100);
        AddNumberColumn("货币分组", nameof(CustomMoneyEntry.Group), 80);
        AddNumberColumn("货币序号", nameof(CustomMoneyEntry.Index), 80);
        AddCheckColumn("记录日志", nameof(CustomMoneyEntry.Log), 80);
        AddCheckColumn("个人商店", nameof(CustomMoneyEntry.CanMyShop), 90);
        AddCheckColumn("游戏商店", nameof(CustomMoneyEntry.CanGameShop), 90);
        AddCheckColumn("拍卖行", nameof(CustomMoneyEntry.CanAuction), 80);
        AddCheckColumn("角色交易", nameof(CustomMoneyEntry.CanSellPlayer), 90);
        Controls.Add(CustomMoneyTable);

        SaveCustomMoneyButton = new Button
        {
            Text = "保存(&S)",
            Enabled = false,
            Location = new Point(698, 390),
            Size = new Size(75, 25),
            Anchor = AnchorStyles.Bottom | AnchorStyles.Right
        };
        SaveCustomMoneyButton.Click += (_, _) => SaveCustomMoney();
        Controls.Add(SaveCustomMoneyButton);
        CustomMoneyTable.CellValueChanged += (_, e) => ApplyCellEdit(e.RowIndex, e.ColumnIndex);
        CustomMoneyTable.CurrentCellDirtyStateChanged += (_, _) =>
        {
            if (CustomMoneyTable.IsCurrentCellDirty)
                CustomMoneyTable.CommitEdit(DataGridViewDataErrorContexts.Commit);
        };
        CustomMoneyTable.KeyUp += (_, e) => HandleKey(e);
        CustomMoneyTable.SelectionChanged += (_, _) =>
        {
            if (CustomMoneyTable.CurrentCell is { } cell)
                selectedRowIndex = cell.RowIndex;
        };
    }

    public void RefreshCustomMoneyList()
    {
        int selectedIndex = SelectedRowIndex;
        rows.RaiseListChangedEvents = false;
        try
        {
            rows.Clear();
            foreach (CustomMoneyEntry item in host.CustomMoney)
                rows.Add(item);
        }
        finally
        {
            rows.RaiseListChangedEvents = true;
            rows.ResetBindings();
        }
        selectedRowIndex = -1;
        if (selectedIndex >= 0 && selectedIndex < rows.Count)
            SelectRow(selectedIndex);
    }

    public CustomMoneyEntry AddDefaultEntry()
    {
        var entry = new CustomMoneyEntry { Name = "输入货币名称" };
        host.CustomMoney.Add(entry);
        rows.Add(entry);
        MarkDirty();
        SelectRow(rows.Count - 1);
        if (CustomMoneyTable.IsHandleCreated)
            CustomMoneyTable.BeginEdit(true);
        return entry;
    }

    /// <summary>Deletes the selected row and selects its successor, or predecessor at end.</summary>
    public bool DeleteSelectedEntry()
    {
        int selected = SelectedRowIndex;
        if (selected < 0 || selected >= rows.Count)
            return false;

        CustomMoneyEntry selectedEntry = rows[selected];
        int hostIndex = host.CustomMoney.IndexOf(selectedEntry);
        if (hostIndex < 0)
            return false;
        host.CustomMoney.RemoveAt(hostIndex);
        rows.RemoveAt(selected);
        if (rows.Count > 0)
            SelectRow(Math.Min(selected, rows.Count - 1));
        MarkDirty();
        return true;
    }

    public void SelectEntry(int index) => SelectRow(index);

    public void SaveCustomMoney()
    {
        host.SaveCustomMoney();
        IsDirty = false;
        SaveCustomMoneyButton.Enabled = false;
    }

    public void HandleKey(KeyEventArgs e)
    {
        if (!e.Control) return;
        if (e.KeyCode == Keys.Insert)
        {
            AddDefaultEntry();
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
        else if (e.KeyCode == Keys.Delete)
        {
            DeleteSelectedEntry();
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }

    private void ApplyCellEdit(int rowIndex, int columnIndex)
    {
        if (rowIndex < 0 || rowIndex >= rows.Count || columnIndex < 0)
            return;
        CustomMoneyEntry entry = rows[rowIndex];
        object? value = CustomMoneyTable.Rows[rowIndex].Cells[columnIndex].Value;
        switch (columnIndex)
        {
            case 0: entry.Name = Convert.ToString(value) ?? string.Empty; break;
            case 1: entry.Group = ParseInt(value, entry.Group); break;
            case 2: entry.Index = ParseInt(value, entry.Index); break;
            case 3: entry.Log = ParseBool(value); break;
            case 4: entry.CanMyShop = ParseBool(value); break;
            case 5: entry.CanGameShop = ParseBool(value); break;
            case 6: entry.CanAuction = ParseBool(value); break;
            case 7: entry.CanSellPlayer = ParseBool(value); break;
            default: return;
        }
        MarkDirty();
    }

    private static int ParseInt(object? value, int fallback) =>
        int.TryParse(Convert.ToString(value), out int parsed) && parsed >= 0 ? parsed : fallback;

    private static bool ParseBool(object? value) => value is bool b ? b : bool.TryParse(Convert.ToString(value), out b) && b;

    private void MarkDirty()
    {
        IsDirty = true;
        SaveCustomMoneyButton.Enabled = true;
    }

    private void SelectRow(int index)
    {
        if (index < 0 || index >= rows.Count) return;
        selectedRowIndex = index;
        if (!CustomMoneyTable.IsHandleCreated) return;
        CustomMoneyTable.ClearSelection();
        CustomMoneyTable.Rows[index].Selected = true;
        CustomMoneyTable.CurrentCell = CustomMoneyTable.Rows[index].Cells[0];
    }

    private void AddTextColumn(string caption, string property, int width)
    {
        CustomMoneyTable.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = caption,
            DataPropertyName = property,
            Width = width,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
    }

    private void AddNumberColumn(string caption, string property, int width)
    {
        AddTextColumn(caption, property, width);
        CustomMoneyTable.Columns[^1].ValueType = typeof(int);
    }

    private void AddCheckColumn(string caption, string property, int width)
    {
        CustomMoneyTable.Columns.Add(new DataGridViewCheckBoxColumn
        {
            HeaderText = caption,
            DataPropertyName = property,
            Width = width,
            SortMode = DataGridViewColumnSortMode.NotSortable
        });
    }
}
