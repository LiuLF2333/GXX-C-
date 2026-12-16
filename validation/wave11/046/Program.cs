using System.Drawing;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        var settings = new GameCommandSetting { Command = "Expel", PermissionMin = 4, PermissionMax = 10 };
        var host = new TestHost(settings);
        using var form = new GameCommandForm(host);

        Check(form.Text == "游戏命令设置", "form title must match the command settings dialog");
        TabControl tabs = form.Controls.OfType<TabControl>().Single();
        Check(tabs.TabPages.Cast<TabPage>().Select(page => page.Text)
            .SequenceEqual(["普通命令", "管理员命令", "调试命令"]), "all three command categories must be present and ordered");

        TabPage adminPage = tabs.TabPages.Cast<TabPage>().Single(page => page.Text == "管理员命令");
        tabs.SelectedTab = adminPage;
        form.Show();
        Application.DoEvents();
        DataGridView grid = adminPage.Controls.OfType<DataGridView>().Single();
        Panel editor = adminPage.Controls.OfType<Panel>().Single();
        TextBox name = editor.Controls.OfType<TextBox>().Single();
        NumericUpDown permission = editor.Controls.OfType<NumericUpDown>().Single();
        Button apply = editor.Controls.OfType<Button>().Single(button => button.Text == "确定(&O)");
        Button save = editor.Controls.OfType<Button>().Single(button => button.Text == "保存(&S)");

        DataGridViewRow kick = grid.Rows.Cast<DataGridViewRow>()
            .Single(row => row.Tag is GameCommandRow { Field: "KICK" });
        grid.ClearSelection();
        grid.CurrentCell = kick.Cells["Command"];
        Check(grid.CurrentRow?.Tag is GameCommandRow { Field: "KICK", Parameters: "人物名", SupportsPermission: true },
            "the admin command table exposes KICK with its parameter and permission metadata");
        Check(!apply.Enabled && !save.Enabled, "opening the form does not mark the selected command changed");

        name.Text = "  BanUser  ";
        permission.Value = 7;
        Check(apply.Enabled && save.Enabled, "editing name or permission enables apply and save");
        apply.PerformClick();
        Check(settings.Command == "BanUser" && settings.PermissionMin == 7 && settings.PermissionMax == 10,
            "apply trims the command and updates its minimum permission while retaining the maximum");
        Check((string?)kick.Cells["Command"].Value == "BanUser" && (string?)kick.Cells["Range"].Value == "7/10",
            "apply refreshes the selected command row");
        Check(!apply.Enabled && save.Enabled, "apply clears only the apply state until persistence");

        save.PerformClick();
        Check(host.Configuration.Writes.SequenceEqual([
            new Write("string", "Command", "Kick", "BanUser"),
            new Write("integer", "Permission", "Kick", "7")
        ]), "save persists the selected command and permission under their Delphi INI keys");
        Check(!save.Enabled, "save clears the pending-save state");

        host.Commands["CLRPASSWORD"] = new GameCommandSetting { Command = "StorageClearPassword", PermissionMin = 5 };
        host.Commands["Move"] = new GameCommandSetting { Command = "Move", PermissionMin = 2, PermissionMax = 6 };
        host.Commands["MAKE"] = new GameCommandSetting { Command = "Make", PermissionMin = 2, PermissionMax = 6 };
        host.Commands["POSITIONMOVE"] = new GameCommandSetting { Command = "PositionMove", PermissionMin = 3, PermissionMax = 8 };
        name.Text = "BanUser2";
        save.PerformClick();
        Check(host.Configuration.Writes.Contains(new Write("string", "Command", "StorageClearPassword", "StorageClearPassword")) &&
              host.Configuration.Writes.Contains(new Write("integer", "Permission", "StorageClearPassword", "5")),
            "admin save persists the Delphi storage clear-password alias and permission key");
        Check(host.Configuration.Writes.Contains(new Write("integer", "Permission", "MoveMax", "6")) &&
              host.Configuration.Writes.Contains(new Write("integer", "Permission", "MakeMax", "6")) &&
              host.Configuration.Writes.Contains(new Write("integer", "Permission", "PositionMoveMax", "8")),
            "admin save persists all three maximum permission keys retained by Delphi");

        form.Close();
        Console.WriteLine("GameCommand public form and persistence checks passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
}

internal sealed record Write(string Kind, string Section, string Key, string Value);

internal sealed class TestHost(GameCommandSetting kick) : IGameCommandHost
{
    public IDictionary<string, GameCommandSetting> Commands { get; } = new Dictionary<string, GameCommandSetting>
    {
        ["KICK"] = kick
    };

    public TestSettingsStore Configuration { get; } = new();
    IGameCommandSettingsStore IGameCommandHost.Configuration => Configuration;
}

internal sealed class TestSettingsStore : IGameCommandSettingsStore
{
    public List<Write> Writes { get; } = [];

    public void WriteString(string section, string key, string value) => Writes.Add(new("string", section, key, value));
    public void WriteInteger(string section, string key, int value) => Writes.Add(new("integer", section, key, value.ToString(System.Globalization.CultureInfo.InvariantCulture)));
}
