using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

static string Delphi(string fileName) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Delphi", fileName))
    .Replace("\r\n", "\n", StringComparison.Ordinal);

var assignments = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
var task051 = assignments.RootElement.GetProperty("tasks").EnumerateArray()
    .Single(task => task.GetProperty("id").GetString() == "051");
string[] expectedFiles =
[
    "M2Engine\\Forms\\uFrmItemDropLog.pas",
    "M2Engine\\Forms\\uFrmMainGamePets.pas",
    "M2Engine\\Forms\\uFrmPlugManager.pas",
    "M2Engine\\Forms\\uFrmStorageItemsView.pas",
    "M2Engine\\Forms\\uFrmUserShopGetMoneyTotal.pas"
];
var assignedFiles = task051.GetProperty("files").EnumerateArray().ToArray();
Check(assignedFiles.Select(file => file.GetProperty("source").GetString()).SequenceEqual(expectedFiles),
    "audit assignment task 051 contains exactly the five expected Delphi sources");
Check(assignedFiles.All(file => file.GetProperty("stagedCandidates").GetArrayLength() == 1),
    "audit assignment task 051 maps each source to one candidate");
Check(assignedFiles.Select(file => file.GetProperty("stagedCandidates")[0].GetString()).SequenceEqual(expectedFiles.Select(path => "CSharpPort\\staged\\" + path[..^4] + ".cs")),
    "audit assignment task 051 maps each Delphi source to its same-path staged C# candidate");

Check(Delphi("uFrmItemDropLog.pas").Contains("(MapName = '*') or SameText(MapName, S4)", StringComparison.Ordinal),
    "Delphi drop log compares the requested map against token four");
Check(Delphi("uFrmItemDropLog.pas").Contains("for I := SL.Count - 1 downto 0", StringComparison.Ordinal),
    "Delphi drop log inserts lines in reverse order");
Check(Delphi("uFrmMainGamePets.pas").Contains("(MonInfo.btRace >= RC_ANIMAL) and (not (MonInfo.btRace in [RC_PLAYMOSTER", StringComparison.Ordinal),
    "Delphi pet editor filters monster races at RC_ANIMAL and excludes the listed races");
Check(Delphi("uFrmMainGamePets.pas").Contains("dwExp := g_Config.dwPetNeedExps[I] div 2", StringComparison.Ordinal) &&
      Delphi("uFrmMainGamePets.pas").Contains("if dwExp = 0 then\n            dwExp := 1", StringComparison.Ordinal),
    "Delphi pet experience half scheme divides values and floors zero to one");
Check(Delphi("uFrmPlugManager.pas").Contains("g_PluginManager.Remove(NodeData.Plugin);\n\n  NodeData.Plugin.Free;", StringComparison.Ordinal),
    "Delphi plugin unload removes the plugin before freeing it");
Check(Delphi("uFrmStorageItemsView.pas").Contains("if SameText(lstUsers.Items[I], edtUser.Text) then", StringComparison.Ordinal) &&
      Delphi("uFrmStorageItemsView.pas").Contains("lvItems.Items[lvItems.ItemIndex].SubItems[1]", StringComparison.Ordinal),
    "Delphi storage search is exact SameText and deletion keys on displayed make index");
Check(Delphi("uFrmUserShopGetMoneyTotal.pas").Contains("if not SameText(MoneyItem.sMasterName, LastHuman) then", StringComparison.Ordinal) &&
      Delphi("uFrmUserShopGetMoneyTotal.pas").Contains("if MoneyItem.btMoneyType in [0..4] then", StringComparison.Ordinal),
    "Delphi shop report groups adjacent names and accepts money types zero through four");

CheckDropLog();
CheckPetEditorAdd();
CheckPluginManager();
CheckStorageItems();
CheckShopAggregation();

Console.WriteLine("Wave13 manifest task 051 checks passed.");

static void CheckDropLog()
{
    var culture = CultureInfo.GetCultureInfo("en-US");
    var rows = ItemDropLogParser.ParseLines(
    [
        "2024-01-01 01:02:03 Alice Orc forest 12 13",
        "2024-01-02\t03:04:05\tBob\tTroll\tdesert\t$2A\t-9"
    ], "*", culture);
    Check(rows.Count == 2 && rows[0].ItemOwner == "Bob" && rows[1].ItemOwner == "Alice",
        "drop log parser returns valid rows newest first");
    Check(rows[0].DropMonName == "Troll" && rows[0].MapName == "desert" && rows[0].X == 42 && rows[0].Y == -9,
        "drop log parser preserves token columns and Delphi hexadecimal coordinates");
    Check(ItemDropLogParser.ParseLines(["2024-01-01 01:02:03 Alice Orc forest 1 2"], "Orc", culture).Count == 1 &&
          ItemDropLogParser.ParseLines(["2024-01-01 01:02:03 Alice Orc forest 1 2"], "forest", culture).Count == 0,
        "drop log map argument follows Delphi's observable token-four comparison");

    var host = new DropLogHost();
    Check(ItemDropLogForm.ShowFrmItemDropLog(host, "Sword", "*"),
        "drop log wrapper returns true regardless of modal result");
    Check(host.LastPath == "logs/Sword.txt" && host.ShowCount == 1,
        "drop log wrapper uses configured directory and shows the dialog once");
}

