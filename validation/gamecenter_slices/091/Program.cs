using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

VerifyAllValuesCommitBeforePageTransition();
VerifyInvalidField("invalid gate", gate: "bad", server: "7300", control: "7400", expectedEvent: "focus-gate",
    expectedMessage: GameCenterLoginServerWizardStep.InvalidGatePortMessage, expectedFocus: 1, expectedAssignments: 0);
VerifyInvalidField("invalid server", gate: "7200", server: "65536", control: "7400", expectedEvent: "focus-server",
    expectedMessage: GameCenterLoginServerWizardStep.InvalidCommunicationPortMessage, expectedFocus: 2, expectedAssignments: 0);
VerifyInvalidField("invalid control", gate: "7200", server: "7300", control: "-1", expectedEvent: "focus-control",
    expectedMessage: GameCenterLoginServerWizardStep.InvalidCommunicationPortMessage, expectedFocus: 3, expectedAssignments: 0);
VerifyPortBoundariesAndDelphiParsing();
Console.WriteLine("GameCenter slice 091 ButtonNext5 checks passed.");

static void VerifyAllValuesCommitBeforePageTransition()
{
    var host = new FakeHost
    {
        LoginServerGatePortText = " 7200 ",
        LoginServerServerPortText = " +7300 ",
        LoginServerControlPortText = "7400\t",
        LoginServerGatePort = 1,
        LoginServerServerPort = 2,
        LoginServerControlPort = 3,
        SetupPageIndex = 4
    };
    host.Events.Clear();

    Check(GameCenterLoginServerWizardStep.ButtonNext5Click(host), "valid triplet advances");
    Equal(7200, host.LoginServerGatePort, "gate global committed");
    Equal(7300, host.LoginServerServerPort, "server global committed");
    Equal(7400, host.LoginServerControlPort, "control global committed");
    Equal(5, host.SetupPageIndex, "next setup page selected");
    Sequence(["set-gate:7200", "set-server:7300", "set-control:7400", "page:5"], host.Events,
        "global assignments and page transition follow source order");
    Check(host.Errors.Count == 0 && host.FocusCount == 0, "valid triplet has no error or focus");
}

VerifyInvalidField("invalid gate", gate: "bad", server: "7300", control: "7400", expectedEvent: "focus-gate",
    expectedMessage: GameCenterLoginServerWizardStep.InvalidGatePortMessage, expectedFocus: 1, expectedAssignments: 0);
VerifyInvalidField("invalid server", gate: "7200", server: "65536", control: "7400", expectedEvent: "focus-server",
    expectedMessage: GameCenterLoginServerWizardStep.InvalidCommunicationPortMessage, expectedFocus: 2, expectedAssignments: 0);
VerifyInvalidField("invalid control", gate: "7200", server: "7300", control: "-1", expectedEvent: "focus-control",
    expectedMessage: GameCenterLoginServerWizardStep.InvalidCommunicationPortMessage, expectedFocus: 3, expectedAssignments: 0);

static void VerifyInvalidField(string label, string gate, string server, string control,
    string expectedEvent, string expectedMessage, int expectedFocus, int expectedAssignments)
{
    var host = new FakeHost
    {
        LoginServerGatePortText = gate,
        LoginServerServerPortText = server,
        LoginServerControlPortText = control,
        LoginServerGatePort = 111,
        LoginServerServerPort = 222,
        LoginServerControlPort = 333,
        SetupPageIndex = 4
    };
    host.Events.Clear();

    Check(!GameCenterLoginServerWizardStep.ButtonNext5Click(host), $"{label} is rejected");
    Equal(111, host.LoginServerGatePort, $"{label} leaves gate unchanged");
    Equal(222, host.LoginServerServerPort, $"{label} leaves server unchanged");
    Equal(333, host.LoginServerControlPort, $"{label} leaves control unchanged");
    Equal(4, host.SetupPageIndex, $"{label} leaves page unchanged");
    Equal(expectedMessage, host.Errors.Single().Message, $"{label} error message");
    Equal(GameCenterLoginServerWizardStep.ErrorCaption, host.Errors.Single().Caption, $"{label} error caption");
    Equal(expectedFocus, host.FocusCount, $"{label} focuses only offending field");
    Sequence(["error", expectedEvent], host.Events, $"{label} reports before focusing");
    Equal(expectedAssignments, host.Events.Count(e => e.StartsWith("set-", StringComparison.Ordinal)), $"{label} has no assignments");
}

static void VerifyPortBoundariesAndDelphiParsing()
{
    foreach (string edge in new[] { "0", "65535" })
    {
        var host = new FakeHost { LoginServerGatePortText = edge, LoginServerServerPortText = edge, LoginServerControlPortText = edge };
        Check(GameCenterLoginServerWizardStep.ButtonNext5Click(host), $"inclusive edge {edge} accepted");
        Equal(int.Parse(edge), host.LoginServerGatePort, $"edge {edge} committed");
    }

    Equal(-1, GameCenterLoginServerWizardStep.ParseDelphiStrToInt32(string.Empty, -1), "empty fallback");
    Equal(-1, GameCenterLoginServerWizardStep.ParseDelphiStrToInt32("x1", -1), "invalid leading character fallback");
    Equal(0, GameCenterLoginServerWizardStep.ParseDelphiStrToInt32("4294967296", -1), "LongInt narrowing");
    Equal(-1, GameCenterLoginServerWizardStep.ParseDelphiStrToInt32("9223372036854775808", -1), "Int64 parse overflow fallback");
}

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
    if (!expected.SequenceEqual(actual))
        throw new InvalidOperationException($"{message}: [{string.Join(",", actual)}]");
}

sealed class FakeHost : IGameCenterLoginServerWizardHost
{
    private int _gate, _server, _control, _page;
    public string LoginServerGatePortText { get; set; } = string.Empty;
    public string LoginServerServerPortText { get; set; } = string.Empty;
    public string LoginServerControlPortText { get; set; } = string.Empty;
    public int LoginServerGatePort { get => _gate; set { _gate = value; Events.Add($"set-gate:{value}"); } }
    public int LoginServerServerPort { get => _server; set { _server = value; Events.Add($"set-server:{value}"); } }
    public int LoginServerControlPort { get => _control; set { _control = value; Events.Add($"set-control:{value}"); } }
    public int SetupPageIndex { get => _page; set { _page = value; Events.Add($"page:{value}"); } }
    public List<(string Message, string Caption)> Errors { get; } = new();
    public List<string> Events { get; } = new();
    public int FocusCount { get; private set; }
    public void ShowPortError(string message, string caption) { Errors.Add((message, caption)); Events.Add("error"); }
    public void FocusLoginServerGatePort() { FocusCount = 1; Events.Add("focus-gate"); }
    public void FocusLoginServerServerPort() { FocusCount = 2; Events.Add("focus-server"); }
    public void FocusLoginServerControlPort() { FocusCount = 3; Events.Add("focus-control"); }
}
