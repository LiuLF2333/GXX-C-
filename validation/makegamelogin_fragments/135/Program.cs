using GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static string[] Parse(string text) => text.Split(';', StringSplitOptions.RemoveEmptyEntries);

var expected = new Dictionary<int, string[]>
{
    [0] = Parse("最小化按钮|btnMinimize;关闭按钮|btnClose;服务器树形列表|vstServerList;服务器下拉列表|cbbServerList;分辨率|cbbScreenMode;窗口模式|chkWindowMode;状态文字标题|lblStatusTitle;状态文字|lblStatus;当前进度标题|lblProgressTitle;当前进度|pbCurrent;总进度标题|lblProgressAll;总进度|pbTotal;公告栏|wbMain;开始运行|btnRun;游戏设置|btnSetting;官网主页|btnHomePage;服务客服|btnCustomerService;添加游戏|btnAddServer;注册帐户|btnNewAccount;修改密码|btnChangePwd;找回密码|btnGetBackPwd;退出游戏|btnGameExit;取消更新|btnCancel"),
    [1] = Parse("分辨率标题|lblSetting_ScreenMode;分辨率|cbbSetting_ScreenMode;色彩模式标题|lblSetting_BitCount;色彩模式|cbbSetting_BitCount;窗口模式选项|chkSetting_WindowMode;垂直同步选项|chkSetting_VSync;硬件加速选项|chkSetting_Hardware;专用目录标题|lblSetting_MirPath;专用目录地址|edtSetting_MirPath;专用目录浏览|btnSetting_Browser;专用目录搜索|btnSetting_Search;最佳兼容|btnSetting_Compatibility;确定|btnSetting_OK;取消|btnSetting_Cancel"),
    [2] = Parse("注册帐号|edtNewAccount_Account;帐号密码|edtNewAccount_Pwd;确认密码|edtNewAccount_PwdConfirm;你的名字|edtNewAccount_YourName;你的生日|edtNewAccount_Birthday;问题一|edtNewAccount_Question1;答案一|edtNewAccount_Answer1;问题二|edtNewAccount_Question2;答案二|edtNewAccount_Answer2;邮箱地址|edtNewAccount_Mail;确定|btnNewAccount_OK;取消|btnNewAccount_Cancel;服务器状态|lblNewAccount_Status"),
    [3] = Parse("游戏账户标题|lblChangePwd_Account;游戏账户|edtChangePwd_Account;原来密码标题|lblChangePwd_Password;原来密码|edtChangePwd_Password;二级密码标题|lblChangePwd_L2Password;二级密码|edtChangePwd_L2Password;新的密码标题|lblChangePwd_NewPassword;新的密码|edtChangePwd_NewPassword;确认密码标题|lblChangePwd_Confirm;确认密码|edtChangePwd_Confirm;确定|btnChangePwd_OK;取消|btnChangePwd_Cancel;服务器状态|lblChangePwd_Status"),
    [4] = Parse("游戏账户标题|lblGetBackPassword_Account;游戏账户|edtGetBackPassword_Account;二级密码标题|lblGetBackPassword_L2Password;二级密码|edtGetBackPassword_L2Password;您的生日标题|lblGetBackPassword_Birthday;您的生日|edtGetBackPassword_Birthday;问题之一标题|lblGetBackPassword_Question1;问题之一|edtGetBackPassword_Question1;答案之一标题|lblGetBackPassword_Answer1;答案之一|edtGetBackPassword_Answer1;问题之二标题|lblGetBackPassword_Question2;问题之二|edtGetBackPassword_Question2;答案之二标题|lblGetBackPassword_Answer2;答案之二|edtGetBackPassword_Answer2;游戏密码标题|lblGetBackPassword_Password;游戏密码|edtGetBackPassword_Password;服务器状态|lblGetBackPassword_Connect;确定|btnGetBackPassword_OK;取消|btnGetBackPassword_Cancel"),
    [5] = Parse("编辑服务器树形列表|vstEditServer_List;服务器专区标题|lblEditServer_Group;服务器专区|edtEditServer_Group;服务器名称标题|lblEditServer_SrvName;服务器名称|edtEditServer_SrvName;服务器地址标题|lblEditServer_SrvAddr;服务器地址|edtEditServer_SrvAddr;服务器端口标题|lblEditServer_SrvPort;服务器端口|seEditServer_SrvPort;文字颜色标题|lblEditServer_FontColor;文字颜色|seEditServer_FontColor;背景颜色标题|lblEditServer_BackColor;背景颜色|seEditServer_BackColor;整行背景|chkEditServer_FullBack;增加|btnEditServer_Add;修改|btnEditServer_Edit;删除|btnEditServer_Delete;保存|btnEditServer_Save;关闭|btnEditServer_Close;提示标题|lblEditServer_Hint")
};

