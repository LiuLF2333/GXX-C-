using System;
using System.ComponentModel;
using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>
/// Displays the recovered hero-record viewer shell. In the Delphi source, the code
/// that populates hero fields, equipment, bags and spells is commented out; the live
/// behavior is form/grid initialization plus returning all page controls to index 0.
/// This port deliberately preserves that behavior instead of synthesizing record data.
/// </summary>
public sealed class TFrmHeroFDBViewer : Form
{
    private readonly IHeroRecordViewerHost _host;

    public TFrmHeroFDBViewer(IHeroRecordViewerHost? host = null)
    {
        _host = host ?? EmptyHeroRecordViewerHost.Instance;
        Text = "英雄数据查看器";
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        ClientSize = new Size(918, 317);
        Font = new Font("MS Sans Serif", 8.25f, FontStyle.Regular, GraphicsUnit.Point);

        PageControlHero = new TabControl { Dock = DockStyle.Fill };
        HumanGrid = MakeGrid(15, [64, 69, 64, 64, 64, 64, 64, 64, 64, 64, 71, 98], fixedColumnCount: 0, firstRowHeight: 5);
        PageControlHero.TabPages.Add(MakePage("人物信息", HumanGrid));

        var jobPageControls = new TabControl[3];
        for (int job = 0; job < 3; job++)
        {
            var jobPageControl = new TabControl { Dock = DockStyle.Fill };
            jobPageControls[job] = jobPageControl;
            UserItemGrid[job] = MakeGrid(job == 0 ? 16 : 14, [80, 80, 80, 80, 80], fixedColumnCount: 1);
            BagItemGrid[job] = MakeGrid(63, [48, 88, 63, 125, 124]);
            UseMagicGrid[job] = MakeGrid(27, job == 0 ? [117, 75, 123, 119, 108] : [117, 75, 123, 119]);
            jobPageControl.TabPages.Add(MakePage("装备", UserItemGrid[job]));
            jobPageControl.TabPages.Add(MakePage("背包", BagItemGrid[job]));
            jobPageControl.TabPages.Add(MakePage("技能", UseMagicGrid[job]));
            PageControlHero.TabPages.Add(MakePage(new[] { "战士", "法师", "道士" }[job], jobPageControl));
        }

        UseSuccessiveMagicGrid = MakeGrid(27, [117, 75, 123, 119]);
        PageControlHero.TabPages.Add(MakePage("合击技能", UseSuccessiveMagicGrid));
        Controls.Add(PageControlHero);
        Wave9_080_HeroRecordInitialTabsPolicy.Apply(PageControlHero, jobPageControls);

        InitializeHeaders();
    }

