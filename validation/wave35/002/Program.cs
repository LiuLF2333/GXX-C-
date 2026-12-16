using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

Application.SetHighDpiMode(HighDpiMode.SystemAware);
using var form = new TFrmConfigMonGen(new FakeHost());
Panel panel = form.Controls.OfType<Panel>().Single();
Label caption = panel.Controls.OfType<Label>().Single();
Check(panel.Dock == DockStyle.Fill, "the caption remains on the lower panel");
Check(form.ListBoxMonGen.ItemHeight == 12, "the list uses the DFM's 12-pixel item height");
Check(form.ListBoxMonGen.TabIndex == 0 && panel.TabIndex == 1,
    "tab navigation follows the DFM list-before-panel order");
Check(caption.Text == "双击条目复制到剪贴板", "the managed caption matches the Delphi DFM");
Check(caption.Dock == DockStyle.Fill && caption.TextAlign == ContentAlignment.MiddleCenter,
    "the VCL panel caption's default horizontal and vertical centering is preserved");
Check(caption.Padding == Padding.Empty, "the centered panel caption has no added left offset");

string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ConfigMonGen.dfm"));
int panelStart = dfm.IndexOf("object pnl: TPanel", StringComparison.Ordinal);
int panelEnd = dfm.IndexOf("\n  end", panelStart, StringComparison.Ordinal);
Check(panelStart >= 0 && panelEnd > panelStart, "the source panel declaration is present");
string panelSource = dfm[panelStart..panelEnd];
Check(panelSource.Contains("Caption = #21452#20987#26465#30446#22797#21046#21040#21098#36148#26495", StringComparison.Ordinal),
    "the Delphi panel caption is source-anchored");
Check(!panelSource.Contains("Alignment =", StringComparison.Ordinal) &&
      !panelSource.Contains("VerticalAlignment =", StringComparison.Ordinal),
    "the VCL panel uses its default centered caption alignment");

Console.WriteLine("ConfigMonGen panel caption parity checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost : IConfigMonGenHost
{
    public bool MultiThreadRun => false;
    public void LockRead(int reason) => throw new InvalidOperationException("The idle fixture must not lock.");
    public IReadOnlyList<MonGenDisplayInfo> GetMonGenItems() => Array.Empty<MonGenDisplayInfo>();
    public void UnlockRead() => throw new InvalidOperationException("The idle fixture must not unlock.");
    public void SetClipboardText(string text) { }
    public DialogResult ShowModal(Form form) => DialogResult.OK;
}
