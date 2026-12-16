using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.Forms;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

string formSource = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmHeroMagicCondition.pas"));
string formDfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "uFrmHeroMagicCondition.dfm"));
string projectOptions = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "M2Server.cfg"));
Require(formSource.Contains("FCondition.HeroLevelCheck.CompareSymbol := TCompareSymbol(cbbHeroLevelCompareSymbol.ItemIndex)", StringComparison.Ordinal),
    "Delphi writes the comparison enum from the ComboBox item index");
Require(formSource.Contains("FCondition.HeroLevelCheck.CompareType := THeroLevelCompareType(cbbHeroLevelCompareType.ItemIndex)", StringComparison.Ordinal),
    "Delphi writes the level comparison enum from the ComboBox item index");
Require(projectOptions.Contains("-$Z1", StringComparison.Ordinal),
    "M2Server uses one-byte enum storage");
Require(formDfm.Contains("ClientHeight = 306", StringComparison.Ordinal) &&
        formDfm.Contains("ClientWidth = 618", StringComparison.Ordinal) &&
        formDfm.Contains("OnCreate = FormCreate", StringComparison.Ordinal) &&
        formDfm.Contains("OnClick = btnOKClick", StringComparison.Ordinal) &&
        formDfm.Contains("OnChange = cbbHeroLevelCompareTypeChange", StringComparison.Ordinal),
    "dialog dimensions and event wiring remain anchored to the DFM");

var defaults = new UCustomHeroMagicUseCondition();
Exception? defaultFailure = null;
var defaultThread = new Thread(() =>
{
    try
    {
        using var form = new uFrmHeroMagicCondition(defaults);
        Require(form.Symbols["HeroLevel"].Items.Cast<string>().SequenceEqual(["<", "<=", "=", ">", ">="]),
            "comparison symbol order matches the Delphi enum names");
        Require(form.Types["HeroLevel"].Items.Cast<string>().SequenceEqual(["目标等级", "固定等级"]),
            "hero-level comparison type order matches Delphi");
        Require(form.Types["HeroHP"].Items.Cast<string>().SequenceEqual(["固定值", "百分比"]),
            "HP comparison type order matches Delphi");
        Require(form.Symbols.Values.All(combo => combo.SelectedIndex == 0) &&
                form.Types.Values.All(combo => combo.SelectedIndex == 0) &&
                form.Values.Values.All(value => value.Value == 0),
            "zero-valued Delphi condition defaults display their first enum items and zero numbers");
        form.Show();
        Require(!form.Values["HeroLevel"].Visible, "target-level comparison hides the fixed-level input");
        form.Types["HeroLevel"].SelectedIndex = 1;
        Require(form.Values["HeroLevel"].Visible, "fixed-level selection shows the numeric input");
        form.Types["HeroLevel"].SelectedIndex = 0;
        Require(!form.Values["HeroLevel"].Visible, "returning to target-level selection hides the numeric input");
        form.Close();
    }
    catch (Exception ex) { defaultFailure = ex; }
});
defaultThread.SetApartmentState(ApartmentState.STA);
defaultThread.Start();
defaultThread.Join();
if (defaultFailure is not null) throw defaultFailure;

Exception? failure = null;
var thread = new Thread(() =>
{
    try
    {
        var invalid = new UCustomHeroMagicUseCondition();
        invalid.HeroLevelCheck.CompareSymbol = (CompareSymbol)(-1);
        invalid.HeroLevelCheck.CompareType = (UCustomHeroLevelCompareType)(-1);
        invalid.HeroHpCheck.CompareSymbol = (CompareSymbol)(-1);
        invalid.HeroHpCheck.CompareType = (UCustomHeroHpCompareType)(-1);

        using var form = new uFrmHeroMagicCondition(invalid);
        Require(form.Symbols["HeroLevel"].SelectedIndex == -1 && form.Types["HeroLevel"].SelectedIndex == -1,
            "out-of-range enum values display as an unselected Delphi ComboBox index");

        var accepted = new UCustomHeroMagicUseCondition();
        form.ApplyTo(accepted);
        Require((int)accepted.HeroLevelCheck.CompareSymbol == byte.MaxValue &&
                (int)accepted.HeroLevelCheck.CompareType == byte.MaxValue,
            "accepting an unmatched level ComboBox index narrows -1 to Delphi's byte enum value 255");
        Require((int)accepted.HeroHpCheck.CompareSymbol == byte.MaxValue &&
                (int)accepted.HeroHpCheck.CompareType == byte.MaxValue,
            "accepting unmatched HP ComboBox indexes narrows -1 to Delphi's byte enum value 255");
    }
    catch (Exception ex) { failure = ex; }
});
thread.SetApartmentState(ApartmentState.STA);
thread.Start();
thread.Join();
if (failure is not null) throw failure;

Console.WriteLine("Hero magic condition Delphi enum narrowing checks passed.");
