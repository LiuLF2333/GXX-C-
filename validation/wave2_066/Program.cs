using GameOfGeeM2.CSharp.LoginSrv;
using System.Windows.Forms;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
static void Eq<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual)) throw new InvalidOperationException($"{message}: {actual} != {expected}");
}

var host = new FakeHost();
var form = new TFrmDataManager(host);
form.RoleSearchBox.Text = "Hero";
form.RoleFuzzyCheckBox.Checked = true;
form.SearchRole();
Eq(RoleSearchMode.Fuzzy, host.LastMode, "fuzzy role mode");
Eq(3, form.Results.Count, "human then heroes combined");
Check(!form.Results[0].IsHero && !form.Results[1].IsHero && form.Results[2].IsHero, "human results precede hero results");
Eq("女", TFrmDataManager.GetCellText(form.Results[0], 5), "sex formatting");
Eq("道士", TFrmDataManager.GetCellText(form.Results[0], 6), "job formatting");
Eq("4294967295", TFrmDataManager.GetCellText(form.Results[0], 7), "uint level formatting");
Check(form.HandleRoleKeyPress('\r'), "role enter consumed");
Eq(4, host.RoleNameSearchCalls, "enter triggers role search");
Check(!form.HandleRoleKeyPress('x'), "ordinary key not consumed");

Check(form.SelectRole(0), "select enabled human");
Check(form.DisableHumanButton.Enabled && !form.EnableHumanButton.Enabled && form.EditDataButton.Enabled, "enabled-human action state");
host.ConfirmResult = true;
host.SetEnabledResult = true;
Check(form.DisableSelectedHuman(), "disable succeeds");
Eq(2, host.LastDeleteFlags, "disable ORs bit 2");
Check(!form.DisableHumanButton.Enabled && form.EnableHumanButton.Enabled, "disabled-human action state");
Check(form.EnableSelectedHuman(), "enable succeeds");
Eq(0, host.LastDeleteFlags, "enable clears only bit 2");

Check(form.SelectRole(1), "select disabled human");
Check(!form.DisableHumanButton.Enabled && form.EnableHumanButton.Enabled, "disabled human action state");
Check(form.EnableSelectedHuman(), "enable restores disabled human");
Eq(1, host.LastDeleteFlags, "enable clears only enable-disable bit and preserves delete bit");
Check(form.SelectRole(2), "select hero");
Check(!form.DisableHumanButton.Enabled && !form.EnableHumanButton.Enabled && form.EditDataButton.Enabled, "hero cannot be enabled/disabled");
Check(form.EditSelectedRole(), "hero edit dispatched");
Eq("HeroA", host.EditedHero, "hero editor route");
Check(form.DeleteSelectedRole(), "hero delete succeeds");
Eq("HeroA", host.ErasedHero, "hero delete route");
Eq(2, form.Results.Count, "deleted hero removed from visible results");
Check(form.SelectRole(0) && form.DeleteSelectedRole(), "human delete succeeds");
Eq("HumanA", host.ErasedHuman, "human delete route");

form.AccountSearchBox.Text = "acct";
form.AccountFuzzyCheckBox.Checked = false;
form.SearchAccount();
Eq(RoleSearchMode.Complete, host.LastMode, "exact account mode");
Check(!form.DisableHumanButton.Enabled && !form.EnableHumanButton.Enabled && !form.EditDataButton.Enabled, "account search disables actions before focus change");
int oldCount = form.Results.Count;
form.RoleSearchBox.Text = "";
form.SearchRole();
Eq(oldCount, form.Results.Count, "empty role search keeps previous rows");
form.AccountSearchBox.Text = "";
form.SearchAccount();
Eq(oldCount, form.Results.Count, "empty account search keeps previous rows");
Check(!form.HandleAccountKeyPress('x') && form.HandleAccountKeyPress('\r'), "account enter handling");
Check(form.SelectRole(0) && form.EditSelectedRole(), "human edit selection");
Check(host.EditedHuman == "HumanA", "human editor route");
Eq(new System.Drawing.Size(576, 362), form.ClientSize, "DFM client size");
Console.WriteLine("LoginSrv DataManager behavior checks passed.");

sealed class FakeHost : IRoleDataManagerHost
{
    public RoleSearchMode LastMode { get; private set; }
    public int RoleNameSearchCalls { get; private set; }
    public bool ConfirmResult { get; set; }
    public bool SetEnabledResult { get; set; }
    public int LastDeleteFlags { get; private set; } = -1;
    public string? EditedHero { get; private set; }
    public string? EditedHuman { get; private set; }
    public string? ErasedHero { get; private set; }
    public string? ErasedHuman { get; private set; }
    public IReadOnlyList<RoleSearchResult> SearchHumansByAccount(string account, RoleSearchMode mode) { LastMode = mode; return [Human]; }
    public IReadOnlyList<RoleSearchResult> SearchHeroesByAccount(string account, RoleSearchMode mode) { LastMode = mode; return [HeroA]; }
    public IReadOnlyList<RoleSearchResult> SearchHumansByName(string roleName, RoleSearchMode mode) { LastMode = mode; RoleNameSearchCalls++; return [Human, HumanDisabled]; }
    public IReadOnlyList<RoleSearchResult> SearchHeroesByName(string roleName, RoleSearchMode mode) { LastMode = mode; RoleNameSearchCalls++; return [HeroA]; }
    public bool SetHumanEnabled(string account, string roleName, int deleteFlags) { LastDeleteFlags = deleteFlags; return SetEnabledResult; }
    public bool EraseHuman(string account, string roleName) { ErasedHuman = roleName; return true; }
    public bool EraseHero(string roleName) { ErasedHero = roleName; return true; }
    public void EditHuman(string account, string roleName) => EditedHuman = roleName;
    public void EditHero(string roleName) => EditedHero = roleName;
    public bool Confirm(string message, string caption) => ConfirmResult;
    public void ShowInformation(string message, string caption) { }
    private static RoleSearchResult Human => new("account", "HumanA", false, 0, 1, 2, uint.MaxValue);
    private static RoleSearchResult HumanDisabled => new("account", "HumanB", false, 3, 0, 1, 20);
    private static RoleSearchResult HeroA => new("account", "HeroA", true, 0, 1, 0, 10);
}









