using GameOfGeeM2.CSharp.M2Engine.Forms;
using System.Windows.Forms;

Application.SetHighDpiMode(HighDpiMode.SystemAware);
var host = new FakeHost();
using var form = new TFrmStorageItemsView(host);
form.Show();
Application.DoEvents();
Check(form.ClientSize.Width == 810 && form.ClientSize.Height == 525, "DFM client dimensions");
Check(form.UserList.Items.Count == 3 && form.StorageItems.Columns.Count == 6, "users and six report columns");
Check(!form.DeleteButton.Enabled && !form.DeleteAllButton.Enabled, "delete buttons disabled initially");

Check(form.SearchUser("alice") == 0 && form.SelectedUserName == "Alice", "case-insensitive exact first search");
Check(form.StorageItems.Items.Count == 2, "online items shown");
Check(form.StorageItems.Items[0].SubItems[1].Text == "Sword" && form.StorageItems.Items[0].SubItems[3].Text == "4", "item columns and Delphi one-based item index");
Check(form.DeleteAllButton.Enabled && !form.DeleteButton.Enabled, "delete all enabled until selection");
form.StorageItems.Items[0].Selected = true;
Application.DoEvents();
Check(form.DeleteButton.Enabled, "selecting row enables single delete");
Check(form.DeleteSelectedItem(), "single delete succeeds");
Check(host.OnlineAlice.Count == 1 && host.OnlineAlice[0].MakeIndex == 11, "online list item removed by make index");
Check(host.Deleted.Single() == (0, "Alice", 10, 3), "database delete uses zero storage id and item index");
Check(form.StorageItems.Items.Count == 1 && form.StorageItems.Items[0].SubItems[0].Text == "2", "delete removes selected display row without renumbering");

host.Confirm = false;
Check(!form.DeleteAllItems() && host.Clears.Count == 0 && form.StorageItems.Items.Count == 1, "cancel delete all preserves list and storage");
host.Confirm = true;
Check(form.DeleteAllItems(), "confirm delete all");
Check(host.OnlineAlice.Count == 0 && host.Clears.Single() == (0, "Alice"), "online clear then storage clear");
Check(form.StorageItems.Items.Count == 0 && !form.DeleteAllButton.Enabled, "clear view and disable delete all");

form.UserList.SelectedIndex = 1;
Application.DoEvents();
Check(form.SelectedUserName == "Bob" && form.StorageItems.Items.Count == 1, "offline storage loaded and displayed");
form.StorageItems.Items[0].Selected = true;
Application.DoEvents();
Check(form.DeleteSelectedItem(), "offline single delete");
Check(host.Deleted.Last() == (0, "Bob", 30, 19) && host.StorageDeleteResult, "offline delete uses loaded item and DB deletion");
form.UserList.SelectedIndex = 2;
form.UserList.SelectedIndex = 1;
Application.DoEvents();
Check(form.StorageItems.Items.Count == 1, "reselect reloads offline rows before bulk delete");
host.Confirm = true;
Check(form.DeleteAllItems(), "offline delete all");
Check(host.OfflineLoads.Last() == "Bob" && host.Clears.Last() == (0, "Bob"), "offline load followed by clear storage");

form.UserSearchBox.Text = "missing";
Check(form.SearchUser() == -1 && form.SelectedUserName == "Bob", "missing user search leaves selection unchanged");
Check(form.SearchUser("") == -1 && form.SelectedUserName == "Bob", "empty search leaves selection unchanged");
form.UserList.SelectedIndex = -1;
Application.DoEvents();
Check(form.SelectedUserName == string.Empty && form.StorageItems.Items.Count == 0, "clearing user selection clears items");

Console.WriteLine("Storage items view behavior checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

sealed class FakeHost : IStorageItemsViewHost
{
    public List<StorageUserItem> OnlineAlice { get; } = new()
    {
        new StorageUserItem { MakeIndex = 10, ItemIndex = 3, Dura = 40, DuraMax = 100 },
        new StorageUserItem { MakeIndex = 11, ItemIndex = 8, Dura = 75, DuraMax = 120 }
    };
    public List<string> OfflineLoads { get; } = new();
    public List<(int StorageId, string Name, int MakeIndex, int ItemIndex)> Deleted { get; } = new();
    public List<(int StorageId, string Name)> Clears { get; } = new();
    public bool Confirm { get; set; }
    public bool StorageDeleteResult { get; set; } = true;
    public IReadOnlyList<string> GetAllHumanNames() => ["Alice", "Bob", "Carol"];
    public IList<StorageUserItem>? GetOnlineStorageItems(string userName) => userName == "Alice" ? OnlineAlice : null;
    public IReadOnlyList<StorageUserItem> LoadOfflineStorageItems(string userName, out int storageId)
    {
        OfflineLoads.Add(userName);
        storageId = 9;
        return [new StorageUserItem { MakeIndex = 30, ItemIndex = 19, Dura = 1, DuraMax = 2 }];
    }
    public string? GetStandardItemName(int itemIndex) => itemIndex == 3 ? "Sword" : null;
    public bool DeleteStorageItem(int storageId, string userName, int makeIndex, int databaseItemIndex)
    {
        Deleted.Add((storageId, userName, makeIndex, databaseItemIndex));
        return StorageDeleteResult;
    }
    public bool ClearStorageItems(int storageId, string userName)
    {
        Clears.Add((storageId, userName));
        return true;
    }
    public bool ConfirmDeleteAll(string text, string caption, IWin32Window owner) =>
        text == "是否确定删除全部物品！" && caption == "提示" && Confirm;
}
