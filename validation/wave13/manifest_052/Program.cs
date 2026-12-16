using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

ApplicationConfiguration.Initialize();
CheckManifestAssignment();
CheckShopForm();
CheckHeroViewer();
CheckKernelViewer();
CheckLevelEditor();
CheckViewList();
Console.WriteLine("Wave13 manifest 052 checks passed.");

static void CheckManifestAssignment()
{
    using JsonDocument audit = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "audit-assignments.json")));
    JsonElement assignment = audit.RootElement.GetProperty("tasks").EnumerateArray()
        .Single(task => task.GetProperty("id").GetString() == "052");
    string[] sources =
    [
        "M2Engine\\Forms\\uFrmUserShopView.pas",
        "M2Engine\\Forms\\ViewHeroRcd.pas",
        "M2Engine\\Forms\\ViewKernelInfo.pas",
        "M2Engine\\Forms\\ViewLevel.pas",
        "M2Engine\\Forms\\ViewList.pas"
    ];
    string[] candidates =
    [
        "CSharpPort\\staged\\M2Engine\\Forms\\uFrmUserShopView.cs",
        "CSharpPort\\staged\\M2Engine\\Forms\\ViewHeroRcd.cs",
        "CSharpPort\\staged\\M2Engine\\Forms\\ViewKernelInfo.cs",
        "CSharpPort\\staged\\M2Engine\\Forms\\ViewLevel.cs",
        "CSharpPort\\staged\\M2Engine\\Forms\\ViewList.cs"
    ];
    var actual = assignment.GetProperty("files").EnumerateArray().ToArray();
    Check(actual.Length == sources.Length, "manifest 052 has exactly five assigned source files");
    for (int index = 0; index < sources.Length; index++)
    {
        Check(actual[index].GetProperty("source").GetString() == sources[index], $"manifest source order and identity {index}");
        Check(actual[index].GetProperty("stagedCandidates").EnumerateArray().Select(path => path.GetString()).SequenceEqual([candidates[index]]),
            $"manifest staged candidate identity {index}");
        Check(File.Exists(Path.Combine(AppContext.BaseDirectory, $"Delphi-{Path.GetFileName(sources[index])}")),
            $"Delphi source copied for candidate {index}");
    }

    string hero = ReadDelphi("Delphi-ViewHeroRcd.pas");
    foreach (string routine in new[] { "ShowHumanInfo", "ShowUserItems", "ShowBagItems", "ShowUseMagic" })
    {
        int start = hero.IndexOf($"procedure TFrmHeroFDBViewer.{routine}", StringComparison.Ordinal);
        Check(start >= 0, $"Delphi {routine} source routine exists");
        int end = hero.IndexOf("end;", start, StringComparison.Ordinal);
        string body = hero[start..(end < 0 ? hero.Length : end)];
        Check(body.Contains("(*", StringComparison.Ordinal), $"Delphi {routine} record-population body is commented out");
    }
    Check(ReadDelphi("Delphi-ViewLevel.pas").Contains("ShowModal;", StringComparison.Ordinal), "ViewLevel source opens modally");
    Check(ReadDelphi("Delphi-ViewKernelInfo.pas").Replace("\r\n", "\n", StringComparison.Ordinal)
            .Contains("Timer.Enabled := True;\n  ShowModal;\n  Timer.Enabled := False;", StringComparison.Ordinal),
        "kernel Open source uses straight-line timer/modal/timer order");
    Check(ReadDelphi("Delphi-ViewList.pas").Contains("pgcViewList.ActivePageIndex := Node.StateIndex;", StringComparison.Ordinal),
        "ViewList source selects the page indexed by the tree node");
}

