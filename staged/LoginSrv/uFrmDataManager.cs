using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.LoginSrv;

public enum RoleSearchMode
{
    Complete,
    Fuzzy
}

/// <summary>Portable snapshot of TSerarchRoleData displayed in the original virtual tree.</summary>
public sealed record RoleSearchResult(
    string Account,
    string RoleName,
    bool IsHero,
    int IsDelete,
    int Sex,
    int Job,
    uint Level);

/// <summary>Database, role editor, and message-box boundary for the LoginSrv data manager.</summary>
public interface IRoleDataManagerHost
{
    IReadOnlyList<RoleSearchResult> SearchHumansByAccount(string account, RoleSearchMode mode);
    IReadOnlyList<RoleSearchResult> SearchHeroesByAccount(string account, RoleSearchMode mode);
    IReadOnlyList<RoleSearchResult> SearchHumansByName(string roleName, RoleSearchMode mode);
    IReadOnlyList<RoleSearchResult> SearchHeroesByName(string roleName, RoleSearchMode mode);
    bool SetHumanEnabled(string account, string roleName, int deleteFlags);
    bool EraseHuman(string account, string roleName);
    bool EraseHero(string roleName);
    void EditHuman(string account, string roleName);
    void EditHero(string roleName);
    bool Confirm(string message, string caption);
    void ShowInformation(string message, string caption);
}

/// <summary>
/// WinForms behavior port of LoginSrv/uFrmDataManager.pas. Search ordering and several source
/// quirks are intentional: human results precede hero results; an empty query leaves prior rows;
/// account search disables actions before querying while role search relies on focus change.
/// </summary>
public sealed class TFrmDataManager : Form
{
    private readonly IRoleDataManagerHost _host;
    private readonly TextBox _roleQuery = new();
    private readonly TextBox _accountQuery = new();
    private readonly CheckBox _fuzzyRole = new();
    private readonly CheckBox _fuzzyAccount = new();
    private readonly DataGridView _roles = new();
    private readonly Label _count = new();
    private readonly Button _createCharacter = new();
    private readonly Button _deleteRole = new();
    private readonly Button _searchRole = new();
    private readonly Button _disableHuman = new();
    private readonly Button _enableHuman = new();
    private readonly Button _editData = new();
    private readonly Button _searchAccount = new();
    private readonly List<RoleSearchResult> _results = new();

