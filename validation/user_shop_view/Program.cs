using GameOfGeeM2.CSharp.M2Engine.Forms;
using System.Windows.Forms;

Application.SetHighDpiMode(HighDpiMode.SystemAware);
var host = new FakeHost();
using var form = new TFrmUserShopView(host);
form.Show();
Application.DoEvents();
Check(form.ShopItems.Items.Count == 3, "initial shop list populated");
Check(form.ShopItems.Columns.Count == 4, "four source columns");
Check(form.ShopItems.Items[0].SubItems[3].Text == "2024/02/03", "Delphi date column format");
Check(!form.ShopNameBox.Enabled && !form.RenameButton.Enabled && form.SelectedShopId == -1, "initial selection state");

int found = form.SearchByUser("alice");
Check(found == 0 && form.SelectedShopId == 10 && form.ShopNameBox.Text == "Alpha", "case-insensitive first user match selects shop");
Check(!form.RenameSelectedShop("  taken  ") && host.Messages.Last() == "taken 店铺名已被占用", "duplicate check receives trimmed shop name");
host.ExistingNames.Clear();
host.Forbidden = true;
Check(!form.RenameSelectedShop(" bad/name ") && host.Messages.Last() == "商店名称包含禁止的字符", "forbidden name rejected after duplicate check");
host.Forbidden = false;
host.Confirm = false;
Check(!form.RenameSelectedShop(" Renamed ") && host.Renames.Count == 0, "cancel leaves database and view untouched");
host.Confirm = true;
Check(form.RenameSelectedShop(" Renamed "), "confirmed rename succeeds");
Check(host.Renames.Single() == (10, "Renamed"), "rename uses selected shop ID and trimmed text");
Check(form.ShopItems.Items[0].SubItems[2].Text == "Renamed" && form.SelectedShopName == "Renamed", "rename updates selected row and cached name");
Check(host.Messages.Last() == "店铺改名成功", "success message follows successful DB rename");
Check(form.SearchByUser("") == -1 && form.SelectedShopId == 10, "empty search preserves selection");
Check(form.SearchByUser("missing") == -1 && form.SelectedShopId == 10, "failed search preserves selection");

form.ShopItems.Items[0].Selected = false;
Check(form.SelectedShopId == -1 && !form.ShopNameBox.Enabled && !form.RenameButton.Enabled, "deselect clears selection state");

Console.WriteLine("User shop view behavior checks passed.");

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

sealed class FakeHost : IUserShopViewHost
{
    public List<string> ExistingNames { get; } = new() { "taken" };
    public List<string> Messages { get; } = new();
    public List<(int ShopId, string Name)> Renames { get; } = new();
    public bool Forbidden { get; set; }
    public bool Confirm { get; set; }
    public bool RenameResult { get; set; } = true;
    public IReadOnlyList<UserShopViewRecord> GetAllShops() => new[]
    {
        new UserShopViewRecord(10, "Alice", "Alpha", new DateTime(2024, 2, 3)),
        new UserShopViewRecord(11, "alice", "Beta", new DateTime(2023, 12, 31)),
        new UserShopViewRecord(12, "Bob", "Gamma", new DateTime(2022, 1, 9))
    };
    public bool ShopNameExists(string shopName) => ExistingNames.Contains(shopName, StringComparer.OrdinalIgnoreCase);
    public bool ContainsForbiddenShopName(string shopName) => Forbidden;
    public bool ConfirmRename(string prompt, string caption, IWin32Window owner)
    {
        if (prompt.Contains("Alice", StringComparison.Ordinal) && caption == "确认改名") return Confirm;
        throw new InvalidOperationException("Incorrect confirmation text.");
    }
    public bool RenameShop(int shopId, string newShopName)
    {
        Renames.Add((shopId, newShopName));
        return RenameResult;
    }
    public void ShowMessage(string text, IWin32Window owner) => Messages.Add(text);
}
