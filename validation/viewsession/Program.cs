using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

ApplicationConfiguration.Initialize();
var source = new FakeSessions([
    new TSessInfo("acct-A", "10.0.0.1", 42, 7, 2),
    new TSessInfo("acct-B", "10.0.0.2", 43, 0, 0),
    new TSessInfo("closed", "10.0.0.3", 44, 4, 1, Close: true)
]);
using var form = new TfrmViewSession(source);
form.Show();
Application.DoEvents();
Check(form.ClientSize.Width == 406 && form.ClientSize.Height == 171, "DFM client bounds");
Check(form.GridSession.ColumnCount == 6 && form.GridSession.Columns[0].Width == 34 && form.GridSession.Columns[5].Width == 58, "six DFM columns");
Check(form.GridSession.Rows[0].Cells[0].Value?.ToString() == "序号" && form.GridSession.Rows[0].Cells[5].Value?.ToString() == "充值模式", "source cell captions");
form.RefGridSession();
Check(source.LockCalls == 1 && source.UnlockCalls == 1 && !source.IsLocked, "source list lock lifetime");
Check(form.GridSession.Visible, "successful refresh restores grid visibility");
Check(form.GridSession.Rows.Count == 4, "row count tracks records plus title row");
Check(form.GridSession.Rows[1].Cells[0].Value?.ToString() == "0" && form.GridSession.Rows[1].Cells[3].Value?.ToString() == "42", "zero-based row and session id");
Check(form.GridSession.Rows[3].Cells[0].Value is null, "closed sessions leave blank rows");
source.Items[1] = source.Items[1] with { Close = true };
form.RefGridSession();
Check(form.GridSession.Rows[2].Cells[1].Value?.ToString() == "acct-B", "closed-row stale cell behavior retained");
source.Items.Clear();
form.RefGridSession();
Check(form.GridSession.Rows.Count == 2 && form.GridSession.Rows[1].Cells[0].Value?.ToString() == string.Empty, "empty list retains one blank data row");

var failingSource = new FakeSessions([new TSessInfo("error", "10.0.0.9", 99, 0, 0)])
    { GetItemFailure = new InvalidOperationException("row read") };
using var failingForm = new TfrmViewSession(failingSource);
failingForm.Show();
Application.DoEvents();
try { failingForm.RefGridSession(); throw new Exception("expected row read failure"); }
catch (InvalidOperationException ex) when (ex.Message == "row read") { }
Check(!failingSource.IsLocked && failingSource.UnlockCalls == 1, "row failure still unlocks source list");
Check(!failingForm.GridSession.Visible, "Delphi leaves grid hidden when a refresh fails");
Console.WriteLine("ViewSession layout, refresh, closed-row and lock checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeSessions(List<TSessInfo> items) : IViewSessionSource
{
    private readonly List<TSessInfo> _items = items;
    public int LockCalls { get; private set; }
    public int UnlockCalls { get; private set; }
    public bool IsLocked { get; private set; }
    public List<TSessInfo> Items => _items;
    public Exception? GetItemFailure { get; init; }
    public int Count { get { Check(IsLocked, "Count read without source lock"); return _items.Count; } }
    public void Lock() { if (IsLocked) throw new InvalidOperationException("double lock"); IsLocked = true; LockCalls++; }
    public void Unlock() { Check(IsLocked, "unlock without lock"); IsLocked = false; UnlockCalls++; }
    public TSessInfo GetItem(int index) { Check(IsLocked, "item read without source lock"); if (GetItemFailure is not null) throw GetItemFailure; return _items[index]; }
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