static void CheckShopForm()
{
    CultureInfo original = CultureInfo.CurrentCulture;
    try
    {
        var turkish = CultureInfo.GetCultureInfo("tr-TR");
        CultureInfo.CurrentCulture = turkish;
        var host = new ShopHost(new UserShopViewRecord(71, "ıPEK", "Old", new DateTime(2025, 2, 3)));
        using var form = new TFrmUserShopView(host);
        form.CreateControl();
        form.ShopItems.CreateControl();
        Check(form.ClientSize == new System.Drawing.Size(528, 435), "shop form preserves DFM client dimensions");
        Check(form.ShopItems.Items[0].SubItems[3].Text == new DateTime(2025, 2, 3).ToString("yyyy/MM/dd", turkish),
            "shop creation date uses the current Delphi date separator");
        Check(form.SearchByUser("Ipek") == 0, "shop search uses current-culture Delphi SameText");
        InvokePrivate(form, "ItemsOnItemSelectionChanged", form.ShopItems,
            new ListViewItemSelectionChangedEventArgs(form.ShopItems.Items[0], 0, true));
        Check(form.SelectedShopId == 71 && form.SelectedUserName == "ıPEK", "shop selection records the matched row");
        Check(form.RenameSelectedShop("\u00A0Shop\u00A0"), "selected shop rename follows the confirmed success path");
        Check(host.LastRename == "\u00A0Shop\u00A0", "Delphi Trim preserves nonbreaking edge spaces");
        Check(host.Messages.SequenceEqual(["店铺改名成功"]), "successful rename displays the source success message");
    }
    finally { CultureInfo.CurrentCulture = original; }
}

static void CheckHeroViewer()
{
    using var form = new TFrmHeroFDBViewer(new HeroHost());
    Check(form.PageControlHero.SelectedIndex == 4, "hero viewer selects Delphi's initial outer page");
    Check(form.GetUserItemGrid(0).Rows[1].Cells[0].Value?.ToString() == "衣服", "hero equipment rows preserve fixed slot labels");
    Check(form.GetBagItemGrid(2).Rows.Count == 63, "hero bag grid retains its source row count");
    form.ShowUserItem(1, 0, new HeroRecordItemView(7, 42, 3, 9));
    Check(form.GetUserItemGrid(0).Rows[1].Cells[1].Value?.ToString() == "42" &&
          form.GetUserItemGrid(0).Rows[1].Cells[3].Value?.ToString() == "3/9" &&
          form.GetUserItemGrid(0).Rows[1].Cells[4].Value?.ToString() == "Item-7",
        "hero equipment formatter writes make index, durability and host item name");
    form.ShowBagItem(2, 1, "Slot", new HeroRecordItemView(0, 99, 1, 2));
    Check(form.GetBagItemGrid(1).Rows[2].Cells[0].Value?.ToString() == "Slot" &&
          form.GetBagItemGrid(1).Rows[2].Cells[1].Value?.ToString() == string.Empty,
        "empty bag row retains the slot label and clears item cells");
    form.ShowHumData();
    Check(form.PageControlHero.SelectedIndex == 0, "ShowHumData resets the outer tab to its source index");
}

static void CheckKernelViewer()
{
    var host = new KernelHost();
    var controller = new ViewKernelInfoController(host);
    KernelInfoDisplaySnapshot initial = controller.Initialize();
    Check(host.ResetCount == 1 && initial.ThreadRows.Count == 5 &&
          initial.ThreadRows[0].SequenceEqual(["序号", "描述", "句柄", "线程ID", "运行时间", "CPU占用"]) &&
          initial.ThreadRows.Skip(1).All(row => row.Count == 0),
        "kernel form initialization preserves the VCL five-row grid default, clears metrics, and sets source headers");
    KernelInfoDisplaySnapshot display = controller.Refresh();
    Check(display.Values["EditGlobalVal10"] == "10" && display.Values["EditWinLotteryLevel6"] == "6",
        "kernel refresh projects all lottery and global counters");
    Check(display.ThreadRows[1].SequenceEqual(["0", "worker", "15", "17", "40/8/60", "9/9"]) && host.MaxCpuUsage == 9,
        "kernel refresh updates observed maximum CPU and preserves displayed thread fields");
    Check(display.ClearedMemoryCountRows.SequenceEqual([2, 3, 4]), "kernel timer clears exactly the source memory-count rows");

    ViewKernelInfoForm? form = null;
    form = new ViewKernelInfoForm(host, _ =>
    {
        Check(form!.TimerEnabled, "kernel modal display runs with the refresh timer enabled");
        return DialogResult.Cancel;
    });
    using (form)
    {
        Check(form.Open() == DialogResult.Cancel && !form.TimerEnabled, "kernel Open disables the timer after the modal form closes");
    }
}

