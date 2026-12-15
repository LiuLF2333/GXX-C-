using System;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;

sealed class Owner : IWin32Window { public IntPtr Handle => IntPtr.Zero; }

sealed class Program
{
    public static void Main()
    {
        var owner = new Owner();
        IWin32Window? routeOwner = null;
        var calls = 0;
        var binding = new DbServerSelectGateRuntimeBinding(
            ip => { calls++; return ("10.0.0.9", 7200); },
            o => routeOwner = o,
            (form, passedOwner) =>
            {
                if (!ReferenceEquals(owner, passedOwner)) throw new Exception("owner was not forwarded");
                var dialog = (TfrmTestSelGate)form;
                dialog.EditSelGate.Text = " 127.0.0.1 ";
                dialog.ButtonTestClick(null, EventArgs.Empty);
                if (dialog.EditGameGate.Text != "10.0.0.9:7200") throw new Exception("route result mismatch");
                dialog.Button1Click(null, EventArgs.Empty);
            });
        binding.Show(owner);
        if (calls != 1 || routeOwner is not TfrmTestSelGate) throw new Exception("binding lifecycle mismatch");
        Console.WriteLine("DBServer select-gate binding checks passed");
    }
}