var expectedCounts = new[] { 23, 14, 13, 13, 19, 20 };
Check(expectedCounts.SequenceEqual(expected.OrderBy(x => x.Key).Select(x => x.Value.Length)), "Delphi source page entry counts");
Check(expected.Values.Sum(x => x.Length) == 102, "all 102 recovered object mappings are present");

foreach ((int page, string[] pairs) in expected)
{
    var host = new TestHost(page, pairs.Select(pair => pair.Split('|')[1]));
    host.Items.Add(("stale", new object()));
    TFrmLoginSkin_pgcMainChange.Execute(host);

    Check(host.Items.Count == pairs.Length, $"page {page} row count");
    for (int i = 0; i < pairs.Length; i++)
    {
        string[] pair = pairs[i].Split('|');
        Check(host.Items[i].DisplayName == pair[0], $"page {page} display name at row {i}");
        Check(ReferenceEquals(host.Items[i].Component, host.Components[pair[1]]), $"page {page} preserves component reference at row {i}");
    }

    Check(host.Trace[0] == "clear", $"page {page} clears existing items before reading selection");
    Check(host.Trace[1] == "active", $"page {page} reads active page after clearing");
    int cursor = 2;
    foreach (string pairText in pairs)
    {
        string[] pair = pairText.Split('|');
        Check(host.Trace[cursor++] == "get:" + pair[1], $"page {page} resolves component before add for {pair[1]}");
        Check(host.Trace[cursor++] == "add:" + pair[0], $"page {page} appends row in source order for {pair[0]}");
    }
    Check(host.Trace.Count == cursor, $"page {page} performs no extra operations");
}

foreach (int invalidPage in new[] { -1, 6, 42 })
{
    var host = new TestHost(invalidPage, []);
    host.Items.Add(("stale", new object()));
    TFrmLoginSkin_pgcMainChange.Execute(host);
    Check(host.Items.Count == 0, $"invalid page {invalidPage} still leaves list cleared");
    Check(host.Trace.SequenceEqual(["clear", "active"]), $"invalid page {invalidPage} does no component lookup/add");
}

var nullComponentHost = new TestHost(1, expected[1].Select(pair => pair.Split('|')[1]));
nullComponentHost.NullComponentName = "lblSetting_ScreenMode";
bool rejectedNull = false;
try { TFrmLoginSkin_pgcMainChange.Execute(nullComponentHost); }
catch (InvalidOperationException ex) { rejectedNull = ex.Message.Contains("lblSetting_ScreenMode", StringComparison.Ordinal); }
Check(rejectedNull, "a missing component mapping is surfaced instead of silently adding a null object");
Check(nullComponentHost.Items.Count == 0, "null component is rejected before corresponding AddObject");

bool rejectedNullHost = false;
try { TFrmLoginSkin_pgcMainChange.Execute(null!); }
catch (ArgumentNullException) { rejectedNullHost = true; }
Check(rejectedNullHost, "null host is rejected");

Console.WriteLine("TFrmLoginSkin.pgcMainChange page mappings and call order passed.");

sealed class TestHost : ITFrmLoginSkinPgcMainChangeHost
{
    public TestHost(int pageIndex, IEnumerable<string> componentNames)
    {
        ActivePageIndex = pageIndex;
        foreach (string name in componentNames) Components[name] = new object();
    }

    public int ActivePageIndex { get; }
    public Dictionary<string, object> Components { get; } = new(StringComparer.Ordinal);
    public List<(string DisplayName, object Component)> Items { get; } = [];
    public List<string> Trace { get; } = [];
    public string? NullComponentName { get; set; }

    public void ClearObjectItems()
    {
        Trace.Add("clear");
        Items.Clear();
    }

    int ITFrmLoginSkinPgcMainChangeHost.ActivePageIndex
    {
        get { Trace.Add("active"); return ActivePageIndex; }
    }

    public object GetComponent(string componentField)
    {
        Trace.Add("get:" + componentField);
        return componentField == NullComponentName ? null! : Components[componentField];
    }

    public void AddObject(string displayName, object component)
    {
        Trace.Add("add:" + displayName);
        Items.Add((displayName, component));
    }
}