    public int n2F8;
    public string s2FC = string.Empty;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public TabControl PageControlHero { get; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DataGridView HumanGrid { get; }
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DataGridView[] UserItemGrid { get; } = new DataGridView[3];
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DataGridView[] BagItemGrid { get; } = new DataGridView[3];
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DataGridView[] UseMagicGrid { get; } = new DataGridView[3];
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public DataGridView UseSuccessiveMagicGrid { get; }

    /// <summary>Equivalent of ShowHumData; source population methods currently do nothing.</summary>
    public void ShowHumData()
    {
        ShowHumanInfo();
        ShowUserItems();
        ShowBagItems();
        ShowUseMagic();
        PageControlHero.SelectedIndex = 0;
        for (int job = 0; job < 3; job++)
            ((TabControl)PageControlHero.TabPages[job + 1].Controls[0]).SelectedIndex = 0;
    }

    public DataGridView GetUserItemGrid(int job) => UserItemGrid[NormalizeJob(job)];
    public DataGridView GetBagItemGrid(int job) => BagItemGrid[NormalizeJob(job)];
    public DataGridView GetUseMagicGrid(int job) => UseMagicGrid[NormalizeJob(job)];

    /// <summary>Retains the active Delphi equipment-row formatter for host-driven views.</summary>
    public void ShowUserItem(int row, int job, HeroRecordItemView item)
    {
        var grid = GetUserItemGrid(job);
        if ((uint)row >= (uint)grid.RowCount) return;
        if (item.Index > 0)
        {
            grid.Rows[row].Cells[1].Value = item.MakeIndex.ToString();
            grid.Rows[row].Cells[2].Value = item.Index.ToString();
            grid.Rows[row].Cells[3].Value = $"{item.Durability}/{item.MaxDurability}";
            grid.Rows[row].Cells[4].Value = _host.GetStandardItemName(item.Index);
        }
        else
        {
            for (int column = 1; column < 5; column++) grid.Rows[row].Cells[column].Value = string.Empty;
        }
    }

    /// <summary>Retains the active Delphi bag-row formatter for host-driven views.</summary>
    public void ShowBagItem(int row, int job, string slotName, HeroRecordItemView item)
    {
        var grid = GetBagItemGrid(job);
        if ((uint)row >= (uint)grid.RowCount) return;
        grid.Rows[row].Cells[0].Value = slotName;
        if (item.Index > 0)
        {
            grid.Rows[row].Cells[1].Value = item.MakeIndex.ToString();
            grid.Rows[row].Cells[2].Value = item.Index.ToString();
            grid.Rows[row].Cells[3].Value = $"{item.Durability}/{item.MaxDurability}";
            grid.Rows[row].Cells[4].Value = _host.GetStandardItemName(item.Index);
        }
        else
        {
            for (int column = 1; column < 5; column++) grid.Rows[row].Cells[column].Value = string.Empty;
        }
    }

    // These correspond to Delphi routines whose entire data-loading bodies are commented out.
    private void ShowHumanInfo() { }
    private void ShowUserItems() { }
    private void ShowBagItems() { }
    private void ShowUseMagic() { }

    private void InitializeHeaders()
    {
        string[,] human =
        {
            { "索引号", "名称", "地图", "CX", "CY", "方向", "职业", "性别", "头发", "金币数", "主人名称", "Home" },
            { "HomeX", "HomeY", "等级", "AC", "MAC", "Reserved1", "DC/1", "DC/2", "MC/1", "MC/2", "SC/1", "SC/2" },
            { "Reserved2", "HP", "MaxHP", "MP", "MaxMP", "Reserved2", "当前经验", "升级经验", "PK点数", "忠诚度", "登录帐号", "最后登录时间" },
            { "修炼内功", "修炼心法", "内功等级", "当前内力值", "内力值上限", "当前内功经验", "内功最高经验", "酒量", "酒量上限", "药力值", "药力值上限", "醉酒度" }
        };
        int[] headerRows = { 1, 3, 5, 7 };
        for (int section = 0; section < headerRows.Length; section++)
            for (int column = 0; column < 12; column++)
                HumanGrid.Rows[headerRows[section]].Cells[column].Value = human[section, column];

        string[] equipmentSlots = { "衣服", "武器", "照明物", "项链", "头盔", "左手镯", "右手镯", "左戒指", "右戒指", "物品", "腰带", "鞋子", "宝石", "斗笠", "军鼓" };
        string[] itemColumns = { "物品位置", "物品ID", "物品号", "持久", "物品名称" };
        string[] bagColumns = { "物品号", "物品ID", "物品号", "持久", "物品名称" };
        string[] magicColumns = { "技能ID", "快捷键", "修练状态", "技能名称", "技能类型" };
        for (int job = 0; job < 3; job++)
        {
            SetHeader(UserItemGrid[job], itemColumns);
            for (int row = 0; row < equipmentSlots.Length && row + 1 < UserItemGrid[job].RowCount; row++)
                UserItemGrid[job].Rows[row + 1].Cells[0].Value = equipmentSlots[row];
            SetHeader(BagItemGrid[job], bagColumns);
            SetHeader(UseMagicGrid[job], magicColumns);
        }
        SetHeader(UseSuccessiveMagicGrid, magicColumns);
    }

    private static void SetHeader(DataGridView grid, string[] labels)
    {
        for (int column = 0; column < labels.Length && column < grid.ColumnCount; column++)
            grid.Rows[0].Cells[column].Value = labels[column];
    }

    private static int NormalizeJob(int job) => job is 1 or 2 ? job : 0;

    private static DataGridView MakeGrid(int rows, int[] columnWidths, int fixedColumnCount = 0, int firstRowHeight = 20)
    {
        var grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            AllowUserToOrderColumns = false,
            ReadOnly = true,
            RowHeadersVisible = false,
            ColumnHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.CellSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
            BackgroundColor = SystemColors.Window,
            BorderStyle = BorderStyle.FixedSingle,
            MultiSelect = true,
            RowTemplate = { Height = 20 }
        };
        for (int column = 0; column < columnWidths.Length; column++)
        {
            grid.Columns.Add($"C{column}", string.Empty);
            grid.Columns[column].Width = columnWidths[column];
            if (column < fixedColumnCount)
            {
                grid.Columns[column].Frozen = true;
                grid.Columns[column].DefaultCellStyle.BackColor = SystemColors.Control;
            }
        }
        grid.Rows.Add(rows);
        for (int row = 0; row < grid.RowCount; row++)
        {
            grid.Rows[row].Height = row == 0 ? firstRowHeight : 20;
        }
        grid.Rows[0].Frozen = true;
        grid.Rows[0].DefaultCellStyle.BackColor = SystemColors.Control;
        grid.Rows[0].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
        return grid;
    }

    private static TabPage MakePage(string title, Control content)
    {
        var page = new TabPage(title);
        page.Controls.Add(content);
        return page;
    }
}

/// <summary>Projection of the item fields read by the original grid formatter.</summary>
public readonly record struct HeroRecordItemView(int Index, int MakeIndex, int Durability, int MaxDurability);

public interface IHeroRecordViewerHost
{
    string GetStandardItemName(int itemIndex);
}

internal sealed class EmptyHeroRecordViewerHost : IHeroRecordViewerHost
{
    public static readonly EmptyHeroRecordViewerHost Instance = new();
    public string GetStandardItemName(int itemIndex) => string.Empty;
}