    public TFrmDataManager(IRoleDataManagerHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeSourceLayout();
        _roles.SelectionChanged += RolesOnSelectionChanged;
        _roles.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) EditRole(_results[e.RowIndex]); };
    }

    public DataGridView RoleGrid => _roles;
    public TextBox RoleSearchBox => _roleQuery;
    public TextBox AccountSearchBox => _accountQuery;
    public CheckBox RoleFuzzyCheckBox => _fuzzyRole;
    public CheckBox AccountFuzzyCheckBox => _fuzzyAccount;
    public Button DisableHumanButton => _disableHuman;
    public Button EnableHumanButton => _enableHuman;
    public Button EditDataButton => _editData;
    public Button DeleteRoleButton => _deleteRole;
    public IReadOnlyList<RoleSearchResult> Results => _results;

    public static void Show(IRoleDataManagerHost host, IWin32Window? owner = null)
    {
        using var form = new TFrmDataManager(host);
        if (owner is null) form.ShowDialog();
        else form.ShowDialog(owner);
    }

    /// <summary>Matches the source keypress handlers: Enter triggers search and is consumed.</summary>
    public bool HandleRoleKeyPress(char key)
    {
        if (key != '\r') return false;
        SearchRole();
        return true;
    }

    public bool HandleAccountKeyPress(char key)
    {
        if (key != '\r') return false;
        SearchAccount();
        return true;
    }

    public void SearchRole()
    {
        string role = _roleQuery.Text;
        if (role.Length == 0) return;
        _results.Clear();
        RoleSearchMode mode = _fuzzyRole.Checked ? RoleSearchMode.Fuzzy : RoleSearchMode.Complete;
        _results.AddRange(_host.SearchHumansByName(role, mode) ?? Array.Empty<RoleSearchResult>());
        _results.AddRange(_host.SearchHeroesByName(role, mode) ?? Array.Empty<RoleSearchResult>());
        RefreshRoleList();
    }

    public void SearchAccount()
    {
        string account = _accountQuery.Text;
        if (account.Length == 0) return;
        _results.Clear();
        _disableHuman.Enabled = false;
        _enableHuman.Enabled = false;
        _editData.Enabled = false;
        RoleSearchMode mode = _fuzzyAccount.Checked ? RoleSearchMode.Fuzzy : RoleSearchMode.Complete;
        _results.AddRange(_host.SearchHumansByAccount(account, mode) ?? Array.Empty<RoleSearchResult>());
        _results.AddRange(_host.SearchHeroesByAccount(account, mode) ?? Array.Empty<RoleSearchResult>());
        RefreshRoleList();
    }

    /// <summary>The Delphi click handler contains only commented-out code and therefore does nothing.</summary>
    public void CreateCharacter() { }

    public bool DisableSelectedHuman()
    {
        RoleSearchResult? role = SelectedRole();
        if (role is null || role.IsHero || (role.IsDelete & 2) != 0) return false;
        string prompt = "被禁用人物在登录器中无法恢复" + Environment.NewLine + Environment.NewLine +
                        "是否禁用人物 \"" + role.RoleName + "\" ?";
        if (!_host.Confirm(prompt, "询问")) return false;

        int newFlags = role.IsDelete | 2;
        if (!_host.SetHumanEnabled(role.Account, role.RoleName, newFlags)) return false;
        ReplaceSelected(role with { IsDelete = newFlags });
        return true;
    }

    public bool EnableSelectedHuman()
    {
        RoleSearchResult? role = SelectedRole();
        if (role is null || role.IsHero || (role.IsDelete & 2) == 0) return false;
        string prompt = "是否启用人物 \"" + role.RoleName + "\" ?";
        if (!_host.Confirm(prompt, "询问")) return false;

        int newFlags = role.IsDelete & ~2;
        if (!_host.SetHumanEnabled(role.Account, role.RoleName, newFlags)) return false;
        ReplaceSelected(role with { IsDelete = newFlags });
        return true;
    }

    public bool DeleteSelectedRole()
    {
        RoleSearchResult? role = SelectedRole();
        if (role is null) return false;
        string typeName = role.IsHero ? "英雄" : "人物";
        string prompt = "执行删除操作将会删除角色对应的数据并且不可恢复！" + Environment.NewLine +
                        Environment.NewLine + "你确定要删除" + typeName + " \"" + role.RoleName + "\" 吗?";
        if (!_host.Confirm(prompt, "询问")) return false;

        bool ok = role.IsHero ? _host.EraseHero(role.RoleName) : _host.EraseHuman(role.Account, role.RoleName);
        if (!ok) return false;
        int index = _roles.CurrentRow?.Index ?? -1;
        if (index >= 0 && index < _results.Count) _results.RemoveAt(index);
        RefreshRoleList();
        return true;
    }

    public bool EditSelectedRole()
    {
        RoleSearchResult? role = SelectedRole();
        if (role is null) return false;
        EditRole(role);
        return true;
    }

    public bool SelectRole(int index)
    {
        if (index < 0 || index >= _results.Count) return false;
        _roles.ClearSelection();
        _roles.CurrentCell = _roles.Rows[index].Cells[0];
        _roles.Rows[index].Selected = true;
        UpdateActionButtons(_results[index]);
        return true;
    }

    /// <summary>Column text mapping from vstRoleGetText, preserving Delphi's bit tests.</summary>
    public static string GetCellText(RoleSearchResult role, int column) => column switch
    {
        0 => (role.IsDelete & 2) == 0 ? "√" : string.Empty,
        1 => role.Account,
        2 => role.RoleName,
        3 => role.IsHero ? "√" : string.Empty,
        4 => (role.IsDelete & 1) != 0 ? "√" : string.Empty,
        5 => role.Sex == 1 ? "女" : "男",
        6 => role.Job switch { 0 => "战士", 1 => "法师", 2 => "道士", _ => "-" },
        7 => role.Level.ToString(CultureInfo.InvariantCulture),
        _ => string.Empty
    };

    private void EditRole(RoleSearchResult role)
    {
        if (role.IsHero) _host.EditHero(role.RoleName);
        else _host.EditHuman(role.Account, role.RoleName);
    }

    private RoleSearchResult? SelectedRole()
    {
        int index = _roles.CurrentRow?.Index ?? -1;
        return index >= 0 && index < _results.Count ? _results[index] : null;
    }

    private void ReplaceSelected(RoleSearchResult replacement)
    {
        int index = _roles.CurrentRow?.Index ?? -1;
        if (index < 0 || index >= _results.Count) return;
        _results[index] = replacement;
        RefreshRoleList(preserveIndex: index);
        UpdateActionButtons(replacement);
    }

    private void RefreshRoleList(int preserveIndex = -1)
    {
        _roles.Rows.Clear();
        foreach (RoleSearchResult result in _results)
            _roles.Rows.Add(Enumerable.Range(0, 8).Select(column => GetCellText(result, column)).ToArray());
        // The Delphi refresh routine did not assign LabelCount.Text; keep that blank placeholder.
        if (preserveIndex >= 0 && preserveIndex < _roles.Rows.Count)
            SelectRole(preserveIndex);
        else
            UpdateActionButtons(null);
    }

    private void RolesOnSelectionChanged(object? sender, EventArgs e) => UpdateActionButtons(SelectedRole());

    private void UpdateActionButtons(RoleSearchResult? role)
    {
        if (role is null)
        {
            _disableHuman.Enabled = false;
            _enableHuman.Enabled = false;
            _editData.Enabled = false;
            return;
        }
        _disableHuman.Enabled = !role.IsHero && (role.IsDelete & 2) == 0;
        _enableHuman.Enabled = !role.IsHero && (role.IsDelete & 2) != 0;
        _editData.Enabled = true;
    }

    private void InitializeSourceLayout()
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(576, 362);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        StartPosition = FormStartPosition.CenterScreen;
        Text = "角色数据管理";
        Font = new Font("Tahoma", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

        var roleLabel = new Label { Left = 309, Top = 15, Width = 36, Height = 13, Text = "角色：" };
        _roleQuery.SetBounds(341, 11, 100, 20);
        _roleQuery.TabIndex = 3;
        _roleQuery.KeyPress += (_, e) => { if (HandleRoleKeyPress(e.KeyChar)) e.Handled = true; };
        _fuzzyRole.SetBounds(448, 12, 47, 17);
        _fuzzyRole.Text = "模糊";
        _searchRole.SetBounds(495, 6, 70, 25);
        _searchRole.Text = "按角色名";
        _searchRole.Click += (_, _) => SearchRole();

        var accountLabel = new Label { Left = 9, Top = 15, Width = 36, Height = 13, Text = "帐户：" };
        _accountQuery.SetBounds(41, 11, 100, 20);
        _accountQuery.TabIndex = 0;
        _accountQuery.KeyPress += (_, e) => { if (HandleAccountKeyPress(e.KeyChar)) e.Handled = true; };
        _fuzzyAccount.SetBounds(148, 12, 47, 17);
        _fuzzyAccount.Text = "模糊";
        _searchAccount.SetBounds(195, 6, 70, 25);
        _searchAccount.Text = "按帐户名";
        _searchAccount.Click += (_, _) => SearchAccount();

        _roles.SetBounds(9, 40, 558, 283);
        _roles.AllowUserToAddRows = false;
        _roles.AllowUserToDeleteRows = false;
        _roles.AllowUserToResizeRows = false;
        _roles.ReadOnly = true;
        _roles.RowHeadersVisible = false;
        _roles.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _roles.MultiSelect = false;
        _roles.Columns.Add("Enabled", "启用");
        _roles.Columns.Add("Account", "登录帐户");
        _roles.Columns.Add("Role", "角色名称");
        _roles.Columns.Add("Hero", "是否英雄");
        _roles.Columns.Add("Deleted", "人物删除");
        _roles.Columns.Add("Sex", "性别");
        _roles.Columns.Add("Job", "职业");
        _roles.Columns.Add("Level", "等级");
        _roles.Columns[0].Width = 40;
        _roles.Columns[1].Width = 95;
        _roles.Columns[2].Width = 115;
        _roles.Columns[3].Width = 45;
        _roles.Columns[4].Width = 45;
        _roles.Columns[5].Width = 45;
        _roles.Columns[6].Width = 60;
        _roles.Columns[7].Width = 55;

        _count.SetBounds(73, 330, 70, 13);
        _count.Text = string.Empty;
        _createCharacter.SetBounds(9, 328, 81, 25);
        _createCharacter.Text = "创建角色(&C)";
        _createCharacter.Click += (_, _) => CreateCharacter();
        _deleteRole.SetBounds(282, 328, 81, 25);
        _deleteRole.Text = "删除角色(&D)";
        _deleteRole.Click += (_, _) => DeleteSelectedRole();
        _disableHuman.SetBounds(100, 328, 81, 25);
        _disableHuman.Text = "禁用人物(&D)";
        _disableHuman.Enabled = false;
        _disableHuman.Click += (_, _) => DisableSelectedHuman();
        _enableHuman.SetBounds(191, 328, 81, 25);
        _enableHuman.Text = "启用人物(&U)";
        _enableHuman.Enabled = false;
        _enableHuman.Click += (_, _) => EnableSelectedHuman();
        _editData.SetBounds(470, 328, 97, 25);
        _editData.Text = "编辑数据(&E)";
        _editData.Enabled = false;
        _editData.Click += (_, _) => EditSelectedRole();

        Controls.AddRange([roleLabel, _roleQuery, _fuzzyRole, _searchRole, accountLabel, _accountQuery,
            _fuzzyAccount, _searchAccount, _roles, _count, _createCharacter, _deleteRole,
            _disableHuman, _enableHuman, _editData]);
        ResumeLayout(false);
        PerformLayout();
    }
}

