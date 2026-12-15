using GameOfGeeM2.CSharp.GameCenter;
using System.Windows.Forms;

ApplicationConfiguration.Initialize();
using var host = new CheckHost();
using var form = new LoginServerConfigForm(host);
if (form.Text != "登录服务器高级设置" || form.ClientSize.Width != 545 || form.ClientSize.Height != 288)
    throw new Exception("Form DFM geometry/caption mismatch.");
if (form.RouteGrid.Columns.Count != 6 || form.RouteGrid.Rows.Count != 4)
    throw new Exception("Route grid dimensions mismatch.");
if (!form.RouteGrid.ReadOnly || form.RouteGrid.AllowUserToAddRows || form.RouteGrid.AllowUserToDeleteRows ||
    form.RouteGrid.RowHeadersVisible || form.RouteGrid.ColumnHeadersHeight != 18 ||
    form.RouteGrid.Rows.Cast<DataGridViewRow>().Any(row => row.Height != 18))
    throw new Exception("Route grid behavior or row geometry mismatch.");
string[] captions = ["服务器名称", "路由标识", "登录网关内IP", "登录网关外IP", "角色网关", "端口"];
int[] widths = [102, 62, 93, 86, 91, 42];
for (int i = 0; i < captions.Length; i++)
    if (form.RouteGrid.Columns[i].HeaderText != captions[i] || form.RouteGrid.Columns[i].Width != widths[i])
        throw new Exception($"Route grid column {i} mismatch.");
if (form.Open() != DialogResult.OK || !ReferenceEquals(host.LastForm, form) || host.Calls != 1)
    throw new Exception("Open did not delegate exactly one modal call.");
Console.WriteLine("GLoginServer form and modal smoke checks passed.");

sealed class CheckHost : ILoginServerConfigHost, IDisposable
{
    public Form? LastForm { get; private set; }
    public int Calls { get; private set; }
    public DialogResult ShowModal(Form form) { LastForm = form; Calls++; return DialogResult.OK; }
    public void Dispose() { }
}
