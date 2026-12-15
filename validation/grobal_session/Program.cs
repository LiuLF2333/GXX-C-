using GameOfGeeM2.CSharp.LoginSrv;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GrobalSession.pas"));
        string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GrobalSession.dfm"));
        string candidate = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GrobalSession.cs.source"));
        if (!pas.Contains("RefGridSession();", StringComparison.Ordinal) ||
            !dfm.Contains("object ButtonRefGrid: TButton", StringComparison.Ordinal) ||
            dfm.Contains("OnClick", StringComparison.Ordinal) ||
            candidate.Contains("ButtonRefGrid.Click", StringComparison.Ordinal))
            throw new Exception("GrobalSession refresh button must remain unwired, matching the Delphi DFM.");

        var sessions = new LoginSrvSessionList();
        var host = new GrobalSessionHost(sessions);
        using var form = new TfrmGrobalSession(host);

        // Empty list keeps exactly the source's one blank data row.
        form.RefGridSession();
        if (form.Controls.OfType<Panel>().Single().Controls.OfType<Label>().Single().Text != "正在取得数据...")
            throw new Exception("Loading status text mismatch.");

        // The Delphi DFM does not bind ButtonRefGrid.OnClick. Preserve that inactive
        // control rather than inventing refresh behavior based on its caption.
        var button = form.Controls.OfType<Button>().Single();
        var status = form.Controls.OfType<Panel>().Single().Controls.OfType<Label>().Single();
        status.Text = "sentinel";
        button.PerformClick();
        if (status.Text != "sentinel")
            throw new Exception("Unwired Delphi refresh button must not trigger a grid refresh.");

        const int workers = 8;
        const int rowsPerWorker = 500;
        Parallel.For(0, workers, worker =>
        {
            for (int i = 0; i < rowsPerWorker; i++)
            {
                int id = worker * rowsPerWorker + i + 1;
                sessions.Add(new LoginSrvConnectionInfo($"user{id}", $"10.0.{worker}.{i % 255}", $"srv{worker}", id,
                    id % 2 == 0, id % 3 == 0, (uint)i, (uint)i, false, worker));
            }
        });

        // Concurrent updates serialize against the same session-list critical section.
        Parallel.For(0, workers, worker =>
        {
            for (int i = 0; i < 200; i++)
                sessions.Update(worker * rowsPerWorker + i + 1, "updated-server", i % 2 == 0);
        });
        form.RefGridSession();

        var grid = form.Controls.OfType<Panel>().Single().Controls.OfType<DataGridView>().Single();
        if (grid.Rows.Count != workers * rowsPerWorker) throw new Exception($"Unexpected row count {grid.Rows.Count}.");
        if ((string?)grid.Rows[0].Cells[0].Value != "0") throw new Exception("Index column mismatch.");
        DataGridViewRow? evenSession = grid.Rows.Cast<DataGridViewRow>()
            .SingleOrDefault(row => (string?)row.Cells[4].Value == "2");
        DataGridViewRow? oddSession = grid.Rows.Cast<DataGridViewRow>()
            .SingleOrDefault(row => (string?)row.Cells[4].Value == "1");
        if ((string?)evenSession?.Cells[5].Value != "是") throw new Exception("Charge flag true formatting mismatch.");
        if ((string?)oddSession?.Cells[5].Value != "否") throw new Exception("Charge flag mismatch.");

        if (!sessions.RemoveBySessionId(1) || sessions.RemoveBySessionId(1))
            throw new Exception("Session delete/source kicked-session filter mismatch.");
        sessions.Add(new LoginSrvConnectionInfo("kick", "127.0.0.1", "srv", 999_999, false, IsKicked: true));
        if (sessions.RemoveBySessionId(999_999)) throw new Exception("Kicked sessions must be ignored by SessionDel.");

        Console.WriteLine("PASS: exact columns/fields, blank-list behavior, level formatting, and concurrent list access.");
    }
}
