using System.Windows.Forms;
using GameOfGeeM2.CSharp.GameCenter;

ApplicationConfiguration.Initialize();
var host = new RecordingHost();
using var form = new LoginServerRouteSetForm(host);

Check(form.ClientSize.Width == 482 && form.ClientSize.Height == 357, "DFM client size");
Check(form.Location.X == 840 && form.Location.Y == 365, "DFM location");
Check(form.Text == "路由设置", "DFM caption");
Check(form.FormBorderStyle == FormBorderStyle.FixedSingle && form.MinimizeBox && !form.MaximizeBox,
    "DFM border icons and style");
var group = form.Controls.OfType<GroupBox>().Single();
Check(group.Left == 8 && group.Top == 8 && group.Width == 457 && group.Height == 153,
    "single DFM group box bounds");
Check(group.Controls.Count == 0, "source dialog has no route editors or buttons");

host.Result = DialogResult.OK;
Check(form.Open(true) == DialogResult.OK && form.NewRouteMode, "new-route mode is stored before modal display");
Check(ReferenceEquals(host.LastForm, form) && host.LastMode, "modal host receives this form and the new-route mode");

host.Result = DialogResult.Cancel;
Check(form.Open(false) == DialogResult.Cancel && !form.NewRouteMode, "existing-route mode is stored before modal display");
Check(ReferenceEquals(host.LastForm, form) && !host.LastMode, "modal host receives the existing-route mode");
Check(host.CallCount == 2, "each Open call invokes ShowModal once");

Console.WriteLine("GLoginServerRouteSet modal/layout checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class RecordingHost : ILoginServerRouteSetHost
{
    public DialogResult Result { get; set; }
    public Form? LastForm { get; private set; }
    public bool LastMode { get; private set; }
    public int CallCount { get; private set; }

    public DialogResult ShowModal(Form form, bool isNewRouteMode)
    {
        LastForm = form;
        LastMode = isNewRouteMode;
        CallCount++;
        return Result;
    }
}
