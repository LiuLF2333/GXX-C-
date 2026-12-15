using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Managed form of M2Share.TModuleInfo. Instances carry identity just like Delphi pointer records.</summary>
public sealed class ClientModuleInfo
{
    public string Md5 { get; set; } = string.Empty;
    public string FileName { get; set; } = string.Empty;
    public bool IsRemote { get; set; }
}

/// <summary>Explicit boundary for the M2 global lists, configuration, and user-engine calls.</summary>
public interface IClientModulesHost
{
    IList<ClientModuleInfo> WhiteModules { get; }
    IList<ClientModuleInfo> BlackModules { get; }
    bool CheckClientModules { get; set; }
    bool ClientMayAddModules { get; set; }
    bool AddToBlacklistMode { get; set; }
    void WriteBool(string section, string key, bool value);
    void SendClientModules();
    void LoadWhiteModules();
    void LoadBlackModules();
    void SaveWhiteModules();
    void SaveBlackModules();
    void ShowError(string message);
    DialogResult ShowDialog(Form form);
}

/// <summary>
/// C# port of M2Engine/Forms/ClientModules.pas. It owns the DFM-sized UI and reproduces
/// list membership, validation, toggle persistence and selection state; global engine lists
/// and serialization remain host responsibilities.
/// </summary>
public sealed class TftmClientModules : Form
{
    private readonly IClientModulesHost _host;
    private bool _opened;
    private ClientModuleInfo? _selectedModule;

    public TftmClientModules(IClientModulesHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "客户端模块白名单";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(726, 435);
        FormBorderStyle = FormBorderStyle.Sizable;
        MinimizeBox = true;
        MaximizeBox = true;
        Font = new Font("Tahoma", 8.25f);

        PageControl = new TabControl { Dock = DockStyle.Fill };
        WhiteTab = new TabPage("白名单");
        BlackTab = new TabPage("黑名单");
        ListViewClientModule = CreateModuleListView();
        ListViewClientBlackModule = CreateModuleListView();
        WhiteTab.Controls.Add(ListViewClientModule);
        BlackTab.Controls.Add(ListViewClientBlackModule);
        PageControl.TabPages.Add(WhiteTab);
        PageControl.TabPages.Add(BlackTab);

        Panel1 = new Panel { Dock = DockStyle.Bottom, Height = 91, Padding = new Padding(8), BackColor = SystemColors.Control };
        CheckBoxGetCheckModule = new CheckBox { Text = "开启反外挂系统", AutoSize = true, Location = new Point(8, 8) };
        CheckBoxClientAddModule = new CheckBox { Text = "客户端自动提交可疑模块", AutoSize = true, Location = new Point(8, 32) };
        RadioGroupModule = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Location = new Point(8, 53), Size = new Size(169, 24) };
        RadioGroupModule.Items.AddRange(["白名单", "黑名单"]);
        RadioGroupModule.SelectedIndex = 0;

        LabelFileName = new Label { Text = "文件名称:", AutoSize = true, Location = new Point(168, 10) };
        LabelMd5 = new Label { Text = "MD5:", AutoSize = true, Location = new Point(192, 32) };
        EditFileName = new TextBox { Location = new Point(224, 7), Size = new Size(489, 22) };
        EditMD5 = new TextBox { Location = new Point(224, 30), Size = new Size(193, 22) };
        RadioButtonWhiteModule = new RadioButton { Text = "白名单", AutoSize = true, Checked = true, Location = new Point(432, 32) };
        RadioButtonBlackModule = new RadioButton { Text = "黑名单", AutoSize = true, Location = new Point(504, 32) };
        ButtonModuleAdd = new Button { Text = "增加", Location = new Point(400, 58), Size = new Size(75, 25) };
        ButtonModuleDel = new Button { Text = "删除", Location = new Point(480, 58), Size = new Size(75, 25), Enabled = false };
        ButtonModuleSave = new Button { Text = "保存", Location = new Point(560, 58), Size = new Size(75, 25), Enabled = false };
        ButtonLoad = new Button { Text = "重新加载", Location = new Point(640, 58), Size = new Size(75, 25) };

