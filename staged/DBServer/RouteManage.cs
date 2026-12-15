// Port of GameOfGeeM2/DBServer/RouteManage.pas.
// Route storage and the VCL route editor/message box are host services. The default host below
// binds to the staged DBShare and TfrmRouteEdit ports; tests and alternate hosts can inject them.
using System;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

/// <summary>Boundary for the global Delphi route array and modal VCL dialogs.</summary>
public interface IRouteManageHost
{
    RouteInfo[] Routes { get; }
    bool ShowRouteEditor(RouteInfo route, bool isEdit, IWin32Window? owner);
    void ShowRouteLimitMessage(IWin32Window? owner);
}

/// <summary>Adapter over the migrated DBShare route state and RouteEdit WinForms dialog.</summary>
public sealed class DbShareRouteManageHost : IRouteManageHost
{
    public RouteInfo[] Routes => DBShare.g_RouteInfo;

    public bool ShowRouteEditor(RouteInfo route, bool isEdit, IWin32Window? owner) =>
        TfrmRouteEdit.ShowFrmRouteEdit(route, isEdit, owner);

    public void ShowRouteLimitMessage(IWin32Window? owner) => MessageBox.Show(
        owner,
        "路由条数已经达到指定数量,不能再增加路由！！！",
        "提示信息",
        MessageBoxButtons.OK,
        MessageBoxIcon.Information);
}

/// <summary>Route list manager corresponding to TfrmRouteManage.</summary>
public sealed class TfrmRouteManage : Form
{
    private const int MaximumRouteSlots = 20;
    private readonly IRouteManageHost _host;
    private readonly ListView _routes;
    private readonly Button _edit;
    private readonly Button _delete;
    private readonly Button _add;

    public TfrmRouteManage(IRouteManageHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Text = "网关路由配置";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        ClientSize = new Size(481, 223);
        Font = new Font("Microsoft YaHei UI", 9F);

        var group = new GroupBox { Text = "网关路由表", Left = 8, Top = 8, Width = 465, Height = 209 };
        _routes = new ListView
        {
            Left = 8,
            Top = 16,
            Width = 449,
            Height = 153,
            View = View.Details,
            FullRowSelect = true,
            GridLines = true,
            MultiSelect = false,
            HideSelection = false,
            HeaderStyle = ColumnHeaderStyle.Nonclickable
        };
        _routes.Columns.Add("序号", 40);
        _routes.Columns.Add("角色网关", 80);
        _routes.Columns.Add("网关数量", 60);
        _routes.Columns.Add("游戏网关", 1000);
        _routes.ItemSelectionChanged += (_, _) => UpdateSelectionButtons();
        _routes.Click += (_, _) => UpdateSelectionButtons();
        group.Controls.Add(_routes);

        _add = new Button { Text = "增加(&A)", Left = 8, Top = 176, Width = 73, Height = 25 };
        _edit = new Button { Text = "编辑(&E)", Left = 88, Top = 176, Width = 73, Height = 25, Enabled = false };
        _delete = new Button { Text = "删除(&D)", Left = 168, Top = 176, Width = 73, Height = 25, Enabled = false };
        var ok = new Button { Text = "确定(&O)", Left = 384, Top = 176, Width = 73, Height = 25, DialogResult = DialogResult.OK };
        _add.Click += (_, _) => AddRoute();
        _edit.Click += (_, _) => EditSelectedRoute();
        _delete.Click += (_, _) => DeleteSelectedRoute();
        group.Controls.AddRange(new Control[] { _add, _edit, _delete, ok });
        Controls.Add(group);
        // RouteManage.dfm gives ButtonOK a ModalResult but declares neither Default=True
        // nor Cancel=True, so Enter and Escape must not be mapped by the host form.
    }

    public ListView RouteList => _routes;
    public Button AddButton => _add;
    public Button EditButton => _edit;
    public Button DeleteButton => _delete;

    /// <summary>Refreshes the visible prefix of the fixed route table. The first empty slot ends the list.</summary>
    public void RefreshRoutes()
    {
        _routes.BeginUpdate();
        try
        {
            _routes.Items.Clear();
            _edit.Enabled = false;
            _delete.Enabled = false;
            var routeTable = _host.Routes;
            for (var index = 0; index < routeTable.Length; index++)
            {
                var route = routeTable[index];
                if (route.GateCount == 0)
                    break;

                var line = new StringBuilder();
                // Delphi uses Format('%s %s:%d ', ...) inside its loop, preserving the
                // leading and trailing spaces in this displayed cell.
                for (var gate = 0; gate < route.GateCount && gate < route.GameGateIP.Length; gate++)
                    line.Append(' ').Append(route.GameGateIP[gate]).Append(':')
                        .Append(route.GameGatePort[gate].ToString(CultureInfo.InvariantCulture)).Append(' ');

                var item = new ListViewItem(index.ToString(CultureInfo.InvariantCulture)) { Tag = index };
                item.SubItems.Add(route.SelectGateIP);
                item.SubItems.Add(route.GateCount.ToString(CultureInfo.InvariantCulture));
                item.SubItems.Add(line.ToString());
                _routes.Items.Add(item);
            }
        }
        finally
        {
            _routes.EndUpdate();
        }
    }

    /// <summary>Opens the manager as a modal dialog after listing the currently configured routes.</summary>
    public DialogResult Open(IWin32Window? owner = null)
    {
        RefreshRoutes();
        return ShowDialog(owner);
    }

    public void AddRoute()
    {
        var slot = _routes.Items.Count;
        var routeTable = _host.Routes;
        if (slot >= MaximumRouteSlots || slot >= routeTable.Length)
        {
            _host.ShowRouteLimitMessage(this);
            return;
        }

        if (_host.ShowRouteEditor(routeTable[slot], isEdit: false, this))
            RefreshRoutes();
    }

    public void EditSelectedRoute()
    {
        if (!TryGetSelectedRoute(out var route))
            return;
        if (_host.ShowRouteEditor(route, isEdit: true, this))
            RefreshRoutes();
    }

    public void DeleteSelectedRoute()
    {
        if (!TryGetSelectedRoute(out var route))
            return;

        // Match ButtonDeleteClick: it clears the route's live gate IP/connection-port values
        // and backup list, but leaves DB-port/tick arrays and threshold/enable metadata; the
        // route manager itself does not call SaveServerInfo here.
        route.GateCount = 0;
        route.SelectGateIP = string.Empty;
        for (var i = 0; i < route.GameGateIP.Length; i++)
            route.GameGateIP[i] = string.Empty;
        Array.Clear(route.GameGatePort, 0, route.GameGatePort.Length);
        route.RunGate2List.Clear();
        RefreshRoutes();
    }

    private bool TryGetSelectedRoute(out RouteInfo route)
    {
        route = null!;
        if (_routes.SelectedItems.Count == 0 || _routes.SelectedItems[0].Tag is not int index)
            return false;
        var table = _host.Routes;
        if (index < 0 || index >= table.Length)
            return false;
        route = table[index];
        return true;
    }

    private void UpdateSelectionButtons()
    {
        if (_routes.SelectedItems.Count == 0)
            return;

        _edit.Enabled = true;
        _delete.Enabled = true;
    }
}
