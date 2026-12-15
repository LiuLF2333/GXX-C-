using System.Globalization;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

namespace GameOfGeeM2.CSharp.M2Engine.Forms;

/// <summary>Managed view of M2Engine's TMonGenInfo display fields.</summary>
public sealed record MonGenDisplayInfo(string MapName, int X, int Y, string MonsterName)
{
    public override string ToString() => MapName + "(" + X.ToString(CultureInfo.InvariantCulture) + ":" +
        Y.ToString(CultureInfo.InvariantCulture) + ") - " + MonsterName;
}

/// <summary>
/// Supplies the live monster-generation list and the VCL/Win32 operations used by
/// ConfigMonGen. LockRead/UnlockRead must address the same list and be thread-affine.
/// </summary>
public interface IConfigMonGenHost
{
    bool MultiThreadRun { get; }
    void LockRead(int reason);
    IReadOnlyList<MonGenDisplayInfo> GetMonGenItems();
    void UnlockRead();
    void SetClipboardText(string text);
    DialogResult ShowModal(Form form);
}

/// <summary>
/// C# port of ConfigMonGen.pas. Opening appends each current row, matching the source
/// form's lack of a Clear call. Double-click copies the displayed row to the clipboard.
/// </summary>
public sealed class TFrmConfigMonGen : Form
{
    private const int ReadLockReason = 14;
    private readonly IConfigMonGenHost _host;
    private readonly ListBox _listBoxMonGen = new() { Dock = DockStyle.Top, Height = 300, IntegralHeight = false };
    private readonly Panel _panel = new() { Dock = DockStyle.Fill };

    public TFrmConfigMonGen(IConfigMonGenHost host)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new Size(578, 326);
        StartPosition = FormStartPosition.CenterParent;
        Text = "刷怪配置";
        Font = new Font("宋体", 9f, FontStyle.Regular, GraphicsUnit.Point);
        _panel.Controls.Add(new Label
        {
            Dock = DockStyle.Fill,
            Text = "双击条目复制到剪贴板",
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(5, 0, 0, 0)
        });
        _listBoxMonGen.DoubleClick += ListBoxMonGenDblClick;
        Controls.Add(_panel);
        Controls.Add(_listBoxMonGen);
    }

    public ListBox ListBoxMonGen => _listBoxMonGen;

    public DialogResult Open()
    {
        ConfigMonGenLockPolicy.RunScan(
            lockBeforeScan: _host.MultiThreadRun,
            multiThreadRunAtFinally: () => _host.MultiThreadRun,
            lockRead: () => _host.LockRead(ReadLockReason),
            scan: () =>
            {
                foreach (MonGenDisplayInfo monGen in _host.GetMonGenItems())
                {
                    // WinForms ListBox stores the row object itself and displays ToString,
                    // matching VCL AddObject's string/object association.
                    _listBoxMonGen.Items.Add(monGen);
                }
            },
            unlockRead: _host.UnlockRead);
        return _host.ShowModal(this);
    }

    private void ListBoxMonGenDblClick(object? sender, EventArgs e)
    {
        if (_listBoxMonGen.SelectedIndex >= 0)
            _host.SetClipboardText(Convert.ToString(_listBoxMonGen.SelectedItem, CultureInfo.CurrentCulture) ?? string.Empty);
    }
}
