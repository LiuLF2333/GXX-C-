using System.Reflection;
using System.Windows.Forms;
using GameOfGeeM2.CSharp.M2Engine.Forms;
using GameOfGeeM2.CSharp.M2Engine.RecoveredSlices;

static class Program
{
    [STAThread]
    public static void Main()
    {
        string source = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "ViewOnlineHuman.pas"));
        int createStart = source.IndexOf("procedure TfrmViewOnlineHuman.FormCreate", StringComparison.Ordinal);
        int createEnd = source.IndexOf("procedure TfrmViewOnlineHuman.ButtonRefGridClick", createStart, StringComparison.Ordinal);
        Check(createStart >= 0 && createEnd > createStart, "Delphi FormCreate source range exists");
        string createSource = source[createStart..createEnd];
        Check(createSource.Contains("ResetRefreshTime", StringComparison.Ordinal) &&
              createSource.IndexOf("cbbRefreshTime.ItemIndex :=", StringComparison.Ordinal) <
              createSource.IndexOf("ResetRefreshTime", StringComparison.Ordinal),
            "Delphi initializes the selected refresh interval before configuring the timer");
        Check(source.Contains("sHumanName := Trim(EditSearchName.Text)", StringComparison.Ordinal),
            "Delphi search uses SysUtils.Trim");

        foreach ((int selection, bool enabled, int interval) in new[]
        {
            (0, false, 1000), (1, true, 30_000), (2, true, 60_000), (3, true, 90_000),
            (-1, false, 1000), (4, false, 1000)
        })
        {
            var host = new FakeHost(selection);
            using var form = new ViewOnlineHumanForm(host);
            System.Windows.Forms.Timer timer = GetPrivate<System.Windows.Forms.Timer>(form, "_refreshTimer");
            Check(timer.Enabled == enabled && timer.Interval == interval,
                $"constructor configures interval {selection} as enabled={enabled}, interval={interval}");
            Check(host.Saves.Count == 0, "initial selection does not write configuration as if user changed it");
        }

        var changeHost = new FakeHost(0);
        using (var form = new ViewOnlineHumanForm(changeHost))
        {
            ComboBox refresh = GetPrivate<ComboBox>(form, "_refreshTime");
            System.Windows.Forms.Timer timer = GetPrivate<System.Windows.Forms.Timer>(form, "_refreshTimer");
            refresh.SelectedIndex = 2;
            Check(timer.Enabled && timer.Interval == 60_000 && changeHost.Saves.SequenceEqual([2]),
                "a user-selected interval is persisted and resets the timer");
            refresh.SelectedIndex = 0;
            Check(!timer.Enabled && changeHost.Saves.SequenceEqual([2, 0]),
                "choosing no auto-refresh disables the timer");
        }

        var searchHost = new FakeHost(0, [new OnlineHumanEntry("Player", OnlineHumanKind.Player, false, 0, 0, 1, "map", 0, 0)]);
        using (var form = new ViewOnlineHumanForm(searchHost))
        {
            InvokePrivate(form, "LoadOnlineList");
            InvokePrivate(form, "RenderRows");
            TextBox search = GetPrivate<TextBox>(form, "_search");
            search.Text = "  Player  ";
            InvokePrivate(form, "Search");
            Check(searchHost.Messages.Count == 0, "ASCII spaces are removed from the search input like Delphi Trim");
            search.Text = "\u00A0Player\u00A0";
            InvokePrivate(form, "Search");
            Check(searchHost.Messages.Count == 1 && searchHost.Messages[0].Caption == "提示信息",
                "NBSP remains part of the search text instead of being trimmed by .NET Unicode Trim");
        }

        Console.WriteLine("ViewOnlineHuman initialization and Delphi trim checks passed.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static T GetPrivate<T>(object instance, string name) =>
        (T)(instance.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(instance)
            ?? throw new InvalidOperationException($"Missing field {name}"));

    private static void InvokePrivate(object instance, string name)
    {
        MethodInfo method = instance.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"Missing method {name}");
        method.Invoke(instance, null);
    }
}

sealed class FakeHost(int refreshTime, IReadOnlyList<OnlineHumanEntry>? players = null) : IViewOnlineHumanHost
{
    public IReadOnlyList<OnlineHumanEntry> GetPlayersSnapshot() => players ?? Array.Empty<OnlineHumanEntry>();
    public IReadOnlyList<OnlineHumanEntry> GetHeroesSnapshot() => Array.Empty<OnlineHumanEntry>();
    public uint TickCount => 0;
    public string GameGoldName => "gold";
    public string GamePointName => "point";
    public string PaymentPointName => "payment";
    public string GameDiamondName => "diamond";
    public string GameGirdName => "gird";
    public int OnlineUserRefreshTime { get; set; } = refreshTime;
    public List<int> Saves { get; } = [];
    public List<(string Text, string Caption, MessageBoxIcon Icon)> Messages { get; } = [];
    public void SaveOnlineUserRefreshTime(int index) => Saves.Add(index);
    public void MakeOfflinePlayersGhostExceptSellingPlayers() { }
    public void MakeDummyPlayersGhost() { }
    public void OpenHumanInfo(object? nativeObject, IWin32Window owner, int left, int top) { }
    public string GenderName(int value) => value.ToString();
    public string JobName(int value) => value.ToString();
    public void ShowMessage(string text, string caption, MessageBoxIcon icon) => Messages.Add((text, caption, icon));
}
