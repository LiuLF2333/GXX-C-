using GameOfGeeM2.CSharp.M2Engine.Forms;
using System.IO;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string delphiDfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Delphi", "CastleManage.dfm"));
string saveButtonBlock = GetObjectBlock(delphiDfm, "object ButtonSave: TButton");
Check(!saveButtonBlock.Contains("Enabled = False", StringComparison.Ordinal), "DFM save button keeps its enabled default");

var host = new FakeHost();
var castle = new FakeCastle("cfg/sabuk", "沙巴克")
{
    OwnerGuildName = "测试行会",
    TotalGold = 12345,
    TodayIncome = 678,
    TechLevel = 4,
    Power = 9,
    PalaceMap = "3",
    HomeMap = "0",
    HomeX = 100,
    HomeY = 200,
    SecretMap = "4"
};
castle.MainDoorUnit = new FakeUnit("城门", 10, 20, new FakeObject("城门实体", 11, 21, 10, 100), CastleDoorStatus.Damaged, true);
castle.LeftWallUnit = new FakeUnit("左墙", 12, 22, null);
castle.Attackers.Add(new FakeAttacker("进攻行会", new DateTime(2026, 12, 20)));
host.Castles.Add(castle);
host.Guilds.Add("guild-1");
host.Guilds.Add("guild-2");

using var form = new CastleManageForm(host);
Check(!form.StartWarEnabled && !form.StopWarEnabled, "war buttons start disabled per DFM");
Check(form.SaveEnabled, "save button starts enabled because the DFM does not disable it");
form.Open();
Check(host.ModalCalls == 1 && form.TimerEnabled, "Open should start timer and delegate modal presentation");
Check(form.SaveEnabled && form.PageControl.SelectedIndex == 0, "Open resets save and page state");
Check(form.PageControl.TabPages.Cast<TabPage>().Select(page => page.Text)
    .SequenceEqual(new[] { "基本状态", "守卫状态", "设置", "攻城申请" }), "tab captions match the Delphi form");
Check(!form.WarStatusControl.Enabled && form.WarStatusControl.ReadOnly, "war status remains disabled/read-only per DFM");
Check(form.CastleListControl.Items.Count == 1, "castle list snapshot");
form.TimerTick();
Check(!form.TimerEnabled && ReferenceEquals(form.CurrentCastle, castle), "first timer selects first castle");
Check(form.GuardRows.Count == 6, "main/three walls plus two fixed sample defense slots");
Check(form.GuardRows[0][1] == "城门实体" && form.GuardRows[0][3] == "10/100" && form.GuardRows[0][4] == "损坏", "live main door row/status");
Check(form.GuardRows[1][1] == "左墙" && form.GuardRows[1][3] == "0/0", "unspawned wall uses configured name and zero HP");
Check(form.WarStatusText == "停战中...", "peace status text");
Check(form.AttackRows.Count == 1 && form.AttackRows[0][1] == "进攻行会", "attacker list formatting");

form.HomeMapInput.Text = "home-new";
form.PalaceMapInput.Text = "palace-new";
form.SecretMapInput.Text = "secret-new";
form.HomeXInput.Value = 321;
form.HomeYInput.Value = 654;
form.SaveCastleSettings();
Check(castle.HomeMap == "home-new" && castle.PalaceMap == "palace-new" && castle.SecretMap == "secret-new", "editable map values persisted");
Check(castle.HomeX == 321 && castle.HomeY == 654 && castle.SaveCalls == 1 && !form.SaveEnabled, "coordinates saved and button disabled");

form.StartWar();
Check(castle.AddedGuilds.SequenceEqual(new object[] { "guild-1", "guild-2" }), "all guilds become applicants before war");
Check(castle.SaveCalls == 2 && castle.StartCalls == 1 && form.WarStatusText == "攻城中...", "war starts after save and refreshes state");
form.StopWar();
Check(castle.StopCalls == 1 && form.WarStatusText == "停战中...", "war stop refreshes state");

form.SelectAttack(0);
Check(form.SelectedAttacker is not null, "attack row selection stores attacker identity");
form.OpenAttackEditor(isNew: false);
Check(host.EditorCalls == 1 && !host.LastEditorWasNew && host.LastEditorTop == form.Top - 50 && host.LastEditorLeft == form.Left + 150, "edit form position and mode");
host.Confirm = false;
form.DeleteSelectedAttacker();
Check(castle.Attackers.Count == 1 && host.Disposed.Count == 0, "cancel leaves attacker intact");
host.Confirm = true;
form.DeleteSelectedAttacker();
Check(castle.Attackers.Count == 0 && castle.SaveCalls == 3 && host.Disposed.Count == 1 && form.SelectedAttacker is null, "confirmed delete removes, saves, disposes and clears selection");

castle.UnderWar = true;
form.RefreshCastleInfo();
Check(!form.StartWarEnabled && form.StopWarEnabled, "war button states reflect current status");
form.Open();
Check(form.CastleListControl.Items.Count == 2 && form.CastleListControl.Items[1].Text == "0",
    "a second Open appends castles while restarting row numbers at zero per Delphi RefCastleList");
