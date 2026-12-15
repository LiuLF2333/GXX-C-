using System.Text;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

ApplicationConfiguration.Initialize();
string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ViewHeroRcd.dfm"), Encoding.Latin1);
Check(dfm.Contains("ActivePage\x07\tTabSheet1", StringComparison.Ordinal),
    "Delphi top-level page defaults to successive-magic page TabSheet1");
Check(dfm.Contains("ActivePage\x07\tTabSheet9", StringComparison.Ordinal),
    "Delphi job-0 page defaults to TabSheet9");
Check(dfm.Contains("ActivePage\x07\x0ATabSheet10", StringComparison.Ordinal),
    "Delphi job-1 page defaults to TabSheet10");
Check(dfm.Contains("ActivePage\x07\x0ATabSheet15", StringComparison.Ordinal),
    "Delphi job-2 page defaults to TabSheet15");

using var form = new TFrmHeroFDBViewer();
form.Show();
Application.DoEvents();
var jobs = Enumerable.Range(1, 3)
    .Select(i => (TabControl)form.PageControlHero.TabPages[i].Controls[0])
    .ToArray();
Check(form.PageControlHero.SelectedIndex == 4, "constructor DFM initial top-level selection");
Check(jobs.Select(page => page.SelectedIndex).SequenceEqual(new[] { 2, 0, 2 }),
    "constructor DFM initial per-job selections");

form.ShowHumData();
Check(form.PageControlHero.SelectedIndex == 0 && jobs.All(page => page.SelectedIndex == 0),
    "ShowHumData resets all page controls to index zero");

Console.WriteLine("Wave9/080 ViewHeroRcd initial tab selection checks passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
