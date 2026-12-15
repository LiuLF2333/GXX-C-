using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Managed projection of the storage item fields used by the Delphi form.</summary>
public sealed class StorageUserItem
{
    public int MakeIndex { get; set; }
    public int ItemIndex { get; set; }
    public int Dura { get; set; }
    public int DuraMax { get; set; }
}

/// <summary>
/// Host boundary for player/cache access, the storage database, and the one confirmation
/// prompt. If GetOnlineStorageItems returns null, the player is offline and the form loads
/// a temporary database copy; a non-null list is the live online player's mutable list.
/// </summary>
public interface IStorageItemsViewHost
{
    IReadOnlyList<string> GetAllHumanNames();
    IList<StorageUserItem>? GetOnlineStorageItems(string userName);
    IReadOnlyList<StorageUserItem> LoadOfflineStorageItems(string userName, out int storageId);
    string? GetStandardItemName(int itemIndex);
    bool DeleteStorageItem(int storageId, string userName, int makeIndex, int databaseItemIndex);
    bool ClearStorageItems(int storageId, string userName);
    bool ConfirmDeleteAll(string text, string caption, IWin32Window owner);
}

/// <summary>WinForms port of M2Engine/Forms/uFrmStorageItemsView.pas and its DFM.</summary>
public sealed class TFrmStorageItemsView : Form
{
    private readonly IStorageItemsViewHost _host;
    private readonly ListBox _users = new() { Left = 9, Top = 17, Width = 173, Height = 458, ItemHeight = 13, TabIndex = 0 };
    private readonly ListView _items = new()
    {
        Left = 9, Top = 17, Width = 578, Height = 458,
        View = View.Details, GridLines = true, FullRowSelect = true,
        LabelEdit = false, MultiSelect = false, TabIndex = 0
    };
    private readonly TextBox _userSearch = new() { Left = 64, Top = 495, Width = 95, Height = 21, TabIndex = 2 };
    private readonly Button _search = new() { Left = 164, Top = 493, Width = 70, Height = 27, Text = "查找", TabIndex = 3 };
    private readonly Button _delete = new() { Left = 650, Top = 493, Width = 75, Height = 27, Text = "删除", Enabled = false, TabIndex = 4 };
    private readonly Button _deleteAll = new() { Left = 728, Top = 493, Width = 74, Height = 27, Text = "全部删除", Enabled = false, TabIndex = 5 };
    private string _userName = string.Empty;

    public TFrmStorageItemsView(IStorageItemsViewHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeSourceLayout();
        foreach (string name in _host.GetAllHumanNames()) _users.Items.Add(name);

        _users.SelectedIndexChanged += (_, _) => OnUserSelected();
        _items.SelectedIndexChanged += (_, _) => UpdateDeleteButtons();
        _search.Click += (_, _) => SearchUser();
        _delete.Click += (_, _) => DeleteSelectedItem();
        _deleteAll.Click += (_, _) => DeleteAllItems();
        UpdateDeleteButtons();
    }

    public ListBox UserList => _users;
    public ListView StorageItems => _items;
    public TextBox UserSearchBox => _userSearch;
    public Button SearchButton => _search;
    public Button DeleteButton => _delete;
    public Button DeleteAllButton => _deleteAll;
    public string SelectedUserName => _userName;

    /// <summary>Loads the user database list and displays the dialog modally.</summary>
    public static DialogResult ShowStorageItems(IStorageItemsViewHost host, IWin32Window? owner = null)
    {
        using var form = new TFrmStorageItemsView(host);
        return owner is null ? form.ShowDialog() : form.ShowDialog(owner);
    }

    /// <summary>Matches btnSearchClick: first SameText match, with no partial matching.</summary>
    public int SearchUser(string? name = null)
    {
        if (name is not null) _userSearch.Text = name;
        if (_userSearch.Text.Length == 0) return -1;
        for (int i = 0; i < _users.Items.Count; i++)
        {
            if (!Wave9_025_StorageUserSearchPolicy.SameText(
                    Convert.ToString(_users.Items[i], CultureInfo.CurrentCulture) ?? string.Empty,
                    _userSearch.Text)) continue;
            bool alreadySelected = _users.SelectedIndex == i;
            _users.SelectedIndex = i;
            if (alreadySelected)
                OnUserSelected(); // Same selected index does not raise WinForms SelectedIndexChanged.
            return i;
        }
        return -1;
    }

    public void OnUserSelected()
    {
        _items.Items.Clear();
        if (_users.SelectedIndex >= 0 && _users.SelectedIndex < _users.Items.Count)
        {
            _userName = Convert.ToString(_users.Items[_users.SelectedIndex], CultureInfo.CurrentCulture) ?? string.Empty;
            IList<StorageUserItem>? onlineItems = _host.GetOnlineStorageItems(_userName);
            IReadOnlyList<StorageUserItem> sourceItems = onlineItems is not null
                ? onlineItems.ToArray()
                : _host.LoadOfflineStorageItems(_userName, out _);
            DisplayItems(sourceItems);
        }
        else
        {
            _userName = string.Empty;
        }
        UpdateDeleteButtons();
    }