static void CheckPetEditorAdd()
{
    var host = new PetHost();
    using var form = new GamePetEditorForm(host);
    var fields = (Dictionary<string, Control>)(typeof(GamePetEditorForm)
        .GetField("fields", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(form)
        ?? throw new InvalidOperationException("GamePetEditorForm fields missing"));
    ((TextBox)fields["Name"]).Text = "Wolf";
    typeof(GamePetEditorForm).GetMethod("AddPet", BindingFlags.Instance | BindingFlags.NonPublic)!
        .Invoke(form, null);
    Check(host.GamePetConfigs.Count == 1 && host.GamePetConfigs[0].Name == "Wolf",
        "pet editor adds a configured pet from the form fields");
    Check(host.GamePetConfigs[0].Values.ContainsKey("ShowFile1") && host.GamePetConfigs[0].Values.ContainsKey("IsAddMAC2Rate"),
        "pet editor copies animation and percentage fields into the new configuration");
}

static void CheckPluginManager()
{
    var plugin = new FakePlugin("description", systemDefined: false);
    var host = new PluginHost(plugin);
    using var form = new TFrmPlugManager(host);
    form.FocusPlugin(0);
    Check(form.UnloadButton.Enabled && !form.LoadButton.Enabled,
        "plugin manager enables unload only for a loaded non-system plugin");
    form.PluginInfo.Clear();
    form.RefreshPluginInfo(plugin);
    Check(form.PluginInfo.Text.Contains("registered menu", StringComparison.Ordinal) &&
          form.PluginInfo.Text.Contains("condition command", StringComparison.Ordinal) &&
          form.PluginInfo.Text.Contains("action command", StringComparison.Ordinal),
        "plugin manager renders registered menu, condition, and action details");
    Check(form.UnloadSelectedPlugin() && host.Removed == plugin && plugin.Disposed &&
          host.Assignments.SequenceEqual(["4:null"]),
        "plugin manager removes, disposes, and clears the configured slot on unload");

    form.FocusPlugin(0);
    host.LoadResult = new FakePlugin("loaded", systemDefined: true);
    Check(form.LoadSelectedPlugin() && host.LoadedId == 4 && form.Entries[0].Plugin == host.LoadResult,
        "plugin manager loads through the configured plugin id");
    Check(!form.UnloadSelectedPlugin(), "plugin manager leaves system-defined plugins loaded");
}

static void CheckStorageItems()
{
    var host = new StorageHost();
    using var form = new TFrmStorageItemsView(host);
    form.UserList.SelectedIndex = 0;
    form.OnUserSelected();
    Check(form.StorageItems.Items.Count == 2 && form.StorageItems.Items[0].SubItems[2].Text == "101" &&
          form.StorageItems.Items[1].SubItems[3].Text == "9",
        "storage view renders item make index, one-based item index, and item rows");
    Check(form.SearchUser("alice") == 0 && form.SearchUser("Ali") == -1,
        "storage search finds the first exact case-insensitive name without partial matching");
    form.UserList.SelectedIndex = 1;
    form.OnUserSelected();
    Check(form.SelectedUserName == "Bob" && host.LastOfflineUser == "Bob" && form.StorageItems.Items.Count == 1,
        "storage view loads the offline user's database rows when no player is online");
}

static void CheckShopAggregation()
{
    var report = UserShopMoneyTotalAggregator.Aggregate(
    [
        new("Alice", 0, 10), new("ALICE", 1, 20), new("Bob", 4, 7), new("Bob", 9, 100)
    ]);
    Check(report.Rows.Count == 2 && report.Rows[0].MasterName == "Alice" &&
          report.Rows[0].Amounts.SequenceEqual([10L, 20L, 0L, 0L, 0L]) &&
          report.Rows[1].Amounts.SequenceEqual([0L, 0L, 0L, 0L, 7L]),
        "shop totals group adjacent ASCII case-insensitive names and ignore unsupported money types");
    Check(report.Totals.SequenceEqual([10L, 20L, 0L, 0L, 7L]),
        "shop totals sum each accepted money type");

    var unicodeCase = UserShopMoneyTotalAggregator.Aggregate([new("ä", 0, 1), new("Ä", 0, 2)]);
    Check(unicodeCase.Rows.Count == 2,
        "shop aggregation uses Delphi's ASCII-only SameText comparison for non-ASCII names");
    var emptyFinalGroup = UserShopMoneyTotalAggregator.Aggregate([new("", 2, 3)]);
    Check(emptyFinalGroup.Rows.Count == 1 && emptyFinalGroup.Rows[0].MasterName.Length == 0,
        "shop aggregation preserves Delphi's final nonzero empty-name group flush");
}

sealed class DropLogHost : IItemDropLogHost
{
    public string ItemDropLogDirectory => "logs/";
    public Encoding LegacyEncoding => Encoding.UTF8;
    public string? LastPath { get; private set; }
    public int ShowCount { get; private set; }
    public bool FileExists(string fileName) { LastPath = fileName; return true; }
    public IReadOnlyList<string> ReadAllLines(string fileName, Encoding encoding) =>
        ["2024-01-01 01:02:03 Alice Orc forest 1 2"];
    public DialogResult ShowModal(Form form) { ShowCount++; return DialogResult.Cancel; }
}

sealed class PetHost : IPetEditorHost
{
    public IReadOnlyList<MonsterInfo> Monsters { get; } = [];
    public IReadOnlyList<string> EffectImages { get; } = [];
    public IList<GamePetConfig> GamePetConfigs { get; } = new List<GamePetConfig>();
    public IDictionary<string, object> Settings { get; } = new Dictionary<string, object>(StringComparer.Ordinal);
    public uint[] PetNeedExps { get; } = new uint[1001];
    public uint[] OldPetNeedExps { get; } = new uint[1001];
    public bool ClientPickItemsKeyEnabled => true;
    public void SaveGamePetsConfig() { }
    public void WriteSetupValue(string key, object value) { }
    public void WritePetExperience(string key, uint value) { }
    public void SendServerConfig() { }
}

sealed class FakePlugin(string description, bool systemDefined) : IPlugManagerPlugin
{
    public string Description { get; } = description;
    public bool IsSystemDefined { get; } = systemDefined;
    public bool Disposed { get; private set; }
    public string GetRegisteredMenus() => "registered menu";
    public void Dispose() => Disposed = true;
}

sealed class PluginHost(FakePlugin plugin) : IPlugManagerHost
{
    public FakePlugin? LoadResult { get; set; }
    public IPlugManagerPlugin? Removed { get; private set; }
    public int? LoadedId { get; private set; }
    public List<string> Assignments { get; } = [];
    public IReadOnlyList<PlugManagerEntry> GetConfiguredPlugins() => [new(4, "plugin", plugin)];
    public IPlugManagerPlugin? LoadPlugin(int configuredIndex) { LoadedId = configuredIndex; return LoadResult; }
    public void SetConfiguredPlugin(int configuredIndex, IPlugManagerPlugin? value) => Assignments.Add($"{configuredIndex}:{(value is null ? "null" : "plugin")}");
    public void Remove(IPlugManagerPlugin value) => Removed = value;
    public string GetHookConditionCommandList(IPlugManagerPlugin value) => "condition command";
    public string GetHookActionCommandList(IPlugManagerPlugin value) => "action command";
}

sealed class StorageHost : IStorageItemsViewHost
{
    private readonly List<StorageUserItem> aliceItems = [new() { MakeIndex = 101, ItemIndex = 7, Dura = 20, DuraMax = 40 }, new() { MakeIndex = 102, ItemIndex = 8, Dura = 30, DuraMax = 50 }];
    public string? LastOfflineUser { get; private set; }
    public IReadOnlyList<string> GetAllHumanNames() => ["Alice", "Bob"];
    public IList<StorageUserItem>? GetOnlineStorageItems(string userName) => userName == "Alice" ? aliceItems : null;
    public IReadOnlyList<StorageUserItem> LoadOfflineStorageItems(string userName, out int storageId)
    {
        LastOfflineUser = userName;
        storageId = 9;
        return [new() { MakeIndex = 201, ItemIndex = 2, Dura = 5, DuraMax = 10 }];
    }
    public string? GetStandardItemName(int itemIndex) => $"item-{itemIndex}";
    public bool DeleteStorageItem(int storageId, string userName, int makeIndex, int databaseItemIndex) => true;
    public bool ClearStorageItems(int storageId, string userName) => true;
    public bool ConfirmDeleteAll(string text, string caption, IWin32Window owner) => true;
}
