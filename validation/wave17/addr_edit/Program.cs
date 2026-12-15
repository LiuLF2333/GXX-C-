using System.Text;
using GameOfGeeM2.CSharp.DBServer;

var form = new TFrmEditAddr(new TestHost());
try
{
    Check(form.AddrGrid.Rows[0].ReadOnly,
        "The fixed TStringGrid header row must not be editable.");
    Check(form.AcceptButton is null,
        "The Delphi form does not assign the apply-and-close button as a default button.");

    form.ERowCount.Value = -2;
    form.BtnApplyRowClick();
    Check(form.ERowCount.Value == 1 && form.AddrGrid.RowCount == 2,
        "Applying a row count below one clamps to one data row.");
}
finally
{
    form.Dispose();
}

Console.WriteLine("DBServer address editor checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class TestHost : IAddrEditHost
{
    public string GateConfigFileName => "unused";
    public Encoding LegacyEncoding => Encoding.UTF8;
    public void ShowError(string message) => throw new InvalidOperationException(message);
}
