using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

VerifyValidValuesCommitAfterBothChecks();
VerifyInvalidGateLeavesStateUntouched();
VerifyInvalidServerLeavesBothGlobalsUntouched();
VerifyPortBoundariesAndParsing();
VerifyReadAndCommitOrder();
Console.WriteLine("GameCenter slice 099 ButtonNext6 checks passed.");

static void VerifyValidValuesCommitAfterBothChecks()
{
    var host = new FakeHost
    {
        DbServerGatePortText = " 7200 ",
        DbServerServerPortText = " +7300 ",
        DbServerGatePort = 1,
        DbServerServerPort = 2,
        SetupPageIndex = 5
    };
    host.Events.Clear();

    Check(GameCenterWizardStep099.ButtonNext6Click(host), "valid DBServer ports advance");
    Equal(7200, host.DbServerGatePort, "gate port committed");
    Equal(7300, host.DbServerServerPort, "communication port committed");
    Equal(6, host.SetupPageIndex, "DBServer page selected");
    Sequence(["read-gate", "read-server", "set-gate:7200", "set-server:7300", "page:6"], host.Events,
        "both texts read before ordered assignments and transition");
    Check(host.Errors.Count == 0 && host.FocusCount == 0, "valid input emits no error or focus");
}

static void VerifyInvalidGateLeavesStateUntouched()
{
    var host = new FakeHost
    {
        DbServerGatePortText = "65536",
        DbServerServerPortText = "7300",
        DbServerGatePort = 111,
        DbServerServerPort = 222,
        SetupPageIndex = 5
    };
    host.Events.Clear();

    Check(!GameCenterWizardStep099.ButtonNext6Click(host), "out-of-range gate rejected");
    Equal(111, host.DbServerGatePort, "invalid gate leaves gate global untouched");
    Equal(222, host.DbServerServerPort, "invalid gate leaves server global untouched");
    Equal(5, host.SetupPageIndex, "invalid gate leaves page unchanged");
    Equal(GameCenterWizardStep099.InvalidGatePortMessage, host.Errors.Single().Message, "gate-specific error");
    Equal(GameCenterWizardStep099.ErrorCaption, host.Errors.Single().Caption, "error caption");
    Equal(1, host.FocusCount, "gate field focused");
    Sequence(["read-gate", "read-server", "error", "focus-gate"], host.Events,
        "both values read before first check, then message and focus");
}

static void VerifyInvalidServerLeavesBothGlobalsUntouched()
{
    var host = new FakeHost
    {
        DbServerGatePortText = "7200",
        DbServerServerPortText = "-1",
        DbServerGatePort = 111,
        DbServerServerPort = 222,
        SetupPageIndex = 5
    };
    host.Events.Clear();

    Check(!GameCenterWizardStep099.ButtonNext6Click(host), "negative communication port rejected");
    Equal(111, host.DbServerGatePort, "valid first field is not committed early");
    Equal(222, host.DbServerServerPort, "invalid server leaves its global untouched");
    Equal(5, host.SetupPageIndex, "invalid server leaves page unchanged");
    Equal(GameCenterWizardStep099.InvalidCommunicationPortMessage, host.Errors.Single().Message,
        "communication-specific error");
    Equal(2, host.FocusCount, "server field focused");
    Sequence(["read-gate", "read-server", "error", "focus-server"], host.Events,
        "invalid second value causes no partial global assignment");
}

static void VerifyPortBoundariesAndParsing()
{
    foreach (string edge in new[] { "0", "65535" })
    {
        var host = new FakeHost { DbServerGatePortText = edge, DbServerServerPortText = edge };
        Check(GameCenterWizardStep099.ButtonNext6Click(host), $"inclusive boundary {edge} accepted");
        Equal(int.Parse(edge), host.DbServerGatePort, $"gate boundary {edge} committed");
        Equal(int.Parse(edge), host.DbServerServerPort, $"communication boundary {edge} committed");
    }

    foreach (string invalid in new[] { "", " ", "12x", "65536", "9223372036854775808" })
    {
        var host = new FakeHost
        {
            DbServerGatePortText = invalid,
            DbServerServerPortText = "7300",
            DbServerGatePort = 42,
            DbServerServerPort = 43,
            SetupPageIndex = 4
        };
        Check(!GameCenterWizardStep099.ButtonNext6Click(host), $"bad input '{invalid}' rejected");
        Equal(42, host.DbServerGatePort, "rejected gate leaves globals intact");
        Equal(43, host.DbServerServerPort, "rejected gate leaves second global intact");
        Equal(4, host.SetupPageIndex, "rejected input leaves page intact");
    }

    Equal(-1, GameCenterWizardStep099.ParseDelphiStrToInt32(string.Empty, -1), "empty fallback");
    Equal(-1, GameCenterWizardStep099.ParseDelphiStrToInt32("x1", -1), "invalid prefix fallback");
    Equal(0, GameCenterWizardStep099.ParseDelphiStrToInt32("4294967296", -1), "unchecked LongInt narrowing");
    Equal(-1, GameCenterWizardStep099.ParseDelphiStrToInt32("9223372036854775808", -1), "Int64 overflow fallback");
}

static void VerifyReadAndCommitOrder()
{
    var host = new FakeHost { DbServerGatePortText = "7001", DbServerServerPortText = "7002" };
    Check(GameCenterWizardStep099.ButtonNext6Click(host), "normal read order case advances");
    Sequence(["read-gate", "read-server", "set-gate:7001", "set-server:7002", "page:6"], host.Events,
        "exact control read and state commit order");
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

sealed class FakeHost : IDbServerWizardStepHost
{
    private string _gateText = string.Empty;
    private string _serverText = string.Empty;
    private int _gate, _server, _page;
    public string DbServerGatePortText { get { Events.Add("read-gate"); return _gateText; } set => _gateText = value; }
    public string DbServerServerPortText { get { Events.Add("read-server"); return _serverText; } set => _serverText = value; }
    public int DbServerGatePort { get => _gate; set { _gate = value; Events.Add($"set-gate:{value}"); } }
    public int DbServerServerPort { get => _server; set { _server = value; Events.Add($"set-server:{value}"); } }
    public int SetupPageIndex { get => _page; set { _page = value; Events.Add($"page:{value}"); } }
    public List<(string Message, string Caption)> Errors { get; } = new();
    public List<string> Events { get; } = new();
    public int FocusCount { get; private set; }

    public void ShowPortError(string message, string caption) { Errors.Add((message, caption)); Events.Add("error"); }
    public void FocusDbServerGatePort() { FocusCount = 1; Events.Add("focus-gate"); }
    public void FocusDbServerServerPort() { FocusCount = 2; Events.Add("focus-server"); }
}
