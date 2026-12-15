using GameOfGeeM2.CSharp.GameCenter.RecoveredSlices;

var host = new FakeHost
{
    SelectGatePortText = " 6000 ",
    SelectGatePort1Text = " 6001 ",
    SelectGatePort = 1,
    SelectGatePort1 = 2,
    SetupPageIndex = 2
};
host.Events.Clear();
Check(GameCenterSelectGateWizardValidation.ButtonNext3Click(host), "valid pair advances");
Equal(6000, host.SelectGatePort, "first port committed");
Equal(6001, host.SelectGatePort1, "second port committed");
Equal(3, host.SetupPageIndex, "next page selected");
Sequence(["set-main:6000", "set-secondary:6001", "page:3"], host.Events, "successful update ordering");
Check(host.Errors.Count == 0 && host.FocusCount == 0, "valid pair emits no errors or focus calls");

host = new FakeHost { SelectGatePortText = "oops", SelectGatePort1Text = "7000", SelectGatePort = 77, SelectGatePort1 = 88, SetupPageIndex = 1 };
host.Events.Clear();
Check(!GameCenterSelectGateWizardValidation.ButtonNext3Click(host), "invalid first port stops");
Equal(77, host.SelectGatePort, "first invalid leaves first global untouched");
Equal(88, host.SelectGatePort1, "first invalid leaves second global untouched");
Equal(1, host.SetupPageIndex, "first invalid leaves page unchanged");
Equal(0, host.SecondaryFocusCount, "first invalid does not focus second control");
Sequence(["error:网关端口设置错误！！！:错误信息", "focus-main"], host.Events, "first error ordering");

foreach (string invalid in new[] { "", " ", "-1", "65536", "12x", "999999999999999999999999" })
{
    host = new FakeHost { SelectGatePortText = " 6100 ", SelectGatePort1Text = invalid, SelectGatePort = 7, SelectGatePort1 = 8, SetupPageIndex = 2 };
    host.Events.Clear();
    Check(!GameCenterSelectGateWizardValidation.ButtonNext3Click(host), $"invalid secondary port '{invalid}' stops");
    Equal(6100, host.SelectGatePort, "valid first global stays committed before second validation");
    Equal(8, host.SelectGatePort1, "invalid second global stays unchanged");
    Equal(2, host.SetupPageIndex, "invalid secondary leaves page unchanged");
    Equal(0, host.MainFocusCount, "secondary error does not refocus first edit");
    Sequence(["set-main:6100", "error:网关端口设置错误！！！:错误信息", "focus-secondary"], host.Events, "secondary error ordering");
    Equal(GameCenterSelectGateWizardValidation.InvalidPortMessage, host.Errors.Single().Message, "exact error text");
    Equal(GameCenterSelectGateWizardValidation.ErrorCaption, host.Errors.Single().Caption, "exact error caption");
}

foreach (string boundary in new[] { "0", "65535" })
{
    host = new FakeHost { SelectGatePortText = boundary, SelectGatePort1Text = boundary, SetupPageIndex = 0 };
    host.Events.Clear();
    Check(GameCenterSelectGateWizardValidation.ButtonNext3Click(host), $"accepts port boundary {boundary}");
    Equal(int.Parse(boundary), host.SelectGatePort, "stores first boundary");
    Equal(int.Parse(boundary), host.SelectGatePort1, "stores second boundary");
    Equal(3, host.SetupPageIndex, "advances on inclusive boundaries");
}

Equal(-1, GameCenterSelectGateWizardValidation.ParseDelphiStrToInt32("", -1), "empty default");
Equal(-1, GameCenterSelectGateWizardValidation.ParseDelphiStrToInt32("x1", -1), "invalid first character default");
Equal(0, GameCenterSelectGateWizardValidation.ParseDelphiStrToInt32("4294967296", -1), "Delphi LongInt narrowing");
Equal(-1, GameCenterSelectGateWizardValidation.ParseDelphiStrToInt32("9223372036854775808", -1), "StrToInt64 overflow default");

Console.WriteLine("GameCenter slice 084 ButtonNext3 validation passed.");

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

sealed class FakeHost : ISelectGateWizardHost
{
    private int _first;
    private int _second;
    private int _page;
    public string SelectGatePortText { get; set; } = string.Empty;
    public string SelectGatePort1Text { get; set; } = string.Empty;
    public int SelectGatePort { get => _first; set { _first = value; Events.Add($"set-main:{value}"); } }
    public int SelectGatePort1 { get => _second; set { _second = value; Events.Add($"set-secondary:{value}"); } }
    public int SetupPageIndex { get => _page; set { _page = value; Events.Add($"page:{value}"); } }
    public List<(string Message, string Caption)> Errors { get; } = new();
    public List<string> Events { get; } = new();
    public int MainFocusCount { get; private set; }
    public int SecondaryFocusCount { get; private set; }
    public int FocusCount => MainFocusCount + SecondaryFocusCount;

    public void ShowPortError(string message, string caption)
    {
        Errors.Add((message, caption));
        Events.Add($"error:{message}:{caption}");
    }

    public void FocusSelectGatePort() { MainFocusCount++; Events.Add("focus-main"); }
    public void FocusSelectGatePort1() { SecondaryFocusCount++; Events.Add("focus-secondary"); }
}