static void CheckLevelEditor()
{
    string root = Path.Combine(Path.GetTempPath(), $"manifest052-{Guid.NewGuid():N}");
    Directory.CreateDirectory(root);
    var host = new LevelHost(root);
    using var form = new ViewLevel(host);
    InvokePrivate(form, "PopulateLevels");
    var baseEditors = (NumericUpDown[])ReadField(form, "_baseValues");
    var addEditors = (NumericUpDown[])ReadField(form, "_addValues");
    baseEditors[1].Value = 23;
    addEditors[2].Value = 31;
    Check(host.Configuration.HumAbil[0].Base[0].AC2 == 23 && host.Configuration.HumAbil[0].Add.MAC1 == 31,
        "level editor fields write the selected base/add stat and job");
    Check(host.Player.Initializations == 1 && host.Hero.Initializations == 1 && host.Player.Map == ("0", 330, 266),
        "preview actors initialize at the source map and coordinates");

    InvokePrivate(form, "InitializeCustomLevels");
    Check(host.ConfirmedInitializations == 1 && host.Configuration.HumAbil[2].Base[999].AC1 == 3000 &&
          host.Configuration.HeroAbil[1].Base[10].MaxHP == 1_001_011,
        "custom-level initialization fills all player/hero jobs and levels from host recalculation");
    host.Configuration.HumAbil[0].Base[0].AC2 = 23;
    host.Configuration.HumAbil[0].Add.MAC1 = 31;

    InvokePrivate(form, "SaveConfiguration");
    string ini = File.ReadAllText(Path.Combine(root, "BaseAbil.ini"));
    Check(ini.Contains("[Hum_0]", StringComparison.Ordinal) && ini.Contains("AC2_1=23", StringComparison.Ordinal) &&
          ini.Contains("[Hero_2]", StringComparison.Ordinal) && ini.Contains("MaxHP_1000=1003000", StringComparison.Ordinal) &&
          ini.Contains("AddMAC1=31", StringComparison.Ordinal),
        "level save writes indexed Hum/Hero sections, base levels and add abilities");
    InvokePrivate(form, "DisposePreviewActors");
    Check(host.Player.DisposeCount == 1 && host.Hero.DisposeCount == 1, "level preview actors release through the form cleanup path");
    Directory.Delete(root, recursive: true);
}

static void CheckViewList()
{
    CultureInfo original = CultureInfo.CurrentCulture;
    try
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
        MethodInfo normalize = typeof(ViewListForm).GetMethod("NormalizeFilter", BindingFlags.Static | BindingFlags.NonPublic)!;
        var normalized = (List<string>)normalize.Invoke(null, [new[] { "I", "ı", "X", "x" }])!;
        Check(normalized.SequenceEqual(["ı", "x"]), "ViewList filter save uses Delphi culture-aware lowercase and SameText deduplication");
    }
    finally { CultureInfo.CurrentCulture = original; }

    var host = new ViewListHost();
    using var form = new ViewListForm(host);
    form.RefreshFromHost();
    InvokeProtected(form, "OnLoad", EventArgs.Empty);
    Check(host.LoadCount == 1, "explicit ViewList Open refresh is not repeated by the WinForms Load event");
    Check(form.ClientSize == new System.Drawing.Size(910, 610) && form.Controls.OfType<TabControl>().Single().TabPages.Count >= 19,
        "ViewList preserves its intended administration page surface");
}

static string ReadDelphi(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, name));
static object ReadField(object target, string name) => target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(target)!;
static void InvokePrivate(object target, string name, params object[]? args) =>
    target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(target, args);
static void InvokeProtected(object target, string name, params object[] args) => target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(target, args);
static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException("FAILED: " + message);
}

sealed class ShopHost(UserShopViewRecord record) : IUserShopViewHost
{
    public string? LastRename { get; private set; }
    public List<string> Messages { get; } = [];
    public IReadOnlyList<UserShopViewRecord> GetAllShops() => [record];
    public bool ShopNameExists(string shopName) => false;
    public bool ContainsForbiddenShopName(string shopName) => false;
    public bool ConfirmRename(string prompt, string caption, IWin32Window owner) => prompt.Contains("ıPEK", StringComparison.Ordinal) && caption == "确认改名";
    public bool RenameShop(int shopId, string newShopName) { LastRename = newShopName; return shopId == 71; }
    public void ShowMessage(string text, IWin32Window owner) => Messages.Add(text);
}

