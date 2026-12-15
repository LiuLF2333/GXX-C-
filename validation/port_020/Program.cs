using GameOfGeeM2.CSharp.RunGateNewIocp2;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        var host = new FakeHost();
        host.Configuration.Human[1].SpecialMP = 1234;
        host.Configuration.Hero[2].Other = 7654;

        using (var canceled = new TFrmItemEatCD(host))
        {
            Assert(canceled.ClientSize.Width == 530 && canceled.ClientSize.Height == 466, "DFM client size");
            Assert(canceled.Text == "吃药CD设置", "caption");
            Assert(canceled.AcceptButton is null, "Delphi DFM does not assign a default Enter button");
            Assert(canceled.GetInput(false, 1, 4).Value == 1234, "loads human config");
            Assert(canceled.GetInput(true, 2, 6).Value == 7654, "loads hero config");
            canceled.GetInput(false, 1, 4).Value = 99;
        }
        Assert(host.Configuration.Human[1].SpecialMP == 1234, "closing without OK leaves config unchanged");
        Assert(host.Writes.Count == 0, "closing without OK does not persist");

        using var form = new TFrmItemEatCD(host);
        for (int role = 0; role < 2; role++)
        for (int job = 0; job < 3; job++)
        for (int field = 0; field < 7; field++)
            form.GetInput(role == 1, job, field).Value = role == 0 && job == 0 && field == 0
                ? -1 // Delphi exposes the LongWord high bit through signed Integer Value.
                : (uint)(1000 * role + 100 * job + field);

        var ok = form.Controls.OfType<Button>().Single(button => button.Name == "btnOK");
        Assert(ok.Text == "确定", "OK button caption");
        form.AcceptChanges();
        Assert(form.DialogResult == DialogResult.OK, "OK closes with success result");
        Assert(host.Configuration.Human[0].NormalHP == uint.MaxValue, "commits all 32-bit cooldown values");
        Assert(host.Configuration.Hero[2].Other == 1206, "commits last hero field");
        Assert(host.Writes.Count == 42, "persists 42 values");
        Assert(host.Writes[0] == ("HumanItemEatCD", "1NormalHP", -1), "signed TIniFile integer bit pattern");
        Assert(host.Writes[6] == ("HumanItemEatCD", "1Other", 6), "human key ordering");
        Assert(host.Writes[21] == ("HeroItemEatCD", "1NormalHP", 1000), "hero section ordering");
        Assert(host.Writes[^1] == ("HeroItemEatCD", "3Other", 1206), "last persisted key");
        Assert(ItemEatCooldownRules.FieldNames.Length == 7, "seven Delphi field names");
        Console.WriteLine("ItemEatCooldown: DFM defaults, cancel, field mapping, commit and INI ordering passed.");
    }

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class FakeHost : IItemEatCooldownHost
    {
        public ItemEatCooldownConfiguration Configuration { get; private set; } = new();
        public List<(string Section, string Key, int Value)> Writes { get; } = new();
        public ItemEatCooldownConfiguration ReadConfiguration() => Configuration.Clone();
        public void CommitConfiguration(ItemEatCooldownConfiguration configuration) => Configuration = configuration.Clone();
        public void WriteInteger(string section, string key, int value) => Writes.Add((section, key, value));
    }
}
