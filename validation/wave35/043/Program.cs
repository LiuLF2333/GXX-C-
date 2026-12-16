using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

Application.SetHighDpiMode(HighDpiMode.SystemAware);
using var form = new TFrmConfigMonGen(new FakeHost());
ListBox list = form.ListBoxMonGen;
Panel panel = form.Controls.OfType<Panel>().Single();
Console.WriteLine($"Form {form.ClientSize}, font={form.Font.Name}/{form.Font.SizeInPoints}/{form.Font.Height}; list {list.Bounds}, itemHeight={list.ItemHeight}, integral={list.IntegralHeight}, tabIndex={list.TabIndex}; panel={panel.Bounds}, border={panel.BorderStyle}, tabIndex={panel.TabIndex}");

string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ConfigMonGen.dfm"));
int listStart = dfm.IndexOf("object ListBoxMonGen: TListBox", StringComparison.Ordinal);
int listEnd = dfm.IndexOf("\n  end", listStart, StringComparison.Ordinal);
if (listStart < 0 || listEnd < 0) throw new InvalidOperationException("DFM listbox block missing.");
string listSource = dfm[listStart..listEnd];
Check(listSource.Contains("ItemHeight = 12", StringComparison.Ordinal), "DFM explicit item height is 12");
Check(list.ItemHeight == 12, $"WinForms list item height {list.ItemHeight} matches Delphi ItemHeight 12");
Check(list.TabIndex == 0 && panel.TabIndex == 1, "WinForms tab order matches DFM listbox 0 / panel 1");

Console.WriteLine("ConfigMonGen appearance cross-check passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeHost : IConfigMonGenHost
{
    public bool MultiThreadRun => false;
    public void LockRead(int reason) => throw new InvalidOperationException();
    public IReadOnlyList<MonGenDisplayInfo> GetMonGenItems() => Array.Empty<MonGenDisplayInfo>();
    public void UnlockRead() => throw new InvalidOperationException();
    public void SetClipboardText(string text) { }
    public DialogResult ShowModal(Form form) => DialogResult.OK;
}