sealed class HeroHost : IHeroRecordViewerHost
{
    public string GetStandardItemName(int itemIndex) => $"Item-{itemIndex}";
}

sealed class KernelHost : IViewKernelInfoHost
{
    public int ResetCount { get; private set; }
    public int MaxCpuUsage { get; private set; }
    public void ResetConfiguredThreadMetrics() => ResetCount++;
    public KernelConfigurationSnapshot ReadConfiguration() => new(1, 2, 3, 4, 5, 6, 7, 8, [1, 2, 3, 4, 5, 6], [1, 2, 3, 4, 5, 6, 7, 8, 9, 10]);
    public IReadOnlyList<KernelThreadSnapshot> ReadThreads() => [new("worker", 15, 17, 40, 8, 60, 9, 2)];
    public void SetThreadMaxCpuUsage(int index, int value) { if (index == 0) MaxCpuUsage = value; }
}

sealed class LevelHost(string root) : IViewLevelHost
{
    public BaseAbilityConfig Configuration { get; } = new();
    public string SelfFilePath => root;
    public string ConfigFileName => "BaseAbil.ini";
    public int ConfirmedInitializations { get; private set; }
    public PreviewActor Player { get; } = new(isHero: false);
    public PreviewActor Hero { get; } = new(isHero: true);
    private int _playersCreated;
    private int _heroesCreated;
    public ILevelPreviewActor CreatePlayer() => _playersCreated++ == 0 ? Player : new PreviewActor(isHero: false);
    public ILevelPreviewActor CreateHero() => _heroesCreated++ == 0 ? Hero : new PreviewActor(isHero: true);
    public bool ConfirmInitializeCustomLevels(IWin32Window owner) { ConfirmedInitializations++; return true; }
}

sealed class PreviewActor(bool isHero) : ILevelPreviewActor
{
    public int Job { get; set; }
    public int Level { get; set; }
    public bool IsDummy { get; set; }
    public long MaxExp => Level * 100L;
    public long HP => 1;
    public long MP => 2;
    public long Weight => 3;
    public long WearWeight => 4;
    public long HandWeight => 5;
    public BaseAbility Current { get; } = new();
    public int Initializations { get; private set; }
    public int DisposeCount { get; private set; }
    public (string Map, int X, int Y) Map { get; private set; }
    public void InitializeAtMap(string mapName, int x, int y) { Initializations++; Map = (mapName, x, y); }
    public void RecalculateLevelAbilities(bool force) { }
    public void RecalculateAbilities()
    {
        Current.AC1 = Job * 1000L + Level;
        Current.MaxHP = (isHero ? 1_000_000L : 0L) + Job * 1000L + Level;
    }
    public void HasLevelUp(int previousLevel, bool sendMessages) { }
    public void Dispose() => DisposeCount++;
}

sealed class ViewListHost : IViewListHost
{
    public int LoadCount { get; private set; }
    public ViewListSnapshot LoadSnapshot() { LoadCount++; return new ViewListSnapshot(); }
    public void SaveRuleList(ViewListCategory category, IReadOnlyList<string> values) { }
    public void SaveDisabledItemSources(IReadOnlyList<ViewListItemSource> values) { }
    public void SaveBindings(ViewListBindingKind kind, IReadOnlyList<ViewListItemBinding> values) { }
    public void SaveMonsterDropRules(IReadOnlyList<ViewListMonsterDropRule> values) { }
    public void SaveAdmins(IReadOnlyList<ViewListAdmin> values) { }
    public void SavePreviewMonsters(IReadOnlyList<ViewListPreviewMonster> values) { }
    public void SaveNameFilters(IReadOnlyList<string> nameFilters, IReadOnlyList<string> inputBoxFilters) { }
    public void SaveVerifyCodeSettings(string characters, int length, int timeout, int refreshCount, int failCount) { }
    public void WriteBool(string setupKey, bool value) { }
    public void WriteInteger(string setupKey, int value) { }
}
