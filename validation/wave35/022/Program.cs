using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        string pas = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "AttackSabukWallConfig.pas"));
        string dfm = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "AttackSabukWallConfig.dfm"));
        Check(pas.Contains("ListBoxGuild.Items.AddObject(Guild.sGuildName", StringComparison.Ordinal) &&
              pas.Contains("if (ListBoxGuild.ItemIndex >= 0) and (ListBoxGuild.ItemIndex < ListBoxGuild.Items.Count)", StringComparison.Ordinal),
            "Delphi populates guild names and only copies explicit valid list clicks");
        Check(dfm.Contains("OnClick = ListBoxGuildClick", StringComparison.Ordinal),
            "Delphi selection-to-edit synchronization is a click event");

        var host = new FakeHost();
        using var form = new AttackSabukWallConfigForm(host);
        form.Prepare(add: true);
        form.ListBoxGuild.SelectedIndex = 0;
        Check(form.EditGuildName.Text == "Alpha", "explicit list selection copies guild name");

        host.SelectedAttacker = new Attacker("Existing Guild", new DateTime(2025, 2, 3));
        form.Prepare(add: false);
        Check(form.EditGuildName.Text == "Existing Guild",
            "reloading the list after edit setup does not clear the selected guild name");

        form.CheckBoxAll.Checked = true;
        Check(!form.EditGuildName.Enabled, "selecting every guild disables the editor");
        form.CheckBoxAll.Checked = false;
        Check(form.EditGuildName.Enabled, "clearing every-guild selection re-enables the editor");
        Console.WriteLine("AttackSabukWallConfig form parity checks passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private sealed class Guild(string name) : IAttackSabukGuild
    {
        public string Name { get; } = name;
    }

    private sealed class Attacker(string guildName, DateTime attackDate) : IAttackSabukAttacker
    {
        public string GuildName { get; } = guildName;
        public DateTime AttackDate { get; set; } = attackDate;
    }

    private sealed class Castle : IAttackSabukCastle
    {
        public IReadOnlyList<IAttackSabukAttacker> Attackers { get; } = Array.Empty<IAttackSabukAttacker>();
        public void AddAttackerInfo(IAttackSabukGuild guild, DateTime attackDate) { }
        public void Save() { }
    }

    private sealed class FakeHost : IAttackSabukWallHost
    {
        public IReadOnlyList<IAttackSabukGuild> Guilds { get; } = [new Guild("Alpha"), new Guild("Beta")];
        public IAttackSabukCastle? CurrentCastle { get; } = new Castle();
        public IAttackSabukAttacker? SelectedAttacker { get; set; }
        public IAttackSabukGuild? FindGuild(string guildName) =>
            Guilds.FirstOrDefault(g => string.Equals(g.Name, guildName, StringComparison.Ordinal));
        public void RefreshCastleAttackSabukWall() { }
        public void ShowMessage(string message, string caption, MessageBoxIcon icon) { }
    }
}
