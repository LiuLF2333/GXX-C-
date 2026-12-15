using System.Drawing;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        using var form = new FrmCustomMoney();
        if (form.Name != "FrmCustomMoney" || form.Text != "FrmCustomMoney") throw new Exception("form identity");
        if (form.ClientSize != new Size(635, 299)) throw new Exception("DFM client size");
        if (form.Font.Name != "Tahoma" || form.Font.Size != 8.25f) throw new Exception("DFM font");
        if (form.Controls.Count != 0) throw new Exception("empty DFM control collection");
        Console.WriteLine("Custom-money form smoke passed");
    }
}
