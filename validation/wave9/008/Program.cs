using System.Text.RegularExpressions;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.DBServer;
using GameOfGeeM2.CSharp.DBServer.RecoveredSlices;

var dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Setting.dfm"));
var match = Regex.Match(dfm,
    @"object EditCanDeleteHumanLowLevel: TSpinEdit(?<body>.*?)end",
    RegexOptions.Singleline | RegexOptions.CultureInvariant);
Check(match.Success, "DFM contains the delete-level spin edit");
Check(Regex.IsMatch(match.Groups["body"].Value, @"MinValue\s*=\s*0") &&
      Regex.IsMatch(match.Groups["body"].Value, @"MaxValue\s*=\s*0"),
    "Delphi DFM sets both range bounds to zero (the unbounded TSpinEdit sentinel)");

Check(Wave9_008_DeleteHumanLevelRangePolicy.PreserveUnboundedValue(-7, 0, 0) == -7,
    "unbounded Delphi spin edit preserves negative values");
Check(Wave9_008_DeleteHumanLevelRangePolicy.PreserveUnboundedValue(int.MinValue, 0, 0) == int.MinValue,
    "unbounded Delphi spin edit preserves the signed lower endpoint");
Check(Wave9_008_DeleteHumanLevelRangePolicy.PreserveUnboundedValue(7, 0, 0) == 7,
    "unbounded Delphi spin edit preserves positive values");
Check(Wave9_008_DeleteHumanLevelRangePolicy.PreserveUnboundedValue(-7, 0, 10) == 0,
    "explicit nonzero maximum/minimum ranges still clamp");

// Exercise the production form and controller: this catches a regression where
// the extracted Delphi rule remains correct but the actual editor gets bounded.
var host = new FakeHost { Settings = { CanDeleteHumanLowLevel = -7 } };
var controller = new DbSettingController(host);
Check(controller.Open().CanDeleteHumanLowLevel == -7,
    "controller opens the negative value without clamping");
using (var form = new DbServerSettingForm(host))
{
    var deleteSpin = Descendants(form).OfType<NumericUpDown>()
        .Single(control => control.Minimum == int.MinValue && control.Maximum == int.MaxValue);
    Check(deleteSpin.Value == -7, "production form displays the negative value");
    deleteSpin.Value = int.MinValue;
    Check(deleteSpin.Value == int.MinValue, "production form accepts the signed lower endpoint");
}
var save = controller.Open();
save.CanDeleteHumanLowLevel = int.MinValue;
controller.Save(save);
Check(host.Settings.CanDeleteHumanLowLevel == int.MinValue,
    "production controller saves the full signed lower endpoint");
save.CanDeleteHumanLowLevel = int.MaxValue;
controller.Save(save);
Check(host.Settings.CanDeleteHumanLowLevel == int.MaxValue,
    "production controller saves the full signed upper endpoint");
Console.WriteLine("Wave9/008 Delphi TSpinEdit unbounded-range checks passed.");

static void Check(bool condition, string message)
{
    if (!condition)
        throw new InvalidOperationException(message);
}

static IEnumerable<Control> Descendants(Control parent)
{
    foreach (Control child in parent.Controls)
    {
        yield return child;
        foreach (Control descendant in Descendants(child))
            yield return descendant;
    }
}

sealed class FakeHost : IDbSettingHost
{
    public DbServerSettingState Settings { get; } = new();
    public IList<string> NewHumanNameFilters { get; } = DbServerSettingState.DefaultNewHumanNameFilters();
    public IList<string> RankingNameFilters { get; } = DbServerSettingState.DefaultRankingNameFilters();
    public string ConfigurationFileName => "settings.ini";
    public string FilePathPrefix => string.Empty;
    public IDbSettingIniStore? CreateIniStore(string configurationFileName) => null;
    public void SaveTextLines(string fileName, IReadOnlyList<string> lines) { }
}
