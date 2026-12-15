using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.LoginSrv;

internal static class Program
{
    [STAThread]
    private static int Main()
    {
        ApplicationConfiguration.Initialize();
        var host = new TestHost();
        using var form = new AccountViewForm(host);
        Check(form.ClientSize.Width == 402 && form.ClientSize.Height == 456, "DFM form client size");
        Check(form.Text == "EQ<P" && form.Location.X == 377 && form.Location.Y == 120, "DFM caption/location");
        byte[] dfm = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "FAccountView.dfm"));
        byte[] sourceFont = [.. Encoding.ASCII.GetBytes("Font.Name"), 0x12, 0x02, 0x00, 0x00, 0x00, 0x8B, 0x5B, 0x53, 0x4F];
        Check(dfm.AsSpan().IndexOf(sourceFont) >= 0, "DFM stores the 宋体 font name");
        byte[] sourcePpi = [.. Encoding.ASCII.GetBytes("PixelsPerInch"), 0x02, 0x60];
        Check(dfm.AsSpan().IndexOf(sourcePpi) >= 0, "DFM is authored at 96 PPI");
        Check(form.Font.Name == "宋体" && Math.Abs(form.Font.SizeInPoints - 9F) < 0.01F,
            "DFM ANSI font is 宋体 at 9 points");
        Check(form.EdFindID.Left == 8 && form.EdFindID.Top == 408 && form.EdFindID.Width == 193, "ID edit layout");
        Check(form.EdFindIP.Left == 208 && form.EdFindIP.Top == 408 && form.EdFindIP.Width == 185, "IP edit layout");
        Check(form.ListBox1.Items.Count == 0 && form.ListBox2.Items.Count == 0, "initial empty lists");

        form.LoadAccountLists();
        Check(form.ListBox1.Items.Cast<string>().SequenceEqual(host.Accounts), "account snapshot loaded in order");
        Check(form.ListBox2.Items.Cast<string>().SequenceEqual(host.Ips), "IP snapshot loaded in order");
        Check(form.ListBox1.SelectedIndex == -1, "loading resets selection");

        form.ListBox1.SelectedIndex = 0;
        form.EdFindID.Text = "same";
        form.EdFindIDKeyPress(form.EdFindID, new KeyPressEventArgs('x'));
        Check(form.ListBox1.SelectedIndex == 0, "non-enter leaves selection");
        form.EdFindIDKeyPress(form.EdFindID, new KeyPressEventArgs('\r'));
        Check(form.ListBox1.SelectedIndex == 2, "exact duplicate search selects last row");
        form.EdFindID.Text = "Same";
        form.EdFindIDKeyPress(form.EdFindID, new KeyPressEventArgs('\r'));
        Check(form.ListBox1.SelectedIndex == 2, "case-sensitive miss preserves current selection");
        form.ListBox2.SelectedIndex = 0;
        form.EdFindIP.Text = "192.0.2.2";
        form.EdFindIPKeyPress(form.EdFindIP, new KeyPressEventArgs('\r'));
        Check(form.ListBox2.SelectedIndex == 1, "IP search selects exact row");

        form.LoadAccountLists();
        Check(form.ListBox1.Items.Cast<string>().SequenceEqual(host.Accounts) && form.ListBox1.SelectedIndex == -1,
            "reload replaces data and clears selection");
        Console.WriteLine("FAccountView compatibility checks passed.");
        return 0;
    }

    private static void Check(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }

    private sealed class TestHost : IAccountViewHost
    {
        public IReadOnlyList<string> Accounts { get; } = new[] { "first", "same", "same", "用户" };
        public IReadOnlyList<string> Ips { get; } = new[] { "192.0.2.1", "192.0.2.2" };
        public IReadOnlyList<string> GetAccountCostList() => Accounts;
        public IReadOnlyList<string> GetIpAddressCostList() => Ips;
    }
}
