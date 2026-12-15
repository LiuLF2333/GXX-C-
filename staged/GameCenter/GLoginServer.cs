using System;
using System.Drawing;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.GameCenter;

/// <summary>Adapter for the VCL ShowModal call used by the source unit.</summary>
public interface ILoginServerConfigHost
{
    DialogResult ShowModal(Form form);
}

/// <summary>
/// Port of GameCenter/GLoginServer.pas. The source initializes six route-grid column
/// captions and opens the dialog modally; it has no data loading, saving, or route events.
/// </summary>
public sealed class LoginServerConfigForm : Form
{
    private readonly ILoginServerConfigHost _host;
    private readonly TabControl _pages = new() { Left = 8, Top = 8, Width = 529, Height = 241, TabIndex = 0 };
    private readonly TabPage _routeTab = new() { Text = "网关路由" };
    private readonly DataGridView _routeGrid = new()
    {
        Left = 8,
        Top = 8,
        Width = 505,
        Height = 177,
        ColumnHeadersHeight = 18,
        ColumnHeadersVisible = true,
        RowHeadersVisible = false,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        AllowUserToResizeColumns = false,
        MultiSelect = false,
        ReadOnly = true,
        SelectionMode = DataGridViewSelectionMode.CellSelect,
        TabIndex = 0
    };

    private static readonly (string Caption, int Width)[] RouteColumns =
    [
        ("服务器名称", 102),
        ("路由标识", 62),
        ("登录网关内IP", 93),
        ("登录网关外IP", 86),
        ("角色网关", 91),
        ("端口", 42)
    ];

    public LoginServerConfigForm(ILoginServerConfigHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        InitializeFromSourceForm();
    }

    /// <summary>Matches TfrmLoginServerConfig.Open, which only invokes ShowModal.</summary>
    public DialogResult Open() => _host.ShowModal(this);

    public DataGridView RouteGrid => _routeGrid;

    private void InitializeFromSourceForm()
    {
        SuspendLayout();
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(545, 288);
        Location = new Point(811, 271);
        FormBorderStyle = FormBorderStyle.FixedSingle;
        ControlBox = true;
        MinimizeBox = true;
        MaximizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Font = new Font("宋体", 9.0f, FontStyle.Regular, GraphicsUnit.Point);
        Text = "登录服务器高级设置";

        _pages.TabPages.Add(_routeTab);
        for (int index = 0; index < RouteColumns.Length; index++)
        {
            var (caption, width) = RouteColumns[index];
            _routeGrid.Columns.Add(new DataGridViewTextBoxColumn
            {
                HeaderText = caption,
                Name = $"RouteColumn{index}",
                Width = width,
                SortMode = DataGridViewColumnSortMode.NotSortable
            });
        }

        // TStringGrid's VCL default RowCount is 5, including its fixed header row.
        _routeGrid.Rows.Add(4);
        foreach (DataGridViewRow row in _routeGrid.Rows)
        {
            row.Height = 18;
        }

        _routeTab.Controls.Add(_routeGrid);
        Controls.Add(_pages);
        ResumeLayout(false);
    }
}