Console.WriteLine("CastleManage form and operation checks passed.");

static string GetObjectBlock(string source, string marker)
{
    int start = source.IndexOf(marker, StringComparison.Ordinal);
    if (start < 0) throw new InvalidOperationException($"Missing DFM object {marker}");
    int end = source.IndexOf("\n          end", start, StringComparison.Ordinal);
    if (end < 0) throw new InvalidOperationException($"Missing end of DFM object {marker}");
    return source[start..end];
}

sealed class FakeHost : ICastleManageHost
{
    public List<ICastleManageCastle> Castles { get; } = [];
    public List<object> Guilds { get; } = [];
    public List<ICastleManageAttacker> Disposed { get; } = [];
    public bool Confirm { get; set; }
    public int ModalCalls { get; private set; }
    public int EditorCalls { get; private set; }
    public int LastEditorTop { get; private set; }
    public int LastEditorLeft { get; private set; }
    public bool LastEditorWasNew { get; private set; }
    public IReadOnlyList<ICastleManageCastle> SnapshotCastles() => Castles.ToArray();
    public IReadOnlyList<object> SnapshotGuilds() => Guilds.ToArray();
    public bool ConfirmDelete(string message, string caption) => Confirm;
    public void OpenAttackApplicationEditor(Form owner, int top, int left, bool isNew)
    {
        EditorCalls++; LastEditorTop = top; LastEditorLeft = left; LastEditorWasNew = isNew;
    }
    public void DisposeAttacker(ICastleManageAttacker attacker) => Disposed.Add(attacker);
    public void ShowModal(Form form) => ModalCalls++;
}

sealed class FakeCastle(string configDirectory, string name) : ICastleManageCastle
{
    public string ConfigDirectory { get; } = configDirectory;
    public string Name { get; } = name;
    public string OwnerGuildName { get; set; } = "";
    public int TotalGold { get; set; }
    public int TodayIncome { get; set; }
    public int TechLevel { get; set; }
    public int Power { get; set; }
    public string PalaceMap { get; set; } = "";
    public string HomeMap { get; set; } = "";
    public int HomeX { get; set; }
    public int HomeY { get; set; }
    public string SecretMap { get; set; } = "";
    public bool UnderWar { get; set; }
    public bool StartWarPending { get; set; } = true;
    public ICastleManageUnit MainDoor => MainDoorUnit;
    public ICastleManageUnit LeftWall => LeftWallUnit;
    public ICastleManageUnit CenterWall => CenterWallUnit;
    public ICastleManageUnit RightWall => RightWallUnit;
    public FakeUnit MainDoorUnit { get; set; } = new("城门", 0, 0, null, CastleDoorStatus.Closed, true);
    public FakeUnit LeftWallUnit { get; set; } = new("左墙", 0, 0, null);
    public FakeUnit CenterWallUnit { get; set; } = new("中墙", 0, 0, null);
    public FakeUnit RightWallUnit { get; set; } = new("右墙", 0, 0, null);
    public IReadOnlyList<ICastleManageUnit> Archers { get; } = [new FakeUnit("弓箭手1", 1, 1, null)];
    public IReadOnlyList<ICastleManageUnit> Guards { get; } = [new FakeUnit("守卫1", 2, 2, null)];
    public IList<ICastleManageAttacker> Attackers { get; } = new List<ICastleManageAttacker>();
    public List<object> AddedGuilds { get; } = [];
    public int SaveCalls { get; private set; }
    public int StartCalls { get; private set; }
    public int StopCalls { get; private set; }
    public void Save() => SaveCalls++;
    public void AddAttacker(object guild, int mode) => AddedGuilds.Add(guild);
    public void StartWar() { StartCalls++; UnderWar = true; }
    public void StopWar() { StopCalls++; UnderWar = false; }
}

sealed class FakeUnit(string name, int x, int y, ICastleManageBaseObject? live, CastleDoorStatus status = CastleDoorStatus.Closed, bool door = false) : ICastleManageUnit
{
    public string Name { get; } = name;
    public int X { get; } = x;
    public int Y { get; } = y;
    public ICastleManageBaseObject? BaseObject { get; } = live;
    public CastleDoorStatus DoorStatus { get; } = status;
    public bool IsMainDoor { get; } = door;
}

sealed class FakeObject(string characterName, int x, int y, int hp, int maxHp) : ICastleManageBaseObject
{
    public string CharacterName { get; } = characterName;
    public int X { get; } = x;
    public int Y { get; } = y;
    public int Hp { get; } = hp;
    public int MaxHp { get; } = maxHp;
}

sealed class FakeAttacker(string guildName, DateTime attackDate) : ICastleManageAttacker
{
    public string GuildName { get; } = guildName;
    public DateTime AttackDate { get; } = attackDate;
}
