using System.Globalization;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        string pascal = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GlobaSession.pas"));
        string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GlobaSession.dfm"));
        dfm = dfm.Replace("\r\n", "\n", StringComparison.Ordinal);
        string port = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "GlobaSession.cs"));

        Check(pascal.Contains("StringGrid.RowCount:=FrmIDSoc.GlobaSessionList.Count + 1", StringComparison.Ordinal) &&
              pascal.Contains("if StringGrid.RowCount > 1 then StringGrid.FixedRows:=1", StringComparison.Ordinal),
            "Delphi reserves one fixed row for captions and one row per session-list slot");
        Check(dfm.Contains("DefaultRowHeight = 18", StringComparison.Ordinal) &&
              dfm.Contains("69\n      73\n      70\n      121\n      64", StringComparison.Ordinal),
            "DFM declares the row height and five column widths");
        Check(port.Contains("_stringGrid.Rows[0].Frozen = sessions.Count > 0", StringComparison.Ordinal),
            "the translated fixed row is active only when session list slots exist");

        var host = new SessionHost();
        using var form = new TfrmGlobaSession(host);
        form.RefShow();
        Check(form.StringGrid.Columns.Count == 5 && form.StringGrid.Rows.Count == 1,
            "the empty view retains the DFM's five columns and caption row");
        Check(!form.StringGrid.Rows[0].Frozen && form.StringGrid.Rows[0].Cells[0].Value as string == "登录帐号" &&
              form.StringGrid.Columns[4].Width == 64,
            "the single empty-view caption row is not frozen and preserves the unlabeled fifth column");

        DateTime timestamp = new(2025, 12, 16, 13, 45, 0);
        host.Sessions =
        [
            null,
            new TGlobaSessionInfo("acct", "127.0.0.1", 42, 0, false, false, false, false, 0, timestamp)
        ];
        form.RefShow();
        Check(form.StringGrid.Rows.Count == 3 && form.StringGrid.Rows[0].Frozen &&
              form.StringGrid.Rows[1].Cells[0].Value as string == string.Empty &&
              form.StringGrid.Rows[2].Cells[0].Value as string == "acct",
            "refresh retains the frozen fixed row, nil row, and session order");
        Check(form.StringGrid.Rows[2].Cells[2].Value as string == 42.ToString(CultureInfo.CurrentCulture) &&
              form.StringGrid.Rows[2].Cells[3].Value as string == timestamp.ToString(CultureInfo.CurrentCulture),
            "session ID and date use the current culture, as Delphi's IntToStr and DateTimeToStr do");

        host.Sessions = [];
        form.RefShow();
        Check(form.StringGrid.Rows.Count == 1 && !form.StringGrid.Rows[0].Frozen &&
              form.StringGrid.Rows[0].Cells[0].Value as string == "登录帐号",
            "refreshing back to an empty list clears the fixed-row state like TStringGrid.RowCount := 1");

        Console.WriteLine("Global-session grid fixed-row parity checks passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

internal sealed class SessionHost : IGlobaSessionHost
{
    public IReadOnlyList<TGlobaSessionInfo?> Sessions { get; set; } = [];
    public IReadOnlyList<TGlobaSessionInfo?> ReadGlobaSessions() => Sessions;
}
