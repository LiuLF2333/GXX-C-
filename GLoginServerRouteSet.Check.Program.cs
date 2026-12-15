using System.Windows.Forms;
using GameOfGeeM2.CSharp.GameCenter;

var host = new VerifyHost();
using var form = new LoginServerRouteSetForm(host);

if (form.ClientSize.Width != 482 || form.ClientSize.Height != 357 || form.Left != 840 || form.Top != 365)
    throw new Exception("DFM client size mismatch");
if (form.Controls.Count != 1 || form.Controls[0] is not GroupBox group ||
    group.Left != 8 || group.Top != 8 || group.Width != 457 || group.Height != 153)
    throw new Exception("DFM group box mismatch");
if (form.Open(true) != DialogResult.OK || !form.NewRouteMode || host.LastMode != true)
    throw new Exception("new-route mode modal handoff mismatch");
if (form.Open(false) != DialogResult.Cancel || form.NewRouteMode || host.LastMode != false)
    throw new Exception("existing-route mode modal handoff mismatch");

Console.WriteLine("GLoginServerRouteSet smoke checks passed");

sealed class VerifyHost : ILoginServerRouteSetHost
{
    public bool? LastMode { get; private set; }
    private int _calls;

    public DialogResult ShowModal(Form form, bool isNewRouteMode)
    {
        LastMode = isNewRouteMode;
        _calls++;
        return _calls == 1 ? DialogResult.OK : DialogResult.Cancel;
    }
}
