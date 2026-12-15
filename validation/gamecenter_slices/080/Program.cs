using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

var host = new FakeHost { LoginGatePortText = "  5500 \t", LoginGatePort = 7777, SetupPageIndex = 1 };
host.Events.Clear();
Check(GameCenterWizardTransition.ButtonNext2Click(host), "valid trimmed port advances");
Equal(5500, host.LoginGatePort, "assigns global port");
Equal(2, host.SetupPageIndex, "sets next page index");
Sequence(["set-port:5500", "page:2"], host.Events, "successful assignment precedes page transition");
Check(host.Errors.Count == 0 && host.FocusCount == 0, "success emits no error/focus");

foreach (string invalid in new[] { "", " ", "abc", "-1", "65536", "999999999999999999999999999999", "12port" })
{
    host = new FakeHost { LoginGatePortText = invalid, LoginGatePort = 2468, SetupPageIndex = 1 };
    host.Events.Clear();
    Check(!GameCenterWizardTransition.ButtonNext2Click(host), $"rejects invalid port '{invalid}'");
    Equal(2468, host.LoginGatePort, "invalid input does not mutate global port");
    Equal(1, host.SetupPageIndex, "invalid input does not navigate");
    Equal(1, host.Errors.Count, "shows one modal error");
    Equal(GameCenterWizardTransition.InvalidPortMessage, host.Errors[0].Message, "exact error text");
    Equal(GameCenterWizardTransition.ErrorCaption, host.Errors[0].Caption, "exact error caption");
    Equal(1, host.FocusCount, "focuses the source port edit");
    Sequence(["error", "focus"], host.Events, "error dialog precedes focus");
}

foreach (string boundary in new[] { "0", "65535" })
{
    host = new FakeHost { LoginGatePortText = boundary, LoginGatePort = -9, SetupPageIndex = 0 };
    host.Events.Clear();
    Check(GameCenterWizardTransition.ButtonNext2Click(host), $"accepts boundary {boundary}");
    Equal(int.Parse(boundary), host.LoginGatePort, "commits boundary port");
    Equal(2, host.SetupPageIndex, "moves to next page for boundary port");
}

Equal(-1, GameCenterWizardTransition.ParseDelphiStrToInt32("", -1), "empty uses default");
Equal(-1, GameCenterWizardTransition.ParseDelphiStrToInt32("x1", -1), "invalid first char uses default");
Equal(0, GameCenterWizardTransition.ParseDelphiStrToInt32("4294967296", -1), "LongInt assignment keeps low 32 bits");
Equal(-1, GameCenterWizardTransition.ParseDelphiStrToInt32("9223372036854775808", -1), "Int64 parse overflow uses default");

Console.WriteLine("GameCenter wizard ButtonNext2 transition and Delphi Str_ToInt behavior passed.");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

static void Equal<T>(T expected, T actual, string message)
{
    if (!EqualityComparer<T>.Default.Equals(expected, actual))
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}");
}

static void Sequence(IEnumerable<string> expected, IEnumerable<string> actual, string message)
{
    string[] e = expected.ToArray();
    string[] a = actual.ToArray();
    if (!e.SequenceEqual(a)) throw new InvalidOperationException($"{message}: [{string.Join(",", a)}]");
}

sealed class FakeHost : ILoginGatePortWizardHost
{
    private int _loginGatePort;
    private int _pageIndex;
    public string LoginGatePortText { get; set; } = string.Empty;
    public int LoginGatePort
    {
        get => _loginGatePort;
        set { _loginGatePort = value; Events.Add($"set-port:{value}"); }
    }
    public int SetupPageIndex
    {
        get => _pageIndex;
        set { _pageIndex = value; Events.Add($"page:{value}"); }
    }
    public List<(string Message, string Caption)> Errors { get; } = new();
    public List<string> Events { get; } = new();
    public int FocusCount { get; private set; }
    public void ShowPortError(string message, string caption)
    {
        Errors.Add((message, caption));
        Events.Add("error");
    }
    public void FocusLoginGatePort()
    {
        FocusCount++;
        Events.Add("focus");
    }
}
