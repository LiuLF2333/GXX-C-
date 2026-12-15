using System.Drawing;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var settings = new ActionSpeedSettings { ActionIntervalTime = 111, RunLongHitIntervalTime = 222, RunHitIntervalTime = 333, WalkHitIntervalTime = 444, RunMagicIntervalTime = 555 };
        var host = new Host();
        var form = new ActionSpeedConfigForm(settings, host);
        if (form.ClientSize != new Size(314, 256) || form.FormBorderStyle != FormBorderStyle.FixedSingle) throw new Exception("DFM frame");
        var outerGroup = form.Controls.OfType<GroupBox>().Single();
        var actionControl = form.Controls.Find("ControlActionInterval", true).OfType<CheckBox>().Single();
        var actionInterval = form.Controls.Find("ActionIntervalTime", true).OfType<NumericUpDown>().Single();
        if (actionControl.Parent != outerGroup || actionControl.Left != 8 || actionControl.Top != -1 || actionControl.Width != 121)
            throw new Exception("DFM parent checkbox placement");
        if (actionInterval.Width != 53 || actionInterval.Parent is not GroupBox { Left: 8, Top: 16 })
            throw new Exception("DFM action interval group layout");
        if (form.Controller.IsModified) throw new Exception("opening starts clean");
        form.Controller.SetActionInterval(2000);
        if (!form.Controller.IsModified || settings.ActionIntervalTime != 2000) throw new Exception("live update and dirty flag");
        form.Controller.SetFineIncrement(true);
        if (form.Controller.Increment != 1) throw new Exception("fine increment");
        form.Controller.SetFineIncrement(false);
        if (form.Controller.Increment != 10) throw new Exception("normal increment");
        bool rangeRejected = false;
        try { form.Controller.SetWalkHitInterval(9); } catch (ArgumentOutOfRangeException) { rangeRejected = true; }
        if (!rangeRejected) throw new Exception("minimum range");
        form.Controller.SetActionControl(false);
        form.Controller.SetRunHitControl(true);
        if (settings.ControlActionInterval || settings.ControlRunHit || form.Controller.RunHitEnabled) throw new Exception("parent disable forces child inactive");
        form.Controller.SetActionControl(true);
        form.Controller.SetRunHitControl(true);
        if (!settings.ControlActionInterval || !settings.ControlRunHit || !form.Controller.RunHitEnabled) throw new Exception("parent re-enable restores checked child");
        if (form.Controller.RequestClose()) throw new Exception("modified close prompt rejection");
        host.ConfirmResult = true;
        if (!form.Controller.RequestClose()) throw new Exception("modified close confirm");
        host.ConfirmResult = false;
        form.Controller.RestoreDefaults();
        if (settings.ActionIntervalTime != 2000) throw new Exception("default cancellation");
        host.ConfirmResult = true;
        form.Controller.RestoreDefaults();
        if (settings.ActionIntervalTime != 400 || settings.RunLongHitIntervalTime != 800 || settings.RunHitIntervalTime != 800 || settings.WalkHitIntervalTime != 800 || settings.RunMagicIntervalTime != 900) throw new Exception("default values");
        if (!settings.ControlActionInterval || !settings.ControlRunLongHit || !settings.ControlRunHit || !settings.ControlWalkHit || !settings.ControlRunMagic) throw new Exception("default switches");
        form.Controller.Save();
        if (form.Controller.IsModified) throw new Exception("save clears dirty");
        string[] expectedKeys = ["ControlActionInterval", "ControlWalkHit", "ControlRunLongHit", "ControlRunHit", "ControlRunMagic", "ActionIntervalTime", "RunLongHitIntervalTime", "RunHitIntervalTime", "WalkHitIntervalTime", "RunMagicIntervalTime"];
        if (!host.Writes.Select(w => w.Key).SequenceEqual(expectedKeys)) throw new Exception("INI key order");
        if (host.Writes.Any(w => w.Section != "Setup")) throw new Exception("INI section");
        Console.WriteLine("ActionSpeedConfig checks passed");
    }

    private sealed class Host : IActionSpeedConfigHost
    {
        public bool ConfirmResult { get; set; }
        public List<(string Section, string Key, object Value)> Writes { get; } = new();
        public void WriteBool(string section, string key, bool value) => Writes.Add((section, key, value));
        public void WriteInteger(string section, string key, uint value) => Writes.Add((section, key, value));
        public bool Confirm(string message, string title) => ConfirmResult;
    }
}

