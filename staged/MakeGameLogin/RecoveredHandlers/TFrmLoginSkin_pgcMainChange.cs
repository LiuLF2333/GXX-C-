namespace GameOfGeeM2.CSharp.MakeGameLogin.RecoveredHandlers;

/// <summary>A display name and the original form-component field backing an editor row.</summary>
public readonly record struct LoginSkinEditorObject(string DisplayName, string ComponentField);

/// <summary>
/// Adapter to TFrmLoginSkin.pgcMain and lstObjects.Items. GetComponent must return
/// the actual component object referenced by the named original field; it must not
/// create a replacement control. AddObject preserves TStringList/TList object links.
/// </summary>
public interface ITFrmLoginSkinPgcMainChangeHost
{
    void ClearObjectItems();
    int ActivePageIndex { get; }
    object GetComponent(string componentField);
    void AddObject(string displayName, object component);
}

/// <summary>
/// Recovered behavior of TFrmLoginSkin.pgcMainChange (VA 0x005D3080). It clears
/// lstObjects first, reads ActivePageIndex second, then appends the selected page's
/// controls in the exact Delphi order with their Chinese display names.
/// </summary>
public static class TFrmLoginSkin_pgcMainChange
{
    private static readonly LoginSkinEditorObject[][] PageObjects =
    [
        // 0: main launcher page
        [
            new("最小化按钮", "btnMinimize"), new("关闭按钮", "btnClose"),
            new("服务器树形列表", "vstServerList"), new("服务器下拉列表", "cbbServerList"),
            new("分辨率", "cbbScreenMode"), new("窗口模式", "chkWindowMode"),
            new("状态文字标题", "lblStatusTitle"), new("状态文字", "lblStatus"),
            new("当前进度标题", "lblProgressTitle"), new("当前进度", "pbCurrent"),
            new("总进度标题", "lblProgressAll"), new("总进度", "pbTotal"),
            new("公告栏", "wbMain"), new("开始运行", "btnRun"), new("游戏设置", "btnSetting"),
            new("官网主页", "btnHomePage"), new("服务客服", "btnCustomerService"),
            new("添加游戏", "btnAddServer"), new("注册帐户", "btnNewAccount"),
            new("修改密码", "btnChangePwd"), new("找回密码", "btnGetBackPwd"),
            new("退出游戏", "btnGameExit"), new("取消更新", "btnCancel")
        ],
        // 1: settings page
        [
            new("分辨率标题", "lblSetting_ScreenMode"), new("分辨率", "cbbSetting_ScreenMode"),
            new("色彩模式标题", "lblSetting_BitCount"), new("色彩模式", "cbbSetting_BitCount"),
            new("窗口模式选项", "chkSetting_WindowMode"), new("垂直同步选项", "chkSetting_VSync"),
            new("硬件加速选项", "chkSetting_Hardware"), new("专用目录标题", "lblSetting_MirPath"),
            new("专用目录地址", "edtSetting_MirPath"), new("专用目录浏览", "btnSetting_Browser"),
            new("专用目录搜索", "btnSetting_Search"), new("最佳兼容", "btnSetting_Compatibility"),
            new("确定", "btnSetting_OK"), new("取消", "btnSetting_Cancel")
        ],
        // 2: new-account page
        [
            new("注册帐号", "edtNewAccount_Account"), new("帐号密码", "edtNewAccount_Pwd"),
            new("确认密码", "edtNewAccount_PwdConfirm"), new("你的名字", "edtNewAccount_YourName"),
            new("你的生日", "edtNewAccount_Birthday"), new("问题一", "edtNewAccount_Question1"),
            new("答案一", "edtNewAccount_Answer1"), new("问题二", "edtNewAccount_Question2"),
            new("答案二", "edtNewAccount_Answer2"), new("邮箱地址", "edtNewAccount_Mail"),
            new("确定", "btnNewAccount_OK"), new("取消", "btnNewAccount_Cancel"),
            new("服务器状态", "lblNewAccount_Status")
        ],
        // 3: change-password page
        [
            new("游戏账户标题", "lblChangePwd_Account"), new("游戏账户", "edtChangePwd_Account"),
            new("原来密码标题", "lblChangePwd_Password"), new("原来密码", "edtChangePwd_Password"),
            new("二级密码标题", "lblChangePwd_L2Password"), new("二级密码", "edtChangePwd_L2Password"),
            new("新的密码标题", "lblChangePwd_NewPassword"), new("新的密码", "edtChangePwd_NewPassword"),
            new("确认密码标题", "lblChangePwd_Confirm"), new("确认密码", "edtChangePwd_Confirm"), new("确定", "btnChangePwd_OK"),
            new("取消", "btnChangePwd_Cancel"), new("服务器状态", "lblChangePwd_Status")
        ],
        // 4: recover-password page
        [
            new("游戏账户标题", "lblGetBackPassword_Account"), new("游戏账户", "edtGetBackPassword_Account"),
            new("二级密码标题", "lblGetBackPassword_L2Password"), new("二级密码", "edtGetBackPassword_L2Password"),
            new("您的生日标题", "lblGetBackPassword_Birthday"), new("您的生日", "edtGetBackPassword_Birthday"),
            new("问题之一标题", "lblGetBackPassword_Question1"), new("问题之一", "edtGetBackPassword_Question1"),
            new("答案之一标题", "lblGetBackPassword_Answer1"), new("答案之一", "edtGetBackPassword_Answer1"),
            new("问题之二标题", "lblGetBackPassword_Question2"), new("问题之二", "edtGetBackPassword_Question2"),
            new("答案之二标题", "lblGetBackPassword_Answer2"), new("答案之二", "edtGetBackPassword_Answer2"),
            new("游戏密码标题", "lblGetBackPassword_Password"), new("游戏密码", "edtGetBackPassword_Password"),
            new("服务器状态", "lblGetBackPassword_Connect"), new("确定", "btnGetBackPassword_OK"),
            new("取消", "btnGetBackPassword_Cancel")
        ],
        // 5: server editor page
        [
            new("编辑服务器树形列表", "vstEditServer_List"), new("服务器专区标题", "lblEditServer_Group"),
            new("服务器专区", "edtEditServer_Group"), new("服务器名称标题", "lblEditServer_SrvName"),
            new("服务器名称", "edtEditServer_SrvName"), new("服务器地址标题", "lblEditServer_SrvAddr"),
            new("服务器地址", "edtEditServer_SrvAddr"), new("服务器端口标题", "lblEditServer_SrvPort"),
            new("服务器端口", "seEditServer_SrvPort"), new("文字颜色标题", "lblEditServer_FontColor"),
            new("文字颜色", "seEditServer_FontColor"), new("背景颜色标题", "lblEditServer_BackColor"),
            new("背景颜色", "seEditServer_BackColor"), new("整行背景", "chkEditServer_FullBack"),
            new("增加", "btnEditServer_Add"), new("修改", "btnEditServer_Edit"),
            new("删除", "btnEditServer_Delete"), new("保存", "btnEditServer_Save"),
            new("关闭", "btnEditServer_Close"), new("提示标题", "lblEditServer_Hint")
        ]
    ];

    public static IReadOnlyList<LoginSkinEditorObject> GetPageObjects(int pageIndex) =>
        (uint)pageIndex < (uint)PageObjects.Length ? PageObjects[pageIndex] : Array.Empty<LoginSkinEditorObject>();

    public static void Execute(ITFrmLoginSkinPgcMainChangeHost host)
    {
        ArgumentNullException.ThrowIfNull(host);

        host.ClearObjectItems();
        int pageIndex = host.ActivePageIndex;
        if ((uint)pageIndex >= (uint)PageObjects.Length) return;

        foreach (LoginSkinEditorObject entry in PageObjects[pageIndex])
        {
            object component = host.GetComponent(entry.ComponentField)
                ?? throw new InvalidOperationException($"TFrmLoginSkin component '{entry.ComponentField}' is missing.");
            host.AddObject(entry.DisplayName, component);
        }
    }
}
