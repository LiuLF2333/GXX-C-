// C# port of GameOfGeeM2/DBServer/TestSelGate.pas.
// Route lookup and opening the route manager are injected because they are owned
// by DBShare and the main DBServer shell in the original Delphi application.

using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>Adapter for the existing route selector and route configuration window.</summary>
public interface ITestSelGateHost
{
    string GateRouteIP(string selectGateIp, out int gameGatePort);
    void OpenRouteManage(IWin32Window? owner);
}

/// <summary>Delegate-backed host binding for DBShare.GateRouteIP and TfrmRouteManage.Open.</summary>
public sealed class DelegateTestSelGateHost : ITestSelGateHost
{
    private readonly Func<string, (string GameGateIp, int Port)> _resolveRoute;
    private readonly Action<IWin32Window?> _openRouteManager;

    public DelegateTestSelGateHost(
        Func<string, (string GameGateIp, int Port)> resolveRoute,
        Action<IWin32Window?> openRouteManager)
    {
        _resolveRoute = resolveRoute ?? throw new ArgumentNullException(nameof(resolveRoute));
        _openRouteManager = openRouteManager ?? throw new ArgumentNullException(nameof(openRouteManager));
    }

    public string GateRouteIP(string selectGateIp, out int gameGatePort)
    {
        var result = _resolveRoute(selectGateIp);
        gameGatePort = result.Port;
        return result.GameGateIp ?? string.Empty;
    }

    public void OpenRouteManage(IWin32Window? owner) => _openRouteManager(owner);
}

/// <summary>The DBServer test-selection-gateway form.</summary>
public sealed class TfrmTestSelGate : Form
{
    private readonly ITestSelGateHost _host;
    private readonly TextBox _editSelGate = new() { Text = "127.0.0.1", TabIndex = 0 };
    private readonly TextBox _editGameGate = new() { TabIndex = 1 };
    private readonly Button _buttonTest = new() { Text = "测试(&T)", TabIndex = 2 };
    private readonly Button _buttonConfigure = new() { Text = "配置(&C)", TabIndex = 3 };

    public TfrmTestSelGate(ITestSelGateHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "测试选择网关";
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(209, 120);
        Font = new Font("宋体", 9F, FontStyle.Regular, GraphicsUnit.Point);

        var group = new GroupBox { Left = 8, Top = 8, Width = 193, Height = 105, TabStop = false };
        var selectLabel = new Label { Left = 8, Top = 20, Width = 54, Height = 12, Text = "角色网关:" };
        var gameLabel = new Label { Left = 8, Top = 44, Width = 54, Height = 12, Text = "游戏网关:" };
        _editSelGate.SetBounds(64, 16, 113, 20);
        _editGameGate.SetBounds(64, 40, 113, 20);
        _buttonTest.SetBounds(16, 72, 65, 25);
        _buttonConfigure.SetBounds(112, 72, 65, 25);
        _buttonTest.Click += ButtonTestClick;
        _buttonConfigure.Click += Button1Click;
        group.Controls.AddRange([selectLabel, gameLabel, _editSelGate, _editGameGate, _buttonTest, _buttonConfigure]);
        Controls.Add(group);
    }

    public TextBox EditSelGate => _editSelGate;
    public TextBox EditGameGate => _editGameGate;
    public Button ButtonTest => _buttonTest;
    public Button ButtonConfigure => _buttonConfigure;

    /// <summary>Runs the original ButtonTestClick behavior.</summary>
    public void ButtonTestClick(object? sender, EventArgs e)
    {
        var selectGateIp = TrimDelphi(_editSelGate.Text);
        var gameGateIp = _host.GateRouteIP(selectGateIp, out var gameGatePort);
        if (string.IsNullOrEmpty(gameGateIp))
        {
            _editGameGate.Text = "无此网关设置";
            return;
        }

        _editGameGate.Text = string.Format(CultureInfo.CurrentCulture, "{0}:{1}", gameGateIp, gameGatePort);
    }

    // SysUtils.Trim removes only leading and trailing UTF-16 code units <= U+0020.
    // string.Trim() also removes Unicode whitespace such as NBSP, which changes
    // the address passed to GateRouteIP compared with the Delphi handler.
    private static string TrimDelphi(string value)
    {
        var start = 0;
        var end = value.Length;
        while (start < end && value[start] <= ' ') start++;
        while (end > start && value[end - 1] <= ' ') end--;
        return value.Substring(start, end - start);
    }

    /// <summary>Runs the original Button1Click behavior by opening the route manager modally.</summary>
    public void Button1Click(object? sender, EventArgs e) => _host.OpenRouteManage(this);
}
