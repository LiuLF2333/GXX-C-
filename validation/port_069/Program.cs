using GameOfGeeM2.CSharp.M2Engine;
using GameOfGeeM2.CSharp.M2Engine.Forms;
using System.Windows.Forms;

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

Exception? failure = null;
var thread = new Thread(() =>
{
    try
    {
        var original = new UCustomHeroMagicUseCondition();
        original.HeroLevelCheck.Checked = true;
        original.HeroLevelCheck.CompareSymbol = CompareSymbol.GreaterOrEqual;
        original.HeroLevelCheck.CompareType = UCustomHeroLevelCompareType.FixedLevel;
        original.HeroLevelCheck.CompareValue = uint.MaxValue;
        original.HeroHpCheck.Checked = true;
        original.HeroHpCheck.CompareSymbol = CompareSymbol.Less;
        original.HeroHpCheck.CompareType = UCustomHeroHpCompareType.Percentage;
        original.HeroHpCheck.CompareValue = 73;
        original.TargetStatusCheck.Poisoning = true;
        original.TargetStatusCheck.UnCobwebWinding = true;
        original.FriendCountCheck.Checked = true;
        original.FriendCountCheck.CheckRange = 9;
        original.FriendCountCheck.CheckValue = 2;
        original.StraightLineCheck = true;

        using var form = new uFrmHeroMagicCondition(original);
        Require(form.ClientSize.Width == 618 && form.ClientSize.Height == 306, "DFM dimensions changed");
        Require(form.Symbols["HeroLevel"].Items.Cast<string>().SequenceEqual(new[] { "<", "<=", "=", ">", ">=" }), "Comparison symbols/order changed");
        Require(form.Types["HeroLevel"].SelectedIndex == 1 && form.Values["HeroLevel"].Value == uint.MaxValue, "Level fields did not load");
        form.Show();
        Require(form.Values["HeroLevel"].Visible, "Fixed-level numeric input should be visible");
        Require(form.Types["HeroHP"].Items.Cast<string>().SequenceEqual(new[] { "固定值", "百分比" }), "HP type labels changed");
        Require(form.Checks["Poisoning"].Checked && form.Checks["UnCobwebWinding"].Checked, "Target statuses did not load");
        Require(form.Values["FriendRange"].Value == 9 && form.Values["FriendCount"].Value == 2, "Actor count fields did not load");
        Require(form.Checks["StraightLine"].Checked, "Straight-line flag did not load");

        // Cancellation leaves the caller's object unchanged because the form edits a private copy.
        form.Checks["HeroLevel"].Checked = false;
        form.Checks["HeroMP"].Checked = true;
        form.Symbols["HeroMP"].SelectedIndex = 2;
        form.Types["HeroMP"].SelectedIndex = 0;
        form.Values["HeroMP"].Value = 14;
        form.Checks["FriendCount"].Checked = false;
        form.Checks["UnCobwebWinding"].Checked = false;
        form.Checks["StraightLine"].Checked = false;
        Require(original.HeroLevelCheck.Checked && !original.HeroMpCheck.Checked && original.StraightLineCheck,
            "Control editing mutated caller before acceptance");

        var accepted = new UCustomHeroMagicUseCondition();
        form.ApplyTo(accepted);
        Require(!accepted.HeroLevelCheck.Checked, "Hero level flag not applied");
        Require(accepted.HeroMpCheck.Checked && accepted.HeroMpCheck.CompareSymbol == CompareSymbol.Equal &&
                accepted.HeroMpCheck.CompareValue == 14, "Hero MP fields not applied");
        Require(!accepted.FriendCountCheck.Checked && !accepted.TargetStatusCheck.UnCobwebWinding &&
                !accepted.StraightLineCheck, "Status/count/straight-line edits not applied");
        Require(original.HeroLevelCheck.Checked, "Applying to the editor target changed the source object");
        form.Close();

        bool nullRejected = false;
        try { _ = new uFrmHeroMagicCondition(null!); }
        catch (ArgumentNullException) { nullRejected = true; }
        Require(nullRejected, "Null condition must be rejected");

        var cancelTarget = new UCustomHeroMagicUseCondition();
        cancelTarget.HeroLevelCheck.Checked = true;
        bool cancelEditorFound = false;
        using (var timer = new System.Windows.Forms.Timer { Interval = 50 })
        {
            timer.Tick += (_, _) =>
            {
                var editor = Application.OpenForms.OfType<uFrmHeroMagicCondition>().LastOrDefault();
                if (editor is null) return;
                cancelEditorFound = true;
                editor.Checks["HeroLevel"].Checked = false;
                editor.DialogResult = DialogResult.Cancel;
                editor.Close();
                timer.Stop();
            };
            timer.Start();
            bool dialogAccepted = uFrmHeroMagicCondition.Show(null, cancelTarget);
            Require(!dialogAccepted && cancelEditorFound, "Cancel result was not returned");
            Require(cancelTarget.HeroLevelCheck.Checked, "Cancel must leave caller condition unchanged");
        }

        var okTarget = new UCustomHeroMagicUseCondition();
        bool okEditorFound = false;
        using (var timer = new System.Windows.Forms.Timer { Interval = 50 })
        {
            timer.Tick += (_, _) =>
            {
                var editor = Application.OpenForms.OfType<uFrmHeroMagicCondition>().LastOrDefault();
                if (editor is null) return;
                okEditorFound = true;
                editor.Checks["HeroLevel"].Checked = true;
                editor.Symbols["HeroLevel"].SelectedIndex = (int)CompareSymbol.Greater;
                editor.Types["HeroLevel"].SelectedIndex = (int)UCustomHeroLevelCompareType.FixedLevel;
                editor.Values["HeroLevel"].Value = 88;
                editor.DialogResult = DialogResult.OK;
                editor.Close();
                timer.Stop();
            };
            timer.Start();
            bool dialogAccepted = uFrmHeroMagicCondition.Show(null, okTarget);
            Require(dialogAccepted && okEditorFound, "OK result was not returned");
            Require(okTarget.HeroLevelCheck.Checked && okTarget.HeroLevelCheck.CompareSymbol == CompareSymbol.Greater &&
                    okTarget.HeroLevelCheck.CompareValue == 88, "OK must commit edited values to the caller");
        }
    }
    catch (Exception ex) { failure = ex; }
});
thread.SetApartmentState(ApartmentState.STA);
thread.Start();
thread.Join();
if (failure is not null) throw failure;
Console.WriteLine("hero-magic condition dialog checks passed");
