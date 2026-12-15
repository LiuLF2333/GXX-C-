using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Stable view of one TUserShop row returned by the data layer.</summary>
public sealed record UserShopViewRecord(
    int ShopId,
    string OwnerName,
    string ShopName,
    DateTime CreatedAt);

/// <summary>
/// Host boundary for the Delphi form's database calls, banned-name check, and modal messages.
/// ShopNameExists intentionally receives the trimmed requested value, as in the source.
/// </summary>
public interface IUserShopViewHost
{
    IReadOnlyList<UserShopViewRecord> GetAllShops();
    bool ShopNameExists(string shopName);
    bool ContainsForbiddenShopName(string shopName);
    bool ConfirmRename(string prompt, string caption, IWin32Window owner);
    bool RenameShop(int shopId, string newShopName);
    void ShowMessage(string text, IWin32Window owner);
}

/// <summary>
/// WinForms port of uFrmUserShopView.pas. Database access is performed once when the form is
/// created, matching FormCreate; the original list order and its first-match search are retained.
/// </summary>
public sealed class TFrmUserShopView : Form
{
    private readonly IUserShopViewHost _host;
    private readonly ListView _items = new()
    {
        Left = 12,
        Top = 9,
        Width = 509,
        Height = 380,
        View = View.Details,
        FullRowSelect = true,
        GridLines = true,
        HideSelection = false,
        LabelEdit = false,
        MultiSelect = false,
        TabIndex = 0
    };
    private readonly TextBox _user = new() { Left = 67, Top = 401, Width = 95, Height = 21, TabIndex = 1 };
    private readonly Button _search = new() { Left = 167, Top = 398, Width = 70, Height = 27, Text = "查找", TabIndex = 2 };
    private readonly TextBox _shopName = new() { Left = 322, Top = 401, Width = 130, Height = 21, Enabled = false, TabIndex = 3 };
    private readonly Button _rename = new() { Left = 460, Top = 398, Width = 63, Height = 27, Text = "修改", Enabled = false, TabIndex = 4 };
    private int _selectedShopId = -1;
    private string _selectedUserName = string.Empty;
    private string _selectedShopName = string.Empty;
    private int _selectedItemIndex = -1;

    public TFrmUserShopView(IUserShopViewHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeSourceLayout();
        LoadAllShops();
        _items.ItemSelectionChanged += ItemsOnItemSelectionChanged;
        _search.Click += (_, _) => SearchByUser();
        _rename.Click += (_, _) => RenameSelectedShop();
    }

    /// <summary>Read-only view surface, exposed so a host can wire keyboard/accessibility behavior.</summary>
    public ListView ShopItems => _items;
    public TextBox UserSearchBox => _user;
    public TextBox ShopNameBox => _shopName;
    public Button SearchButton => _search;
    public Button RenameButton => _rename;
    public int SelectedShopId => _selectedShopId;
    public int SelectedItemIndex => _selectedItemIndex;
    public string SelectedUserName => _selectedUserName;
    public string SelectedShopName => _selectedShopName;

    /// <summary>Matches btnSearchClick and returns the first matching row, or -1.</summary>
    public int SearchByUser(string? userName = null)
    {
        if (userName is not null) _user.Text = userName;
        if (_user.Text.Length == 0) return -1;

        for (int index = 0; index < _items.Items.Count; index++)
        {
            ListViewItem item = _items.Items[index];
            if (!Wave8_065_UserShopViewDelphiTextPolicy.SameText(
                    item.SubItems[1].Text, _user.Text, CultureInfo.CurrentCulture))
                continue;

            item.Selected = true;
            item.Focused = true;
            item.EnsureVisible();
            _items.Focus();
            return index;
        }
        return -1;
    }

    /// <summary>Matches btnRenameClick; confirmation and database effects stay in the host.</summary>
    public bool RenameSelectedShop(string? requestedName = null)
    {
        if (requestedName is not null) _shopName.Text = requestedName;
        if (_selectedItemIndex < 0 || _selectedItemIndex >= _items.Items.Count) return false;

        string newShopName = Wave8_065_UserShopViewDelphiTextPolicy.Trim(_shopName.Text);
        if (_host.ShopNameExists(newShopName))
        {
            _host.ShowMessage(newShopName + " 店铺名已被占用", this);
            return false;
        }

        if (_host.ContainsForbiddenShopName(newShopName))
        {
            _host.ShowMessage("商店名称包含禁止的字符", this);
            return false;
        }

        string prompt = string.Format(CultureInfo.CurrentCulture,
            "是否将用户 {0} 的商铺 \"{1}\" 改名为 \"{2}\"",
            _selectedUserName, _selectedShopName, newShopName);
        if (!_host.ConfirmRename(prompt, "确认改名", this)) return false;

        if (!_host.RenameShop(_selectedShopId, newShopName)) return false;

        // Delphi uses Items[FSelectItemIndex].SubItems[1] (zero-based subitems).
        _items.Items[_selectedItemIndex].SubItems[2].Text = newShopName;
        _selectedShopName = newShopName;
        _host.ShowMessage("店铺改名成功", this);
        return true;
    }

    private void LoadAllShops()
    {
        foreach (UserShopViewRecord shop in _host.GetAllShops())
        {
            var item = new ListViewItem(shop.ShopId.ToString(CultureInfo.InvariantCulture));
            item.SubItems.Add(shop.OwnerName ?? string.Empty);
            item.SubItems.Add(shop.ShopName ?? string.Empty);
            item.SubItems.Add(Wave8_065_UserShopViewDelphiTextPolicy.FormatCreationDate(
                shop.CreatedAt, CultureInfo.CurrentCulture));
            _items.Items.Add(item);
        }

        ResetSelection();
    }

    private void ItemsOnItemSelectionChanged(object? sender, ListViewItemSelectionChangedEventArgs e)
    {
        ListViewItem? item = e.Item;
        if (item is null) return;
        if (e.IsSelected)
        {
            _selectedShopId = int.TryParse(item.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) ? id : 0;
            _selectedUserName = item.SubItems[1].Text;
            _selectedShopName = item.SubItems[2].Text;
            _selectedItemIndex = item.Index;
            _shopName.Text = _selectedShopName;
            _shopName.Enabled = true;
            _rename.Enabled = true;
        }
        else
        {
            ResetSelection();
        }
    }

    private void ResetSelection()
    {
        _selectedShopId = -1;
        _selectedUserName = string.Empty;
        _selectedShopName = string.Empty;
        _selectedItemIndex = -1;
        _shopName.Text = string.Empty;
        _shopName.Enabled = false;
        _rename.Enabled = false;
    }

    private void InitializeSourceLayout()
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(528, 435);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        Text = "个人商店管理";
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

        _items.Columns.Add("店铺编号", 86);
        _items.Columns.Add("玩家名称", 129);
        _items.Columns.Add("店铺名称", 167);
        _items.Columns.Add("创建时间", 97);

        Controls.Add(_items);
        Controls.Add(new Label { Left = 12, Top = 405, Width = 48, Height = 13, Text = "查找玩家" });
        Controls.Add(new Label { Left = 261, Top = 405, Width = 48, Height = 13, Text = "店铺名称" });
        Controls.Add(_user);
        Controls.Add(_search);
        Controls.Add(_shopName);
        Controls.Add(_rename);
        ResumeLayout(false);
        PerformLayout();
    }
}