        Panel1.Controls.AddRange([CheckBoxGetCheckModule, CheckBoxClientAddModule, RadioGroupModule,
            LabelFileName, LabelMd5, EditFileName, EditMD5, RadioButtonWhiteModule, RadioButtonBlackModule,
            ButtonModuleAdd, ButtonModuleDel, ButtonModuleSave, ButtonLoad]);
        Controls.Add(PageControl);
        Controls.Add(Panel1);

        ButtonModuleAdd.Click += (_, _) => ButtonModuleAddClick();
        ButtonModuleDel.Click += (_, _) => ButtonModuleDelClick();
        ButtonModuleSave.Click += (_, _) => ButtonModuleSaveClick();
        ButtonLoad.Click += (_, _) => ButtonLoadClick();
        ListViewClientModule.Click += (_, _) => ListViewClientModuleClick();
        ListViewClientBlackModule.Click += (_, _) => ListViewClientBlackModuleClick();
        CheckBoxGetCheckModule.Click += (_, _) => CheckBoxGetCheckModuleClick();
        CheckBoxClientAddModule.Click += (_, _) => CheckBoxClientAddModuleClick();
        RadioGroupModule.SelectedIndexChanged += (_, _) => RadioGroupModuleClick();
    }

    public Panel Panel1 { get; }
    public TabControl PageControl { get; }
    public TabPage WhiteTab { get; }
    public TabPage BlackTab { get; }
    public ListView ListViewClientModule { get; }
    public ListView ListViewClientBlackModule { get; }
    public CheckBox CheckBoxGetCheckModule { get; }
    public CheckBox CheckBoxClientAddModule { get; }
    public ComboBox RadioGroupModule { get; }
    public RadioButton RadioButtonWhiteModule { get; }
    public RadioButton RadioButtonBlackModule { get; }
    public TextBox EditFileName { get; }
    public TextBox EditMD5 { get; }
    public Button ButtonModuleAdd { get; }
    public Button ButtonModuleDel { get; }
    public Button ButtonModuleSave { get; }
    public Button ButtonLoad { get; }
    public Label LabelFileName { get; }
    public Label LabelMd5 { get; }
    public bool IsOpened => _opened;
    public ClientModuleInfo? SelectedModule => _selectedModule;

    public void Open()
    {
        _opened = false;
        CheckBoxGetCheckModule.Checked = _host.CheckClientModules;
        CheckBoxClientAddModule.Checked = _host.ClientMayAddModules;
        RadioGroupModule.SelectedIndex = _host.AddToBlacklistMode ? 1 : 0;
        ButtonModuleSave.Enabled = false;
        ButtonModuleDel.Enabled = false;
        _selectedModule = null;
        RefModuleList();
        _opened = true;
        PageControl.SelectedIndex = 0;
        _host.ShowDialog(this);
    }

    public void ButtonModuleAddClick()
    {
        (string md5, string fileName) = Wave9_033_ClientModulesTextPolicy.NormalizeAddInput(
            EditMD5.Text, EditFileName.Text);
        if (md5.Length != 32)
        {
            _host.ShowError("请输入正确的MD5值！");
            return;
        }

        bool whiteList = RadioButtonWhiteModule.Checked;
        IList<ClientModuleInfo> destination = whiteList ? _host.WhiteModules : _host.BlackModules;
        IList<ClientModuleInfo> opposite = whiteList ? _host.BlackModules : _host.WhiteModules;
        string duplicateMessage = whiteList ? "你输入的MD5值已经在白名单！" : "你输入的MD5值已经在黑名单！";
        if (destination.Any(module => module.Md5 == md5))
        {
            _host.ShowError(duplicateMessage);
            return;
        }

        // The source removes every occurrence from the opposite list, iterating backwards.
        for (int i = opposite.Count - 1; i >= 0; i--)
            if (opposite[i].Md5 == md5) opposite.RemoveAt(i);

        destination.Add(new ClientModuleInfo { Md5 = md5, FileName = fileName, IsRemote = false });
        RefModuleList();
        ButtonModuleSave.Enabled = true;
    }

    public void ButtonModuleSaveClick()
    {
        _host.SaveWhiteModules();
        _host.SaveBlackModules();
        ButtonModuleSave.Enabled = false;
    }

    public void ListViewClientModuleClick() => SelectModule(ListViewClientModule.SelectedItems.Count == 0
        ? null : ListViewClientModule.SelectedItems[0].Tag as ClientModuleInfo, whiteList: true);

    public void ListViewClientBlackModuleClick() => SelectModule(ListViewClientBlackModule.SelectedItems.Count == 0
        ? null : ListViewClientBlackModule.SelectedItems[0].Tag as ClientModuleInfo, whiteList: false);

    public void ButtonModuleDelClick()
    {
        bool deleted = _selectedModule is not null &&
            (RemoveByIdentity(_host.WhiteModules, _selectedModule) || RemoveByIdentity(_host.BlackModules, _selectedModule));
        if (deleted)
        {
            _selectedModule = null;
            RefModuleList();
            ButtonModuleSave.Enabled = true;
        }
        ButtonModuleDel.Enabled = false;
    }

    public void ButtonLoadClick()
    {
        _host.LoadWhiteModules();
        _host.LoadBlackModules();
        ButtonModuleSave.Enabled = false;
        ButtonModuleDel.Enabled = false;
        _selectedModule = null;
        RefModuleList();
    }

    public void CheckBoxGetCheckModuleClick()
    {
        if (!_opened) return;
        _host.CheckClientModules = CheckBoxGetCheckModule.Checked;
        _host.WriteBool("Setup", "ClientCheckModule", _host.CheckClientModules);
        _host.SendClientModules();
    }

    public void CheckBoxClientAddModuleClick()
    {
        if (!_opened) return;
        _host.ClientMayAddModules = CheckBoxClientAddModule.Checked;
        _host.WriteBool("Setup", "ClientAddModule", _host.ClientMayAddModules);
        _host.SendClientModules();
    }

    public void RadioGroupModuleClick()
    {
        if (!_opened) return;
        _host.AddToBlacklistMode = RadioGroupModule.SelectedIndex == 1;
        _host.WriteBool("Setup", "AddModuleList", _host.AddToBlacklistMode);
    }

    public void SelectModule(ClientModuleInfo? module, bool whiteList)
    {
        _selectedModule = module;
        if (module is null)
        {
            ButtonModuleDel.Enabled = false;
            return;
        }
        EditFileName.Text = module.FileName;
        EditMD5.Text = module.Md5;
        ButtonModuleDel.Enabled = true;
        RadioButtonWhiteModule.Checked = whiteList;
        RadioButtonBlackModule.Checked = !whiteList;
    }

    private void RefModuleList()
    {
        PopulateList(ListViewClientModule, _host.WhiteModules);
        PopulateList(ListViewClientBlackModule, _host.BlackModules);
    }

    private static void PopulateList(ListView view, IList<ClientModuleInfo> modules)
    {
        view.BeginUpdate();
        try
        {
            view.Items.Clear();
            for (int i = 0; i < modules.Count; i++)
            {
                ClientModuleInfo module = modules[i];
                var item = new ListViewItem(i.ToString()) { Tag = module };
                item.SubItems.Add(module.IsRemote ? "远程添加" : "本地添加");
                item.SubItems.Add(module.Md5);
                item.SubItems.Add(module.FileName);
                view.Items.Add(item);
            }
        }
        finally { view.EndUpdate(); }
    }

    private static ListView CreateModuleListView()
    {
        var view = new ListView
        {
            Dock = DockStyle.Fill,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            MultiSelect = false,
            HideSelection = false
        };
        view.Columns.Add("序号", 45);
        view.Columns.Add("添加模式", 80);
        view.Columns.Add("MD5", 220);
        view.Columns.Add("文件名称", 350);
        return view;
    }

    private static bool RemoveByIdentity(IList<ClientModuleInfo> modules, ClientModuleInfo target)
    {
        for (int i = 0; i < modules.Count; i++)
        {
            if (!ReferenceEquals(modules[i], target)) continue;
            modules.RemoveAt(i);
            return true;
        }
        return false;
    }
}
