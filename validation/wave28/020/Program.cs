using System.Reflection;
using System.Windows.Forms;

namespace GameOfGeeM2.CSharp.DBServer;

internal static class Program
{
    private static void Main()
    {
        var form = new DbServerMainForm();
        try
        {
            var field = typeof(DbServerMainForm).GetField("LabelDeleteHero", BindingFlags.Instance | BindingFlags.NonPublic)
                ?? throw new InvalidOperationException("LabelDeleteHero designer field is missing.");
            var label = field.GetValue(form) as Label
                ?? throw new InvalidOperationException("LabelDeleteHero was not initialized as a label.");
            if (label.Text != "删除英雄:0")
                throw new InvalidOperationException($"Expected Delphi counter caption '删除英雄:0', got '{label.Text}'.");
            Console.WriteLine("DBServer designer DeleteHero caption check passed.");
        }
        finally
        {
            form.Dispose();
        }
    }
}

public sealed partial class DbServerMainForm : Form
{
    public DbServerMainForm() => InitializeComponent();
}