    public bool DeleteSelectedItem()
    {
        int selectedIndex = _items.SelectedIndices.Count == 0 ? -1 : _items.SelectedIndices[0];
        if (selectedIndex < 0 || selectedIndex >= _items.Items.Count) return false;

        // The Delphi form removes the visible row before it reloads/mutates storage and ignores
        // the database method's Boolean result. Keep that observable ordering.
        int makeIndex = ParseIntOrZero(_items.Items[selectedIndex].SubItems[2].Text);
        _items.Items.RemoveAt(selectedIndex);

        if (_users.SelectedIndex >= 0 && _users.SelectedIndex < _users.Items.Count)
        {
            _userName = Convert.ToString(_users.Items[_users.SelectedIndex], CultureInfo.CurrentCulture) ?? string.Empty;
            IList<StorageUserItem>? onlineItems = _host.GetOnlineStorageItems(_userName);
            IList<StorageUserItem> items;
            int storageId = 0;
            if (onlineItems is not null)
            {
                items = onlineItems;
            }
            else
            {
                items = _host.LoadOfflineStorageItems(_userName, out storageId).ToList();
            }

            for (int i = 0; i < items.Count; i++)
            {
                StorageUserItem item = items[i];
                if (item.MakeIndex != makeIndex) continue;
                items.RemoveAt(i);
                _ = _host.DeleteStorageItem(0, _userName, item.MakeIndex, item.ItemIndex);
                break;
            }
        }

        UpdateDeleteButtons();
        return true;
    }

    public bool DeleteAllItems()
    {
        if (_items.Items.Count == 0) return false;
        if (!_host.ConfirmDeleteAll("是否确定删除全部物品！", "提示", this)) return false;

        _items.Items.Clear();
        if (_users.SelectedIndex >= 0 && _users.SelectedIndex < _users.Items.Count)
        {
            _userName = Convert.ToString(_users.Items[_users.SelectedIndex], CultureInfo.CurrentCulture) ?? string.Empty;
            IList<StorageUserItem>? onlineItems = _host.GetOnlineStorageItems(_userName);
            if (onlineItems is not null)
            {
                onlineItems.Clear();
            }
            else
            {
                // The source loads temporary records and frees them before clearing storage.
                _ = _host.LoadOfflineStorageItems(_userName, out _);
            }
            _ = _host.ClearStorageItems(0, _userName);
        }
        UpdateDeleteButtons();
        return true;
    }

    private void DisplayItems(IReadOnlyList<StorageUserItem> items)
    {
        for (int i = 0; i < items.Count; i++)
        {
            StorageUserItem userItem = items[i];
            string? itemName = _host.GetStandardItemName(userItem.ItemIndex);
            var row = new ListViewItem((i + 1).ToString(CultureInfo.InvariantCulture));
            row.SubItems.Add(itemName ?? string.Empty);
            row.SubItems.Add(userItem.MakeIndex.ToString(CultureInfo.InvariantCulture));
            row.SubItems.Add(unchecked(userItem.ItemIndex + 1).ToString(CultureInfo.InvariantCulture));
            row.SubItems.Add(userItem.Dura.ToString(CultureInfo.InvariantCulture));
            row.SubItems.Add(userItem.DuraMax.ToString(CultureInfo.InvariantCulture));
            _items.Items.Add(row);
        }
    }

    private static int ParseIntOrZero(string value) =>
        int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int result) ? result : 0;

    private void UpdateDeleteButtons()
    {
        int selectedIndex = _items.SelectedIndices.Count == 0 ? -1 : _items.SelectedIndices[0];
        _delete.Enabled = selectedIndex >= 0 && selectedIndex < _items.Items.Count;
        _deleteAll.Enabled = _items.Items.Count > 0;
    }

    private void InitializeSourceLayout()
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(810, 525);
        StartPosition = FormStartPosition.CenterParent;
        Text = "用户无限仓库管理";
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

        _items.Columns.Add("序号", 54);
        _items.Columns.Add("物品名称", 151);
        _items.Columns.Add("物品编号", 86);
        _items.Columns.Add("物品Idx", 86);
        _items.Columns.Add("当前持久", 86);
        _items.Columns.Add("最大持久", 86);

        var userGroup = new GroupBox { Left = 9, Top = 6, Width = 190, Height = 484, Text = "玩家仓库列表", TabIndex = 0 };
        userGroup.Controls.Add(_users);
        var itemGroup = new GroupBox { Left = 207, Top = 6, Width = 595, Height = 484, Text = "仓库物品列表", TabIndex = 1 };
        itemGroup.Controls.Add(_items);
        Controls.Add(userGroup);
        Controls.Add(itemGroup);
        Controls.Add(new Label { Left = 9, Top = 500, Width = 48, Height = 13, Text = "查找玩家" });
        Controls.Add(new Label
        {
            Left = 250, Top = 500, Width = 390, Height = 14,
            Text = "注意：删除前请做好备份工作，最好在玩家离线状态操作",
            ForeColor = Color.Red
        });
        Controls.Add(_userSearch);
        Controls.Add(_search);
        Controls.Add(_delete);
        Controls.Add(_deleteAll);
        ResumeLayout(false);
        PerformLayout();
    }
}
